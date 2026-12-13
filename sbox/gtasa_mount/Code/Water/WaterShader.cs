namespace GtaSa.Mount;

/// <summary>
/// Shader del agua (tarea 02h): <c>shaders/gtasa_water.shader</c>, compilado en el cliente como el del mundo y el del cielo
/// (<see cref="MountShader"/>: fuente de <c>FileSystem.Mounted</c> en el editor o de <see cref="ShaderSources"/>; se compila al
/// pedirlo <see cref="GtaWater"/>, no al montar).
/// </summary>
public static class WaterShader
{
	public const string ShaderPath = "shaders/gtasa_water.shader";
	public const string CompiledName = "gtasa/water.shader";

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static MountShader _shader = new( ShaderPath, CompiledName, "shader del agua" );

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
