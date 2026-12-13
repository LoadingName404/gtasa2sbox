namespace GtaSa.Mount;

/// <summary>
/// Shader del mundo (tarea 02f): <c>shaders/gtasa_world.shader</c> de la carpeta Assets del mount, compilado en el cliente
/// con <see cref="Shader.CompileAsync(string, string, System.Threading.CancellationToken)"/> (como nfsc2sbox,
/// <c>LECCIONES_NFSC.md</c> §3.3). En el editor la fuente sale de <c>FileSystem.Mounted</c>; en el cliente, que no monta
/// los assets del mount, de <see cref="ShaderSources"/> (<c>_scripts/embed_mount_shaders.py</c>). La primera vez tarda
/// (minutos en frío con Borealis); después s&amp;box lo guarda en su caché. Se compila al pedir el primer modelo
/// (<see cref="DffModelLoader"/> lo espera, así ningún modelo se arma con el material de respaldo), no al montar: ver
/// <see cref="MountShader"/> (la compilación no debe cruzar del menú a la partida).
/// </summary>
public static class WorldShader
{
	public const string ShaderPath = "shaders/gtasa_world.shader";
	/// <summary>Nombre con el que se registra el shader compilado.</summary>
	public const string CompiledName = "gtasa/world.shader";

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static MountShader _shader = new( ShaderPath, CompiledName, "shader del mundo" );

	/// <summary>Compila el shader (una vez). Null si no se encontró la fuente o no compiló (los materiales caen a complex).</summary>
	public static Task<Shader> LoadAsync() => _shader.GetAsync();

	/// <summary>El shader si ya está compilado; null mientras compila o si falló.</summary>
	public static Shader Current => _shader.Current;

	/// <summary>Cancela la compilación en curso (la escena que lo esperaba se fue).</summary>
	public static void CancelPending() => _shader.CancelPending();

	/// <summary>
	/// Para desarrollo: vuelve a compilar y olvida los materiales creados. Los modelos ya armados conservan los materiales
	/// viejos (s&amp;box los cachea por ruta): hay que reiniciar el editor o volver a armarlos con <c>DffModelLoader.Build</c>.
	/// </summary>
	public static Task<Shader> ReloadAsync()
	{
		ModelMaterials.Clear();
		_shader.Forget();
		return LoadAsync();
	}
}
