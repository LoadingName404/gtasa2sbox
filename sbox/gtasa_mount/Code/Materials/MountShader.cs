using System.Threading;

namespace GtaSa.Mount;

/// <summary>
/// Un shader del mount compilado en el cliente con <see cref="Shader.CompileAsync(string, string, CancellationToken)"/>
/// (<see cref="WorldShader"/>, <see cref="SkyShader"/>; <c>LECCIONES_NFSC.md</c> §3.3), sin que la compilación cruce de
/// una instancia de juego a otra:
/// <list type="bullet">
/// <item>Se compila al pedirlo una escena (los modelos, el cielo), no al montar: montar pasa en el menú, y al abrir una
/// partida <c>GameInstance.Shutdown</c> llama a <c>GameShaders.Shutdown</c>, que cancela y libera (<c>Dispose</c>) el token
/// de las compilaciones en curso y borra <c>.source2/shadercache/compiled</c>. Una compilación lanzada en el menú quedaba
/// colgada (la carga del mapa se trababa en 96–98 %) y al cancelar el cliente se cerraba con
/// <c>ObjectDisposedException</c> (2026-12-13, crashes 6d376f70, aa4dcbfc y otros; visto en el IL de s&amp;box 26.12.11).</item>
/// <item>Una compilación interrumpida así no se guarda como "sin shader": se vuelve a compilar al pedirlo otra vez, si hay
/// una escena activa (en el menú no).</item>
/// <item><see cref="CancelPending"/> la cancela con el token propio cuando se va la escena que la esperaba, antes de que el
/// motor apague la instancia.</item>
/// </list>
/// </summary>
public sealed class MountShader( string path, string compiledName, string what )
{
	public string ShaderPath => path;
	public string CompiledName => compiledName;

	Task<(Shader Shader, bool Retry)> _task;
	CancellationTokenSource _cts;

	/// <summary>El shader si ya está compilado y vivo; null mientras compila o si falló.</summary>
	public Shader Current => _task is { IsCompletedSuccessfully: true } t && t.Result.Shader.IsValid() ? t.Result.Shader : null;

	/// <summary>Compila (una vez) y espera. Null si no hay fuente, no compiló o no se pudo terminar.</summary>
	public async Task<Shader> GetAsync()
	{
		for ( var attempt = 0; attempt < 3; attempt++ )
		{
			var task = _task;
			if ( task == null || task.IsFaulted || task.IsCanceled ||
				task.IsCompletedSuccessfully && (task.Result.Retry || task.Result.Shader != null && !task.Result.Shader.IsValid()) )
			{
				_task = task = Compile();
			}

			var result = await task;
			if ( !result.Retry ) return result.Shader;

			// Interrumpida por el apagado de una instancia: solo se reintenta si hay una escena que la necesite.
			await GameTask.DelayRealtime( 500 );
			await GameTask.MainThread();
			if ( !Game.ActiveScene.IsValid() ) return null;
		}
		return null;
	}

	/// <summary>Cancela la compilación en curso (la escena que la esperaba se fue); el próximo pedido vuelve a compilar.</summary>
	public void CancelPending()
	{
		if ( _task is { IsCompleted: false } ) _cts?.Cancel();
	}

	/// <summary>Olvida el resultado (para desarrollo): el próximo pedido vuelve a compilar.</summary>
	public void Forget()
	{
		CancelPending();
		_task = null;
	}

	/// <summary>
	/// Un <see cref="ShaderCompileException"/> que no es del shader: lo cancelamos (<see cref="CancelPending"/>) o
	/// <c>GameShaders.Shutdown</c> borró <c>.source2/shadercache/compiled</c> a mitad ("Could not find a part of the path
	/// '…\shadercache\compiled\gtasa\world.shader_c.&lt;pid&gt;.&lt;guid&gt;.tmp'", visto en el cliente 26.12.11 al cancelar la carga).
	/// </summary>
	bool Interrupted( ShaderCompileException e ) =>
		_cts is { IsCancellationRequested: true } ||
		e.InnerException is IOException or OperationCanceledException or ObjectDisposedException ||
		e.Message.Contains( "shadercache", StringComparison.OrdinalIgnoreCase ) && e.Message.Contains( ".tmp", StringComparison.OrdinalIgnoreCase );

	async Task<(Shader, bool)> Compile()
	{
		try
		{
			string source = null;
			try { source = FileSystem.Mounted.ReadAllText( path ); } catch ( Exception ) { }
			if ( string.IsNullOrEmpty( source ) ) source = ShaderSources.Get( path );
			if ( string.IsNullOrEmpty( source ) )
			{
				Log.Warning( $"[gtasa] no se encontró {path} ({what})" );
				return (null, false);
			}

			// Shader.CompileAsync exige el hilo principal ("Compile must be called on the main thread!").
			await GameTask.MainThread();
			var cts = new CancellationTokenSource();
			_cts = cts;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			var s = await Shader.CompileAsync( compiledName, source, cts.Token );
			Log.Info( $"[gtasa] {what} listo en {sw.ElapsedMilliseconds} ms" );
			return (s, false);
		}
		catch ( ShaderCompileException e ) when ( !Interrupted( e ) )
		{
			Log.Error( $"[gtasa] no compiló {path}: {e.Message}" );
			return (null, false);
		}
		catch ( Exception e ) when ( e is ShaderCompileException or OperationCanceledException or ObjectDisposedException or IOException )
		{
			// La instancia de juego se apagó a mitad (o la cancelamos): no es un error del shader.
			Log.Info( $"[gtasa] {what}: compilación interrumpida ({e.GetType().Name}); se vuelve a compilar al pedirlo" );
			return (null, true);
		}
		catch ( Exception e )
		{
			// Que un fallo del shader no tumbe nada: los modelos caen a complex.shader.
			Log.Error( $"[gtasa] error compilando {path}: {e}" );
			return (null, false);
		}
	}
}
