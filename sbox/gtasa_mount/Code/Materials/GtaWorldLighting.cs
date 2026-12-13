namespace GtaSa.Mount;

/// <summary>
/// Valores globales del shader del mundo (<c>gtasa_world.shader</c>), como atributos de la escena
/// (<see cref="Scene.RenderAttributes"/>: llegan a todos los shaders como atributos de cámara). API para la 02g (hora,
/// clima, timecyc): cada cuadro pone el balance día/noche y la luz ambiente del timecyc. Sin llamarla, el shader usa sus
/// valores por defecto: día (balance 0), ambiente 0 y luces de s&amp;box solo sobre lo que no tiene prelight.
/// </summary>
public static class GtaWorldLighting
{
	/// <summary>
	/// <c>CCustomBuildingDNPipeline::m_fDNBalanceParam</c> (0 = prelight de día, 1 = de noche). El juego lo calcula con
	/// <see cref="DayNightBalance"/> en <c>CCustomBuildingRenderer::Update</c>.
	/// </summary>
	public static void SetDayNightBalance( Scene scene, float balance ) => scene.RenderAttributes.Set( "GtaDNBalance", balance );

	/// <summary>02o: la última <c>Amb</c> puesta con <see cref="SetAmbient"/> (<c>AmbientLightColourForFrame</c>, la que suman los pedazos rotos).</summary>
	public static Vector3 Ambient { get; private set; }

	/// <summary>
	/// Luz ambiente en 0–1, ya multiplicada por <c>CCoronas::LightsMult</c> (<c>SetLightsWithTimeOfDayColour</c>):
	/// <paramref name="ambient"/> = <c>Amb</c> del timecyc (edificios, geometría con prelight y flag de luz),
	/// <paramref name="ambientObj"/> = <c>Amb_Obj</c> (objetos sin prelight). Con <c>CWeather::LightningFlash</c> el juego
	/// pone las dos en 1.
	/// </summary>
	public static void SetAmbient( Scene scene, Vector3 ambient, Vector3 ambientObj )
	{
		Ambient = ambient;
		scene.RenderAttributes.Set( "GtaAmbient", ambient );
		scene.RenderAttributes.Set( "GtaAmbientObj", ambientObj );
	}

	/// <summary>
	/// Cuánto suman las luces de s&amp;box (sol, puntuales) sobre el albedo. APROXIMACIÓN (mejora gráfica; los valores por
	/// defecto los decidió el usuario el 2026-12-12): <paramref name="prelit"/> para la geometría con prelight (en el juego no recibe luz directa: la luz ya está
	/// horneada; por defecto 0) y <paramref name="objects"/> para la que no tiene (en el juego recibe la direccional;
	/// por defecto 1). <paramref name="indirect"/> = luz indirecta de s&amp;box (cielo, sondas), 0 por defecto.
	/// </summary>
	public static void SetDynamicLightScale( Scene scene, float prelit, float objects, float indirect = 0f )
	{
		scene.RenderAttributes.Set( "GtaPrelitLightScale", prelit );
		scene.RenderAttributes.Set( "GtaObjectLightScale", objects );
		scene.RenderAttributes.Set( "GtaIndirectScale", indirect );
	}

	/// <summary>
	/// Balance día/noche para una hora (minutos desde medianoche). Port de <c>GetDayNightBalance</c> (gta-reversed
	/// <c>app/app_light.cpp</c>, igual a <c>CCustomBuildingRenderer::UpdateDayNightBalanceParam</c> 0x5D7F80): noche
	/// hasta las 6, pasa a día entre 6 y 7, día hasta las 20 y pasa a noche entre 20 y 21.
	/// </summary>
	public static float DayNightBalance( float minutesToday )
	{
		if ( minutesToday < 6f * 60f ) return 1f;
		if ( minutesToday < 7f * 60f ) return (7f * 60f - minutesToday) / 60f;
		if ( minutesToday < 20f * 60f ) return 0f;
		if ( minutesToday >= 21f * 60f ) return 1f;
		return 1f - (21f * 60f - minutesToday) / 60f;
	}
}
