using System;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.World;

/// <summary>
/// Dónde aparece el jugador de Sandbox en la escena de San Andreas (tarea 02e). APROXIMACIÓN: es una elección de diseño, no
/// un dato del juego (Sandbox no tiene misiones ni partida guardada). Se elige Grove Street, frente a la casa de CJ, y el
/// punto sale de los datos: la salida al mundo abierto de la entrada <c>CARLS</c> (<c>enex</c> de <c>LAe2.ipl</c>: donde
/// el juego deja a CJ al salir de su casa, mirando a la calle), adelantada <see cref="StepOutMeters"/> en su rumbo para no
/// quedar pegado a la puerta.
/// </summary>
public static class SpawnChoice
{
	public const string EntryExitName = "CARLS";

	/// <summary>Metros que se adelanta el punto respecto de la salida de la puerta.</summary>
	public const float StepOutMeters = 3f;

	/// <summary>Respaldo si la instalación no tiene esa entrada: la misma salida leída de <c>LAe2.ipl</c> (2495,33, −1690,25, 13,78; rumbo 0).</summary>
	static readonly RwV3 FallbackExit = new RwV3( 2495.33f, -1690.25f, 13.7847f );

	/// <summary>Posición (metros, ejes del juego, a la altura de la salida: por encima del suelo) y rumbo del juego en radianes.</summary>
	public static (RwV3 PosGta, float Heading, bool FromData) GroveStreet( MapData map )
	{
		var e = map != null ? WorldRules.FindEntryExit( map, EntryExitName, WorldRules.AreaNormalWorld ) : null;
		var exit = e?.Exit ?? FallbackExit;
		// El ángulo de salida está en grados (CEntryExit::m_ExitAngle; GenerateAmbientPeds/TransitionFinished lo pasan a radianes como rumbo).
		var heading = (e?.ExitAngle ?? 0f) * MathF.PI / 180f;
		var pos = exit + WorldRules.HeadingForward( heading ) * StepOutMeters;
		return (pos, heading, e != null);
	}
}
