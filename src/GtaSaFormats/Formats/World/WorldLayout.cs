using System;
using System.Collections.Generic;
using GtaSa.Formats.Col;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.World;

/// <summary>
/// El mundo tal como queda después de cargarlo (tarea 02e, paso 2): lo que <c>CFileLoader::LoadScene</c>,
/// <c>LinkLods</c> y <c>CEntity::Add</c> dejan en <c>CWorld</c> antes del primer cuadro. Datos fijos por instancia de
/// <see cref="MapData.Instances"/> (mismo índice) que usa <see cref="WorldScanner"/> en cada cuadro.
/// <list type="bullet">
/// <item><b>Enlaces de LOD</b> (<c>LinkLods</c>, 0x5B51E0, por cada IPL de texto con sus <c>_stream</c>): un hijo del IPL de
/// texto cuyo LOD tiene más de un hijo en ese momento se <b>desengancha</b> (el LOD pierde ese hijo) salvo que su modelo sea
/// dueño de su colisión (lo pone <c>SetupBigBuilding</c>); en ese caso el modelo pasa a distancia de dibujo 400. Si el LOD
/// tiene un solo hijo, su modelo toma la colisión del hijo (los LOD no tienen COL propio: de ahí su radio y su rectángulo). Los hijos
/// de los IPL binarios también pasan por ahí, pero el juego los borra enseguida (<c>RemoveRelatedIpls</c>) y los vuelve a
/// enganchar al cargarlos de verdad (<c>CIplStore::LoadIpl</c>): sus enlaces quedan como en el archivo.</item>
/// <item><b>Edificios grandes</b> (<c>SetupBigBuilding</c>, 0x533150): los de IPL de texto con hijos LOD o con
/// <c>m_fLODDistMultiplier · distancia &gt; 300</c>. En la carga el multiplicador todavía es 0 (solo lo escribe
/// <c>CCamera::Process</c>, 0x52B730; visto en Ghidra), así que en la práctica son los LOD con hijos. Van a las listas de
/// LOD (sectores de 200 m) y no tienen colisión.</item>
/// <item><b>Sectores</b> (<c>CEntity::Add</c>, 0x5348E0): el resto va a cada sector de 50 m que toca su rectángulo
/// envolvente (<c>GetBoundRect</c>: las cuatro esquinas de la caja del COL giradas con la entidad).</item>
/// </list>
/// Las instancias de otras áreas o sin definición en el IDE quedan fuera de los sectores (<c>IsInCurrentArea</c>), pero
/// cuentan como hijos de su LOD, igual que en el juego.
/// </summary>
public sealed class WorldLayout
{
	/// <summary><c>MAX_WORLD_UNITS</c>: el mundo va de −3000 a 3000 m en X e Y.</summary>
	public const float WorldUnits = 6000f;
	/// <summary><c>MAX_SECTORS_X/Y</c> (sectores de 50 m) y <c>MAX_LOD_PTR_LISTS_X/Y</c> (sectores de LOD de 200 m).</summary>
	public const int Sectors = 120, LodSectors = 30;
	public const float SectorSize = WorldUnits / Sectors, LodSectorSize = WorldUnits / LodSectors;
	/// <summary>Distancia de dibujo que <c>LinkLods</c> le pone a un modelo dueño de su colisión cuyo LOD tiene varios hijos.</summary>
	public const float OwnedColChildDrawDistance = 400f;

	public MapData Map { get; }
	public int Area { get; }
	public int Count { get; }

	/// <summary>LOD de cada instancia después de <c>LinkLods</c>, o −1.</summary>
	public int[] Lod { get; }
	/// <summary><c>m_nNumLodChildren</c>: hijos que tiene cada instancia como LOD (de todas las áreas).</summary>
	public int[] LodChildren { get; }
	/// <summary><c>m_bIsBIGBuilding</c>.</summary>
	public bool[] BigBuilding { get; }
	/// <summary>En el área pedida y con definición: la que el juego recorre.</summary>
	public bool[] Included { get; }
	/// <summary>Creada invisible (<see cref="WorldRules.IsCreatedInvisible"/>): no se dibuja ni se pide, pero tiene colisión.</summary>
	public bool[] Invisible { get; }
	/// <summary><c>m_fDrawDistance</c> del modelo (con el 400 de <c>LinkLods</c>).</summary>
	public float[] DrawDistance { get; }
	/// <summary>Radio de la esfera del COL (<c>GetColModel()->GetBoundRadius()</c>); 0 si el modelo no tiene COL.</summary>
	public float[] BoundRadius { get; }
	/// <summary>Posición de la instancia (m, ejes del juego).</summary>
	public RwV3[] Position { get; }

	// Listas de los sectores en formato compacto: los de [Start[s], Start[s+1]) en Items.
	readonly int[] _sectorStart, _sectorItems, _lodStart, _lodItems;

	/// <summary>Cuentas de la carga, para el log y <c>GtaSaTool world-stream</c>.</summary>
	public int UnlinkedTextChildren { get; private set; }
	public int ModelsTo400 { get; private set; }
	public int BigBuildings { get; private set; }
	public int WithoutBounds { get; private set; }
	public int ColFromChild { get; private set; }

	public static float SectorfX( float x ) => x / SectorSize + Sectors / 2;
	public static int SectorX( float x ) => (int)MathF.Floor( SectorfX( x ) );
	public static float LodSectorfX( float x ) => x / LodSectorSize + LodSectors / 2;
	public static int LodSectorX( float x ) => (int)MathF.Floor( LodSectorfX( x ) );
	/// <summary><c>CWorld::GetSectorPosX</c>: borde inferior del sector (m).</summary>
	public static float SectorPos( int s ) => (s - Sectors / 2) * SectorSize;
	public static float LodSectorPos( int s ) => (s - LodSectors / 2) * LodSectorSize;

	/// <summary>Instancias del sector de 50 m (x, y): índices en [<paramref name="start"/>, <paramref name="end"/>) de <see cref="SectorItems"/>.</summary>
	public void SectorRange( int sx, int sy, out int start, out int end )
	{
		var s = sy * Sectors + sx;
		start = _sectorStart[s]; end = _sectorStart[s + 1];
	}

	public void LodSectorRange( int sx, int sy, out int start, out int end )
	{
		var s = sy * LodSectors + sx;
		start = _lodStart[s]; end = _lodStart[s + 1];
	}

	public int[] SectorItems => _sectorItems;
	public int[] LodSectorItems => _lodItems;

	/// <param name="bounds">Cajas del COL por nombre de modelo (null si no tiene); sin esto los sectores usan solo la posición.</param>
	public WorldLayout( MapData map, int area, Func<string, ColBounds?> bounds )
	{
		Map = map;
		Area = area;
		var n = Count = map.Instances.Count;
		Lod = new int[n];
		LodChildren = new int[n];
		BigBuilding = new bool[n];
		Included = new bool[n];
		Invisible = new bool[n];
		DrawDistance = new float[n];
		BoundRadius = new float[n];
		Position = new RwV3[n];

		for ( var i = 0; i < n; i++ )
		{
			var mi = map.Instances[i];
			Lod[i] = mi.Def != null && mi.Lod >= 0 && map.Instances[mi.Lod].Def != null ? mi.Lod : -1;
			Position[i] = mi.Inst.Pos;
		}

		var boundsCache = new Dictionary<string, ColBounds?>( StringComparer.OrdinalIgnoreCase );
		ColBounds? Bounds( string model )
		{
			if ( !boundsCache.TryGetValue( model, out var r ) ) boundsCache[model] = r = bounds?.Invoke( model );
			return r;
		}
		var drawOverride = LinkLods( m => Bounds( m ) != null, out var colFrom );

		var boxes = new ColBounds?[n];
		for ( var i = 0; i < n; i++ )
		{
			var mi = map.Instances[i];
			if ( mi.Def == null ) continue;
			if ( Lod[i] >= 0 ) LodChildren[Lod[i]]++;
			DrawDistance[i] = drawOverride.Contains( mi.Def.Id ) ? OwnedColChildDrawDistance : mi.Def.DrawDistance;
			Included[i] = WorldRules.IsInArea( mi.Inst.Interior, area );
			Invisible[i] = WorldRules.IsCreatedInvisible( mi.Def );
			// LinkLods: el modelo LOD con un hijo usa la colisión del hijo (SetColModel), si el hijo tiene.
			var colModel = mi.Def.Model;
			if ( colFrom.TryGetValue( mi.Def.Id, out var child ) ) colModel = child;
			var b = Bounds( colModel );
			boxes[i] = b;
			if ( b == null ) { if ( Included[i] ) WithoutBounds++; }
			else BoundRadius[i] = b.Value.Sphere.Radius;
			if ( BigBuilding[i] && Included[i] ) BigBuildings++;
		}

		(_sectorStart, _sectorItems) = BuildSectors( false, boxes );
		ColFromChild = colFrom.Count;
		(_lodStart, _lodItems) = BuildSectors( true, boxes );
	}

	/// <summary>
	/// Port de <c>LinkLods</c> (0x5B51E0) para cada IPL de texto de <c>gta.dat</c> en orden, con sus <c>_stream</c>
	/// (<c>SetupRelatedIpls</c> los carga antes con <c>LoadIplBoundingBox</c>, que engancha y cuenta los hijos con LOD).
	/// Deja <see cref="Lod"/> y <see cref="BigBuilding"/> de las instancias de texto y devuelve los modelos que pasan a 400.
	/// </summary>
	HashSet<int> LinkLods( Func<string, bool> hasCol, out Dictionary<int, string> colFrom )
	{
		var map = Map;
		colFrom = new Dictionary<int, string>();
		var ownsCol = new HashSet<int>(); // bDoWeOwnTheColModel por modelo (persiste entre IPL)
		var to400 = new HashSet<int>();
		var count = new Dictionary<int, int>();
		var seq = new List<(int Instance, bool Text)>();
		for ( var k = 0; k < map.Ipls.Count; k++ )
		{
			if ( map.Ipls[k].StaticIpl >= 0 ) continue;
			count.Clear();
			seq.Clear();
			AddIpl( k, true );
			for ( var j = 0; j < map.Ipls.Count; j++ )
				if ( map.Ipls[j].StaticIpl == k ) AddIpl( j, false );

			foreach ( var (i, text) in seq )
			{
				var def = map.Instances[i].Def;
				// m_nNumLodChildren != 0 || m_fLODDistMultiplier (0 en la carga) · distancia > 300.
				if ( count.TryGetValue( i, out var own ) && own != 0 )
				{
					if ( text ) BigBuilding[i] = true;
					ownsCol.Add( def.Id );
				}
				var lod = Lod[i];
				if ( lod < 0 ) continue;
				if ( count[lod] == 1 )
				{
					// El modelo del LOD toma la colisión del hijo si el hijo tiene (por modelo: vale para todas sus instancias).
					if ( hasCol( def.Model ) ) colFrom[map.Instances[lod].Def.Id] = def.Model;
					continue;
				}
				if ( ownsCol.Contains( def.Id ) ) { to400.Add( def.Id ); continue; }
				count[lod]--;
				if ( text ) { Lod[i] = -1; UnlinkedTextChildren++; }
			}
		}
		ModelsTo400 = to400.Count;
		return to400;

		void AddIpl( int ipl, bool text )
		{
			var li = map.Ipls[ipl];
			for ( var j = 0; j < li.Ipl.Instances.Count; j++ )
			{
				var i = li.FirstInstance + j;
				if ( map.Instances[i].Def == null ) continue; // LoadObjectInstance no crea nada
				var lod = Lod[i];
				// LoadIplBoundingBox solo agrega a la lista las del stream que tienen LOD.
				if ( !text && lod < 0 ) continue;
				if ( lod >= 0 ) count[lod] = count.TryGetValue( lod, out var c ) ? c + 1 : 1;
				seq.Add( (i, text) );
			}
		}
	}

	(int[] Start, int[] Items) BuildSectors( bool lodLists, ColBounds?[] boxes )
	{
		var size = lodLists ? LodSectors : Sectors;
		var lists = new List<int>[size * size];
		for ( var i = 0; i < Count; i++ )
		{
			if ( !Included[i] || BigBuilding[i] != lodLists ) continue;
			BoundRect( i, boxes[i], out var left, out var bottom, out var right, out var top );
			// CEntity::Add: el rectángulo se recorta a [−3000, 3000).
			left = MathF.Max( left, -3000f ); bottom = MathF.Max( bottom, -3000f );
			right = MathF.Min( right, 2999f ); top = MathF.Min( top, 2999f );
			int x0, x1, y0, y1;
			if ( lodLists ) { x0 = LodSectorX( left ); x1 = LodSectorX( right ); y0 = LodSectorX( bottom ); y1 = LodSectorX( top ); }
			else { x0 = SectorX( left ); x1 = SectorX( right ); y0 = SectorX( bottom ); y1 = SectorX( top ); }
			x0 = Math.Clamp( x0, 0, size - 1 ); x1 = Math.Clamp( x1, 0, size - 1 );
			y0 = Math.Clamp( y0, 0, size - 1 ); y1 = Math.Clamp( y1, 0, size - 1 );
			for ( var y = y0; y <= y1; y++ )
				for ( var x = x0; x <= x1; x++ )
					(lists[y * size + x] ??= new List<int>()).Add( i );
		}
		var start = new int[lists.Length + 1];
		var total = 0;
		for ( var s = 0; s < lists.Length; s++ ) { start[s] = total; total += lists[s]?.Count ?? 0; }
		start[lists.Length] = total;
		var items = new int[total];
		for ( var s = 0; s < lists.Length; s++ )
			lists[s]?.CopyTo( items, start[s] );
		return (start, items);
	}

	/// <summary><c>CEntity::GetBoundRect</c> (0x534120): las esquinas (min, max) y (max.x/min.x cambiados) de la caja, giradas.</summary>
	void BoundRect( int i, ColBounds? b, out float left, out float bottom, out float right, out float top )
	{
		var p = Position[i];
		left = right = p.X; bottom = top = p.Y;
		if ( b == null ) return;
		var q = WorldRules.EntityRotation( Map.Instances[i].Inst );
		var min = b.Value.Min; var max = b.Value.Max;
		left = bottom = float.MaxValue; right = top = float.MinValue;
		Stretch( Rotate( q, min ) + p, ref left, ref bottom, ref right, ref top );
		Stretch( Rotate( q, max ) + p, ref left, ref bottom, ref right, ref top );
		Stretch( Rotate( q, new RwV3( max.X, min.Y, min.Z ) ) + p, ref left, ref bottom, ref right, ref top );
		Stretch( Rotate( q, new RwV3( min.X, max.Y, max.Z ) ) + p, ref left, ref bottom, ref right, ref top );
	}

	static void Stretch( RwV3 v, ref float left, ref float bottom, ref float right, ref float top )
	{
		left = MathF.Min( left, v.X ); right = MathF.Max( right, v.X );
		bottom = MathF.Min( bottom, v.Y ); top = MathF.Max( top, v.Y );
	}

	/// <summary>v' = q v q*.</summary>
	static RwV3 Rotate( GtaQuat q, RwV3 v )
	{
		var u = new RwV3( q.X, q.Y, q.Z );
		var t = RwV3.Cross( u, v ) * 2f;
		return v + t * q.W + RwV3.Cross( u, t );
	}
}
