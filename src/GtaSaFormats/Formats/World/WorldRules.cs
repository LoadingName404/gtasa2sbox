using System;
using System.Collections.Generic;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.World;

/// <summary>
/// Reglas del juego para poner las instancias de los IPL en el mundo (tarea 02e), en ejes y metros del juego. Las usan el
/// mount (escena de San Andreas, streaming) y <c>GtaSaTool world-zone</c>, para medirlas sin editor.
/// </summary>
public static class WorldRules
{
	/// <summary>Área del mundo abierto (<c>AREA_CODE_NORMAL_WORLD</c>).</summary>
	public const int AreaNormalWorld = 0;

	/// <summary><c>AREA_CODE_13</c>: la entidad está en todas las áreas (<c>CEntity::IsInCurrentArea</c>).</summary>
	public const int AreaEverywhere = 13;

	/// <summary><c>CEntity::IsInArea</c> (Entity.h): el área de la entidad es la pedida o la 13.</summary>
	public static bool IsInArea( int entityArea, int area ) => entityArea == area || entityArea == AreaEverywhere;

	/// <summary>
	/// <c>CFileLoader::LoadObjectInstance</c> (0x538090): una definición con distancia de dibujo menor que 2 crea la entidad
	/// invisible (<c>SetIsVisible(false)</c>). El juego lo hace solo con los <c>CBuilding</c> (modelos sin entrada en
	/// <c>object.dat</c>). APROXIMACIÓN: <c>object.dat</c> aún no se lee, así que se aplica a todos.
	/// </summary>
	public static bool IsCreatedInvisible( IdeObject def ) => def.DrawDistance < 2f;

	/// <summary><c>CClock::GetIsTimeInRange</c> (0x52CEE0): hora en [from, to), dando la vuelta por medianoche si from &gt; to.</summary>
	public static bool IsTimeInRange( int from, int to, int hour ) =>
		from > to ? hour >= from || hour < to : hour >= from && hour < to;

	/// <summary>
	/// ¿Se ve un objeto a esa hora? Los <c>tobj</c> solo entre <c>TimeOn</c> y <c>TimeOff</c>
	/// (<c>CTimeModelInfo</c> + <c>CClock::GetIsTimeInRange</c>); el resto, siempre.
	/// </summary>
	public static bool IsVisibleAtHour( IdeObject def, int hour ) =>
		def.Kind != IdeObjectKind.TimeObject || IsTimeInRange( def.TimeOn, def.TimeOff, hour );

	/// <summary>
	/// Rotación que el juego le da a la instancia, como cuaternión estándar (x, y, z, w) en ejes del juego. Port de
	/// <c>CFileLoader::LoadObjectInstance</c>: si |x| o |y| del archivo pasan de 0,05 (o la instancia es <c>DontStream</c>
	/// con x e y distintos de 0) niega la parte imaginaria y hace <c>CMatrix::SetRotate(q)</c>, que es la matriz estándar
	/// del cuaternión (columna derecha = (1−2(y²+z²), 2(xy+zw), 2(xz−yw))). Si no, solo rumbo:
	/// <c>SetHeading( acos(w) · (z &lt; 0 ? 2 : −2) )</c>, que <b>descarta</b> la inclinación pequeña de x e y.
	/// </summary>
	public static GtaQuat EntityRotation( IplInstance inst )
	{
		var q = inst.RotationFile;
		if ( MathF.Abs( q.X ) > 0.05f || MathF.Abs( q.Y ) > 0.05f || (inst.DontStream && q.X != 0f && q.Y != 0f) )
			return new GtaQuat( -q.X, -q.Y, -q.Z, q.W );

		// APROXIMACIÓN: w se recorta a [−1, 1]; acos de un w apenas mayor que 1 daría NaN en el juego.
		var heading = MathF.Acos( Math.Clamp( q.W, -1f, 1f ) ) * (q.Z < 0f ? 2f : -2f);
		return HeadingToQuat( heading );
	}

	/// <summary>¿Usa el juego el atajo de solo rumbo con esta instancia? (ver <see cref="EntityRotation"/>).</summary>
	public static bool UsesHeadingOnly( IplInstance inst )
	{
		var q = inst.RotationFile;
		return !(MathF.Abs( q.X ) > 0.05f || MathF.Abs( q.Y ) > 0.05f || (inst.DontStream && q.X != 0f && q.Y != 0f));
	}

	/// <summary>Rotación alrededor de Z (rumbo del juego en radianes, antihorario visto desde arriba: <c>CMatrix::SetRotateZOnly</c>).</summary>
	public static GtaQuat HeadingToQuat( float heading ) => new GtaQuat( 0f, 0f, MathF.Sin( heading * 0.5f ), MathF.Cos( heading * 0.5f ) );

	/// <summary>
	/// Rumbo del juego (radianes) → dirección hacia adelante: rumbo 0 mira a +Y (norte) y crece antihorario
	/// (<c>CPlaceable::SetHeading</c> + <c>CMatrix::SetRotateZOnly</c>: forward = (−sen h, cos h, 0)).
	/// </summary>
	public static RwV3 HeadingForward( float heading ) => new RwV3( -MathF.Sin( heading ), MathF.Cos( heading ), 0f );

	/// <summary>
	/// Entrada/salida (<c>enex</c>) de un área por nombre (sin mayúsculas), o null. Sirve para ubicar puntos de los datos
	/// (la puerta de la casa de CJ es <c>CARLS</c> en <c>LAe2.ipl</c>, área 0).
	/// </summary>
	public static IplEntryExit FindEntryExit( MapData map, string name, int area )
	{
		foreach ( var li in map.Ipls )
			foreach ( var e in li.Ipl.EntryExits )
				if ( e.Area == area && string.Equals( e.Name, name, StringComparison.OrdinalIgnoreCase ) )
					return e;
		return null;
	}

	/// <summary>
	/// Índices globales de las instancias que son el LOD de alguna otra (las que el juego cambia por su detalle cuando está
	/// cerca: <c>CRenderer</c> dibuja el LOD solo si el detalle no está o está lejos).
	/// </summary>
	public static HashSet<int> LodTargets( MapData map )
	{
		var lods = new HashSet<int>();
		foreach ( var mi in map.Instances )
			if ( mi.Lod >= 0 ) lods.Add( mi.Lod );
		return lods;
	}
}
