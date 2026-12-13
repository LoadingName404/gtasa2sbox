using System;
using System.Collections.Generic;
using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.Plants;

/// <summary>
/// Una entidad con triángulos de colisión que crean plantas u objetos (<c>CPlantColEntEntry</c> sobre un <c>CBuilding</c> con
/// <c>bAtomicFlag0x200</c>): solo los triángulos con superficie <c>PROC_PLANT</c>/<c>PROC_OBJ</c> de <c>surfinfo.dat</c>, ya en metros del
/// juego (mundo) y con el orden de vértices del COL.
/// </summary>
public sealed class PlantSource
{
	/// <summary>Identifica la entidad (el índice de instancia del mapa).</summary>
	public int Key;
	public RwV3 Center;
	public float Radius;
	public RwV3[] Vertices = Array.Empty<RwV3>();
	/// <summary>Índices (de tres en tres) en <see cref="Vertices"/>.</summary>
	public int[] Indices = Array.Empty<int>();
	public byte[] Material = Array.Empty<byte>();
	public byte[] Light = Array.Empty<byte>();
	public int TriangleCount => Material.Length;

	/// <summary><c>CPlantMgr::_CalcDistanceSqrToEntity</c>: distancia de un punto a la esfera de la entidad (0 dentro).</summary>
	public float DistanceTo( RwV3 p )
	{
		var d = (p - Center).Length;
		return d > Radius ? d - Radius : d;
	}
}

/// <summary>
/// Qué triángulos crean plantas alrededor de la cámara: <c>CPlantMgr::_ProcessEntryCollisionDataSections_AddLocTris</c> sin el estado entre
/// cuadros. Un triángulo cuenta si alguno de sus 7 puntos (vértices, centro y puntos medios) está a menos de <see cref="PlantScatter.PlantsMaxDistance"/>
/// de la cámara y su superficie crea plantas u objetos (<see cref="SurfaceInfo.ProcPlant"/>/<see cref="SurfaceInfo.ProcObj"/>). Quedan hasta
/// <see cref="PlantScatter.MaxTriangles"/>. APROXIMACIÓN: el juego se queda con los primeros que encuentra (orden de la caché, que cambia con la
/// cámara); aquí los más cercanos al centro de la cámara, para que no parpadeen.
/// </summary>
public static class PlantField
{
	/// <summary>v' = q v q* (cuaternión estándar x, y, z, w).</summary>
	public static RwV3 Rotate( GtaQuat q, RwV3 v )
	{
		var u = new RwV3( q.X, q.Y, q.Z );
		var t = RwV3.Cross( u, v ) * 2f;
		return v + t * q.W + RwV3.Cross( u, t );
	}

	/// <summary>
	/// Arma la fuente de una instancia: solo los triángulos del COL con superficie que crea plantas u objetos, llevados al mundo con la
	/// posición y rotación de la instancia. Null si no tiene ninguno (la entidad no es "amiga de plantas", <c>SetPlantFriendlyFlagInAtomicMI</c>).
	/// </summary>
	public static PlantSource BuildSource( int key, ColModel col, SurfaceTable table, RwV3 pos, GtaQuat rot )
	{
		if ( col == null || col.Triangles.Length == 0 ) return null;
		var keep = new List<int>();
		for ( var i = 0; i < col.Triangles.Length; i++ )
		{
			var t = col.Triangles[i];
			if ( t.A == t.B || t.B == t.C || t.A == t.C ) continue;
			var s = table.Get( t.Material );
			if ( s.ProcPlant || s.ProcObj ) keep.Add( i );
		}
		if ( keep.Count == 0 ) return null;

		var src = new PlantSource { Key = key, Material = new byte[keep.Count], Light = new byte[keep.Count], Indices = new int[keep.Count * 3] };
		var map = new Dictionary<int, int>();
		var verts = new List<RwV3>();
		int V( int i )
		{
			if ( map.TryGetValue( i, out var n ) ) return n;
			verts.Add( Rotate( rot, col.Vertices[i] ) + pos );
			return map[i] = verts.Count - 1;
		}
		for ( var k = 0; k < keep.Count; k++ )
		{
			var t = col.Triangles[keep[k]];
			src.Indices[k * 3] = V( t.A ); src.Indices[k * 3 + 1] = V( t.B ); src.Indices[k * 3 + 2] = V( t.C );
			src.Material[k] = t.Material; src.Light[k] = t.Light;
		}
		src.Vertices = verts.ToArray();
		src.Center = Rotate( rot, col.BoundsSphere.Center ) + pos;
		src.Radius = col.BoundsSphere.Radius;
		return src;
	}

	/// <summary>Las superficies de <c>surfinfo.dat</c> que crean plantas / objetos (<c>CreatesPlants</c>, <c>CreatesObjects</c>).</summary>
	public static bool CreatesPlants( SurfaceTable table, int surface ) => table.Get( surface ).ProcPlant;
	public static bool CreatesObjects( SurfaceTable table, int surface ) => table.Get( surface ).ProcObj;

	/// <summary><c>SetPlantFriendlyFlagInAtomicMI</c>: ¿alguna superficie del modelo crea plantas u objetos?</summary>
	public static bool IsPlantFriendly( SurfaceTable table, IEnumerable<byte> materials )
	{
		foreach ( var m in materials )
		{
			var s = table.Get( m );
			if ( s.ProcPlant || s.ProcObj ) return true;
		}
		return false;
	}

	/// <summary>Las entidades de <paramref name="candidates"/> a menos de 340 m (o su esfera), las 40 más cercanas (<c>MAX_NUM_PROC_OBJECTS</c>).</summary>
	public static List<PlantSource> NearSources( IEnumerable<PlantSource> candidates, RwV3 cam )
	{
		var list = new List<(float D, PlantSource S)>();
		foreach ( var s in candidates )
		{
			var d = s.DistanceTo( cam );
			if ( d <= PlantScatter.ProcObjectsMaxDistance ) list.Add( (d, s) );
		}
		list.Sort( ( a, b ) => a.D.CompareTo( b.D ) );
		var result = new List<PlantSource>( Math.Min( list.Count, PlantScatter.MaxEntities ) );
		for ( var i = 0; i < list.Count && i < PlantScatter.MaxEntities; i++ ) result.Add( list[i].S );
		return result;
	}

	/// <summary>Los triángulos cercanos a <paramref name="cam"/> que crean plantas u objetos, los 256 más cercanos.</summary>
	public static List<PlantTri> Collect( IReadOnlyList<PlantSource> sources, RwV3 cam, SurfaceTable table, PlantsFile plants )
	{
		var found = new List<(float D, PlantTri T)>();
		const float max2 = PlantScatter.PlantsMaxDistance * PlantScatter.PlantsMaxDistance;
		foreach ( var s in sources )
		{
			// La esfera de la entidad no llega a 100 m de la cámara: ningún triángulo cuenta.
			if ( s.DistanceTo( cam ) > PlantScatter.PlantsMaxDistance ) continue;
			for ( var i = 0; i < s.TriangleCount; i++ )
			{
				RwV3 a = s.Vertices[s.Indices[i * 3]], b = s.Vertices[s.Indices[i * 3 + 1]], c = s.Vertices[s.Indices[i * 3 + 2]];
				var centroid = (a + b + c) * (1f / 3f);
				if ( Dist2( a, cam ) >= max2 && Dist2( b, cam ) >= max2 && Dist2( c, cam ) >= max2 && Dist2( centroid, cam ) >= max2
					&& Dist2( (a + b) * 0.5f, cam ) >= max2 && Dist2( (a + c) * 0.5f, cam ) >= max2 && Dist2( (b + c) * 0.5f, cam ) >= max2 )
					continue;

				var surf = s.Material[i];
				var cp = CreatesPlants( table, surf );
				var co = CreatesObjects( table, surf );
				if ( !cp && !co ) continue;
				if ( !PlantScatter.TryMake( a, b, c, surf, s.Light[i], cp, co, plants, out var tri ) ) continue;
				tri.SourceKey = s.Key;
				tri.Index = i;
				found.Add( (Dist2( centroid, cam ), tri) );
			}
		}
		found.Sort( ( x, y ) => x.D.CompareTo( y.D ) );
		var result = new List<PlantTri>( Math.Min( found.Count, PlantScatter.MaxTriangles ) );
		for ( var i = 0; i < found.Count && i < PlantScatter.MaxTriangles; i++ ) result.Add( found[i].T );
		return result;
	}

	static float Dist2( RwV3 a, RwV3 b ) { var d = a - b; return d.X * d.X + d.Y * d.Y + d.Z * d.Z; }
}

/// <summary>Un objeto procedural colocado (<c>ProcSurfaceInfo_c::AddObject</c>): sin el modelo ni la caja del COL, que son del llamador.</summary>
public struct ProcPlacement
{
	public ProcObjDef Def;
	public RwV3 Pos, Normal;
	/// <summary>Rotación (rad) sobre Z, o sobre la normal si va alineado.</summary>
	public float Rotation;
	public float ScaleXY, ScaleZ, OffsetZ;
	/// <summary>¿Alineado a la normal? (<c>m_Align &amp;&amp; normal.z &lt; 0,95</c>).</summary>
	public bool Aligned;
}

/// <summary>Porte de <c>ProcSurfaceInfo_c::AddObjects</c> (0x5A3850): dónde caen los objetos de una fila de <c>procobj.dat</c> en un triángulo.</summary>
public static class ProcObjects
{
	/// <summary>
	/// Objetos de <paramref name="def"/> para un triángulo, si su centro está a más de <c>MinDist</c> de la cámara. <paramref name="modelId"/> = id del
	/// modelo en el IDE (entra en la semilla). Determinista: la misma semilla por triángulo que el juego (<c>srand( suma de coordenadas + modelo )</c>).
	/// </summary>
	public static void Place( in PlantTri tri, ProcObjDef def, int modelId, RwV3 cam, List<ProcPlacement> output )
	{
		var center = (tri.V1 + tri.V2 + tri.V3) * (1f / 3f);
		var dc = center - cam;
		if ( dc.X * dc.X + dc.Y * dc.Y + dc.Z * dc.Z < def.MinDistSquared ) return;

		var vec1 = tri.V2 - tri.V1;
		var vec2 = tri.V3 - tri.V2;
		var vec3 = tri.V3 - tri.V1;
		var cross = RwV3.Cross( vec3, vec1 );
		var mag = cross.Length;
		if ( mag <= 0f ) return;
		var normal = cross * (1f / mag);

		if ( !def.UseGrid )
		{
			var density = mag * 0.5f * def.InvSpacingSquared;
			var sum = tri.V1.X + tri.V2.X + tri.V3.X + tri.V1.Y + tri.V2.Y + tri.V3.Y + tri.V1.Z + tri.V2.Z + tri.V3.Z + modelId;
			var rng = new MsvcRand( unchecked( (uint)(long)sum ) );
			for ( ; density > 0f; density -= 1f )
			{
				var cutOff = 1f;
				if ( density < 1f ) cutOff = rng.Range( 0f, 1f );
				if ( cutOff < density )
				{
					var o1 = rng.Range( 0f, 1f );
					var o2 = o1 * rng.Range( 0f, 1f );
					var pos = tri.V1 + vec1 * o1 + vec2 * o2;
					output.Add( Make( def, pos, normal, ref rng ) );
				}
			}
			return;
		}

		// Rejilla: un punto cada Spacing metros alineados al origen del mundo (como el juego, con int casts).
		float minX = MathF.Min( tri.V1.X, MathF.Min( tri.V2.X, tri.V3.X ) ), maxX = MathF.Max( tri.V1.X, MathF.Max( tri.V2.X, tri.V3.X ) );
		float minY = MathF.Min( tri.V1.Y, MathF.Min( tri.V2.Y, tri.V3.Y ) ), maxY = MathF.Max( tri.V1.Y, MathF.Max( tri.V2.Y, tri.V3.Y ) );
		var step = 1f / def.Spacing;
		var xEnd = (float)(int)((int)(maxX * step) + 1) * def.Spacing;
		var yEnd = (float)(int)((int)(maxY * step) + 1) * def.Spacing;
		var gridRng = new MsvcRand( 0 );
		for ( var x = (float)(int)((int)(minX * step) * def.Spacing); x < xEnd; x += def.Spacing )
		{
			// Como 0x5A3850: la fila Y vuelve a empezar en cada columna X.
			for ( var y = (float)(int)((int)(minY * step) * def.Spacing); y < yEnd; y += def.Spacing )
			{
				if ( !PointInTriangle2D( x, y, tri.V1, tri.V2, tri.V3, normal, out var z ) ) continue;
				output.Add( Make( def, new RwV3( x, y, z ), normal, ref gridRng ) );
			}
		}
	}

	static ProcPlacement Make( ProcObjDef def, RwV3 pos, RwV3 normal, ref MsvcRand rng )
	{
		var xy = rng.Range( def.MinScale, def.MaxScale );
		var z = rng.Range( def.MinScaleZ, def.MaxScaleZ );
		var rot = rng.Range( def.MinRotRad, def.MaxRotRad );
		var off = rng.Range( def.OffsetMinZ, def.OffsetMaxZ );
		return new ProcPlacement { Def = def, Pos = pos, Normal = normal, Rotation = rot, ScaleXY = xy, ScaleZ = z, OffsetZ = off, Aligned = def.Align && normal.Z < 0.95f };
	}

	/// <summary><c>ProcSurfaceInfo_c::IsPtInTriangle2D</c> (0x5A2F80): punto en el triángulo visto desde arriba y su altura por el plano.</summary>
	public static bool PointInTriangle2D( float x, float y, RwV3 v1, RwV3 v2, RwV3 v3, RwV3 n, out float z )
	{
		z = 0;
		if ( (v1.X - v2.X) * (v1.Y - y) + (v2.Y - v1.Y) * (v1.X - x) > 0f
			|| (v2.X - v3.X) * (v2.Y - y) + (v3.Y - v2.Y) * (v2.X - x) > 0f
			|| (v1.Y - v3.Y) * (v3.X - x) + (v3.X - v1.X) * (v3.Y - y) > 0f )
			return false;
		z = (-(n.X * x) - n.Y * y - -(v1.Z * n.Z + n.Y * v1.Y + n.X * v1.X)) / n.Z;
		return true;
	}
}
