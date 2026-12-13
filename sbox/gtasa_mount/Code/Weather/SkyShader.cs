namespace GtaSa.Mount;

/// <summary>
/// Shader del cielo (tarea 02g): <c>shaders/gtasa_sky.shader</c>, compilado en el cliente como el del mundo
/// (<see cref="MountShader"/>: fuente de <c>FileSystem.Mounted</c> en el editor o de <see cref="ShaderSources"/>; se
/// compila al pedirlo <see cref="GtaTimeOfDay"/>, no al montar).
/// </summary>
public static class SkyShader
{
	public const string ShaderPath = "shaders/gtasa_sky.shader";
	public const string CompiledName = "gtasa/sky.shader";

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static MountShader _shader = new( ShaderPath, CompiledName, "shader del cielo" );

	/// <summary>Compila el shader (una vez). Null si no se encontró la fuente o no compiló.</summary>
	public static Task<Shader> LoadAsync() => _shader.GetAsync();

	/// <summary>El shader si ya está compilado; null si no.</summary>
	public static Shader Current => _shader.Current;

	/// <summary>Cancela la compilación en curso (la escena que lo esperaba se fue).</summary>
	public static void CancelPending() => _shader.CancelPending();

	/// <summary>Para desarrollo: vuelve a compilar.</summary>
	public static Task<Shader> ReloadAsync()
	{
		_shader.Forget();
		return LoadAsync();
	}
}
