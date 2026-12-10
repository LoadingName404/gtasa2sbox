namespace GtaSa.Mount;

/// <summary>
/// Superficie del juego → superficie de s&amp;box (tarea 02n; la rellena Qwen). Solo importa para lo que s&amp;box hace por su
/// cuenta (pisadas, impactos de otros modos de juego, p. ej. Sandbox); lo que el juego sabe de la superficie lo da
/// <see cref="GtaSurfaces"/> y se consulta con <see cref="CollisionSurfaces.FromTrace"/>.
/// <para>
/// Contrato para la 02n: <see cref="Sbox"/> recibe el nombre de <c>surfinfo.dat</c> (<c>SurfaceTable.Names</c>, 179) y devuelve
/// el nombre de un surface de s&amp;box, o <c>null</c> para el por defecto. Un <c>case</c> por superficie.
/// </para>
/// </summary>
static class SurfaceMap
{
	/// <summary>Nombre del surface de s&amp;box para una superficie del juego; null = <c>default</c>. PENDIENTE (02n): hoy todo es null.</summary>
	public static string Sbox( string gtaName )
	{
		switch ( gtaName )
		{
			default: return null;
		}
	}
}
