using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Data;

/// <summary>Grupo de adhesión de una superficie (<c>eAdhesionGroup</c>), para la fricción entre materiales (<c>surface.dat</c>).</summary>
public enum AdhesionGroup { Rubber = 0, Hard, Road, Loose, Sand, Wet }

/// <summary>Efecto de bala de una superficie (<c>eBulletFX</c>).</summary>
public enum BulletFx { None = 0, Sparks, Sand, Wood, Dust }

/// <summary>Una fila de <c>surfinfo.dat</c> (<c>SurfaceInfo_c</c> de gta-reversed), más los flags de audio de <c>surfaud.dat</c>.</summary>
public sealed class SurfaceInfo
{
	/// <summary>Índice de la superficie (<c>eSurfaceType</c>): el que lleva cada triángulo de un COL.</summary>
	public int Id;
	public string Name;
	public AdhesionGroup Adhesion;
	public float TyreGrip, WetGrip;
	/// <summary>DEFAULT, SANDY o MUDDY (se conserva el texto).</summary>
	public string Skidmark;
	/// <summary>NONE o SPARKS.</summary>
	public string FrictionEffect;
	public bool SoftLand, SeeThrough, ShootThrough, Sand, Water, ShallowWater, Beach, SteepSlope, Glass, Stairs, Skateable, Pavement;
	/// <summary>0 no, 1 algo, 2 áspera, 3 muy áspera (vibración del mando).</summary>
	public int Roughness;
	/// <summary>0 no, 1 inflamable, 2 muy.</summary>
	public int Flammability;
	public bool Sparks, CantSprint, Footsteps, FootDust, CarDirt, CarClean;
	public bool WheelGrass, WheelGravel, WheelMud, WheelDust, WheelSand, WheelSpray, ProcPlant, ProcObj, Climbable;
	public BulletFx Bullet;

	// surfaud.dat (null hasta leerlo con SurfaceTable.ReadAudio)
	public bool AudioConcrete, AudioGrass, AudioSand, AudioGravel, AudioWood, AudioWater, AudioMetal, AudioLongGrass, AudioTile;
}

/// <summary>
/// Tabla de superficies del juego: <c>data/surfinfo.dat</c> + <c>data/surfaud.dat</c> + <c>data/surface.dat</c>
/// (<c>SurfaceInfos_c::Init</c>). El id de una superficie es el de <c>eSurfaceType</c>, que el juego resuelve por nombre
/// con una tabla fija en el ejecutable (<c>GetSurfaceIdFromName</c>, 0x55D220): <see cref="Names"/> es esa tabla.
/// Un nombre desconocido cae en DEFAULT (id 0), como en el juego.
/// </summary>
public sealed class SurfaceTable
{
	/// <summary>Nombres por id (<c>eSurfaceType</c> 0..178), copiados de <c>SurfaceInfos_c::GetSurfaceIdFromName</c>.</summary>
	public static string[] Names => new[]
	{
		"DEFAULT", "TARMAC", "TARMAC_FUCKED", "TARMAC_REALLYFUCKED", "PAVEMENT", "PAVEMENT_FUCKED", "GRAVEL", "FUCKED_CONCRETE",
		"PAINTED_GROUND", "GRASS_SHORT_LUSH", "GRASS_MEDIUM_LUSH", "GRASS_LONG_LUSH", "GRASS_SHORT_DRY", "GRASS_MEDIUM_DRY",
		"GRASS_LONG_DRY", "GOLFGRASS_ROUGH", "GOLFGRASS_SMOOTH", "STEEP_SLIDYGRASS", "STEEP_CLIFF", "FLOWERBED", "MEADOW",
		"WASTEGROUND", "WOODLANDGROUND", "VEGETATION", "MUD_WET", "MUD_DRY", "DIRT", "DIRTTRACK", "SAND_DEEP", "SAND_MEDIUM",
		"SAND_COMPACT", "SAND_ARID", "SAND_MORE", "SAND_BEACH", "CONCRETE_BEACH", "ROCK_DRY", "ROCK_WET", "ROCK_CLIFF",
		"WATER_RIVERBED", "WATER_SHALLOW", "CORNFIELD", "HEDGE", "WOOD_CRATES", "WOOD_SOLID", "WOOD_THIN", "GLASS",
		"GLASS_WINDOWS_LARGE", "GLASS_WINDOWS_SMALL", "EMPTY1", "EMPTY2", "GARAGE_DOOR", "THICK_METAL_PLATE", "SCAFFOLD_POLE",
		"LAMP_POST", "METAL_GATE", "METAL_CHAIN_FENCE", "GIRDER", "FIRE_HYDRANT", "CONTAINER", "NEWS_VENDOR", "WHEELBASE",
		"CARDBOARDBOX", "PED", "CAR", "CAR_PANEL", "CAR_MOVINGCOMPONENT", "TRANSPARENT_CLOTH", "RUBBER", "PLASTIC",
		"TRANSPARENT_STONE", "WOOD_BENCH", "CARPET", "FLOORBOARD", "STAIRSWOOD", "P_SAND", "P_SAND_DENSE", "P_SAND_ARID",
		"P_SAND_COMPACT", "P_SAND_ROCKY", "P_SANDBEACH", "P_GRASS_SHORT", "P_GRASS_MEADOW", "P_GRASS_DRY", "P_WOODLAND",
		"P_WOODDENSE", "P_ROADSIDE", "P_ROADSIDEDES", "P_FLOWERBED", "P_WASTEGROUND", "P_CONCRETE", "P_OFFICEDESK",
		"P_711SHELF1", "P_711SHELF2", "P_711SHELF3", "P_RESTUARANTTABLE", "P_BARTABLE", "P_UNDERWATERLUSH",
		"P_UNDERWATERBARREN", "P_UNDERWATERCORAL", "P_UNDERWATERDEEP", "P_RIVERBED", "P_RUBBLE", "P_BEDROOMFLOOR",
		"P_KIRCHENFLOOR", "P_LIVINGRMFLOOR", "P_CORRIDORFLOOR", "P_711FLOOR", "P_FASTFOODFLOOR", "P_SKANKYFLOOR", "P_MOUNTAIN",
		"P_MARSH", "P_BUSHY", "P_BUSHYMIX", "P_BUSHYDRY", "P_BUSHYMID", "P_GRASSWEEFLOWERS", "P_GRASSDRYTALL",
		"P_GRASSLUSHTALL", "P_GRASSGRNMIX", "P_GRASSBRNMIX", "P_GRASSLOW", "P_GRASSROCKY", "P_GRASSSMALLTREES", "P_DIRTROCKY",
		"P_DIRTWEEDS", "P_GRASSWEEDS", "P_RIVEREDGE", "P_POOLSIDE", "P_FORESTSTUMPS", "P_FORESTSTICKS", "P_FORRESTLEAVES",
		"P_DESERTROCKS", "P_FORRESTDRY", "P_SPARSEFLOWERS", "P_BUILDINGSITE", "P_DOCKLANDS", "P_INDUSTRIAL", "P_INDUSTJETTY",
		"P_CONCRETELITTER", "P_ALLEYRUBISH", "P_JUNKYARDPILES", "P_JUNKYARDGRND", "P_DUMP", "P_CACTUSDENSE", "P_AIRPORTGRND",
		"P_CORNFIELD", "P_GRASSLIGHT", "P_GRASSLIGHTER", "P_GRASSLIGHTER2", "P_GRASSMID1", "P_GRASSMID2", "P_GRASSDARK",
		"P_GRASSDARK2", "P_GRASSDIRTMIX", "P_RIVERBEDSTONE", "P_RIVERBEDSHALLOW", "P_RIVERBEDWEEDS", "P_SEAWEED", "DOOR",
		"PLASTICBARRIER", "PARKGRASS", "STAIRSSTONE", "STAIRSMETAL", "STAIRSCARPET", "FLOORMETAL", "FLOORCONCRETE", "BIN_BAG",
		"THIN_METAL_SHEET", "METAL_BARREL", "PLASTIC_CONE", "PLASTIC_DUMPSTER", "METAL_DUMPSTER", "WOOD_PICKET_FENCE",
		"WOOD_SLATTED_FENCE", "WOOD_RANCH_FENCE", "UNBREAKABLE_GLASS", "HAY_BALE", "GORE", "RAILTRACK",
	};

	/// <summary>Cantidad de superficies de <c>eSurfaceType</c> (<c>TOTAL_NUM_SURFACE_TYPES</c>).</summary>
	public const int Count = 179;

	/// <summary>Superficies por id; las que no aparecen en <c>surfinfo.dat</c> quedan con los valores por defecto (todo en 0).</summary>
	public SurfaceInfo[] Surfaces = new SurfaceInfo[Count];

	/// <summary>Límites de adhesión entre grupos (<c>surface.dat</c>), simétrica: <c>[Rubber..Wet, Rubber..Wet]</c>.</summary>
	public float[,] AdhesiveLimits = new float[6, 6];

	/// <summary>Filas de <c>surfinfo.dat</c> cuyo nombre no es de la tabla fija (el juego las funde con DEFAULT).</summary>
	public List<string> UnknownNames = new List<string>();

	static readonly Dictionary<string, int> IdByName = BuildIds();

	static Dictionary<string, int> BuildIds()
	{
		var d = new Dictionary<string, int>( StringComparer.Ordinal );
		var names = Names;
		for ( var i = 0; i < names.Length; i++ ) d[names[i]] = i;
		return d;
	}

	/// <summary>Id de una superficie por nombre (<c>GetSurfaceIdFromName</c>); DEFAULT (0) si no existe.</summary>
	public static int IdFromName( string name ) => name != null && IdByName.TryGetValue( name, out var id ) ? id : 0;

	/// <summary>Superficie por id; si está fuera de rango, DEFAULT.</summary>
	public SurfaceInfo Get( int id ) => id >= 0 && id < Count ? Surfaces[id] : Surfaces[0];

	public SurfaceTable()
	{
		for ( var i = 0; i < Count; i++ ) Surfaces[i] = new SurfaceInfo { Id = i, Name = Names[i], Skidmark = "DEFAULT", FrictionEffect = "NONE" };
	}

	/// <summary>Lee <c>surfinfo.dat</c> (y opcionalmente <c>surfaud.dat</c> y <c>surface.dat</c>, que pueden ser null).</summary>
	public static SurfaceTable Parse( byte[] surfInfo, byte[] surfAud = null, byte[] surface = null )
	{
		var t = new SurfaceTable();
		t.ReadSurfInfo( surfInfo );
		if ( surfAud != null ) t.ReadAudio( surfAud );
		if ( surface != null ) t.ReadAdhesion( surface );
		return t;
	}

	static IEnumerable<string[]> Rows( byte[] data, char comment )
	{
		var text = Encoding.ASCII.GetString( data );
		foreach ( var raw in text.Split( '\n' ) )
		{
			var line = raw.Trim();
			if ( line.Length == 0 || line[0] == comment ) continue;
			yield return line.Split( new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries );
		}
	}

	static int Int( string[] f, int i, string what )
	{
		if ( i >= f.Length || !int.TryParse( f[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v ) )
			throw new InvalidDataException( $"{what}: campo {i} ausente o no numérico en '{string.Join( " ", f )}'." );
		return v;
	}

	static float Flt( string[] f, int i, string what )
	{
		if ( i >= f.Length || !float.TryParse( f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v ) )
			throw new InvalidDataException( $"{what}: campo {i} ausente o no numérico en '{string.Join( " ", f )}'." );
		return v;
	}

	/// <summary>
	/// <c>surfinfo.dat</c>: 36 campos por fila (<c>SurfaceInfo::Read</c>): nombre, grupo de adhesión, TYRE_GRIP, WET_GRIP, SKIDMARK,
	/// FRICTION_EFFECT, 29 enteros (SOFTLAND…CLIMBABLE) y BULLET_FX; lo que sigue (el nombre repetido) se ignora.
	/// </summary>
	public void ReadSurfInfo( byte[] data )
	{
		foreach ( var f in Rows( data, '#' ) )
		{
			if ( f.Length < 36 ) throw new InvalidDataException( $"surfinfo.dat: '{f[0]}' tiene {f.Length} campos, se esperan 36." );
			if ( !IdByName.TryGetValue( f[0], out var id ) ) { UnknownNames.Add( f[0] ); id = 0; }
			var s = Surfaces[id];

			var group = f[1];
			s.Adhesion = group switch
			{
				"RUBBER" => AdhesionGroup.Rubber,
				"HARD" => AdhesionGroup.Hard,
				"ROAD" => AdhesionGroup.Road,
				"LOOSE" => AdhesionGroup.Loose,
				"SAND" => AdhesionGroup.Sand,
				"WET" => AdhesionGroup.Wet,
				_ => throw new InvalidDataException( $"surfinfo.dat: grupo de adhesión '{group}' desconocido en {f[0]}." ),
			};
			s.TyreGrip = Flt( f, 2, "surfinfo.dat" );
			s.WetGrip = Flt( f, 3, "surfinfo.dat" );
			s.Skidmark = f[4];
			s.FrictionEffect = f[5];

			var i = 6;
			bool B() => Int( f, i++, "surfinfo.dat" ) != 0;
			s.SoftLand = B(); s.SeeThrough = B(); s.ShootThrough = B(); s.Sand = B();
			s.Water = B(); s.ShallowWater = B(); s.Beach = B(); s.SteepSlope = B();
			s.Glass = B(); s.Stairs = B(); s.Skateable = B(); s.Pavement = B();
			s.Roughness = Int( f, i++, "surfinfo.dat" ); s.Flammability = Int( f, i++, "surfinfo.dat" ); s.Sparks = B(); s.CantSprint = B();
			s.Footsteps = B(); s.FootDust = B(); s.CarDirt = B(); s.CarClean = B();
			s.WheelGrass = B(); s.WheelGravel = B(); s.WheelMud = B(); s.WheelDust = B();
			s.WheelSand = B(); s.WheelSpray = B(); s.ProcPlant = B(); s.ProcObj = B();
			s.Climbable = B();
			s.Bullet = f[i] switch
			{
				"NONE" => BulletFx.None,
				"SPARKS" => BulletFx.Sparks,
				"SAND" => BulletFx.Sand,
				"WOOD" => BulletFx.Wood,
				"DUST" => BulletFx.Dust,
				_ => throw new InvalidDataException( $"surfinfo.dat: BULLET_FX '{f[i]}' desconocido en {f[0]}." ),
			};
		}
	}

	/// <summary><c>surfaud.dat</c>: nombre + 9 banderas (CON GRS SND GRV WOD WTR MTL LGS TIL). Solo se parsea: sirve a la fase de sonido.</summary>
	public void ReadAudio( byte[] data )
	{
		foreach ( var f in Rows( data, '#' ) )
		{
			if ( f.Length < 10 ) throw new InvalidDataException( $"surfaud.dat: '{f[0]}' tiene {f.Length} campos, se esperan 10." );
			var s = Surfaces[IdFromName( f[0] )];
			s.AudioConcrete = Int( f, 1, "surfaud.dat" ) != 0; s.AudioGrass = Int( f, 2, "surfaud.dat" ) != 0;
			s.AudioSand = Int( f, 3, "surfaud.dat" ) != 0; s.AudioGravel = Int( f, 4, "surfaud.dat" ) != 0;
			s.AudioWood = Int( f, 5, "surfaud.dat" ) != 0; s.AudioWater = Int( f, 6, "surfaud.dat" ) != 0;
			s.AudioMetal = Int( f, 7, "surfaud.dat" ) != 0; s.AudioLongGrass = Int( f, 8, "surfaud.dat" ) != 0;
			s.AudioTile = Int( f, 9, "surfaud.dat" ) != 0;
		}
	}

	/// <summary>
	/// <c>surface.dat</c> (<c>LoadAdhesiveLimits</c>): triángulo inferior de una tabla 6×6; la fila n trae n + 1 valores y se
	/// refleja. Comentarios con <c>;</c>. Un valor que empieza con <c>-</c> cuenta 0, como en el juego.
	/// </summary>
	public void ReadAdhesion( byte[] data )
	{
		var row = 0;
		foreach ( var f in Rows( data, ';' ) )
		{
			if ( row >= 6 ) break;
			for ( var col = 0; col <= row; col++ )
			{
				var v = 0f;
				if ( col + 1 < f.Length && !f[col + 1].StartsWith( "-", StringComparison.Ordinal ) ) v = Flt( f, col + 1, "surface.dat" );
				AdhesiveLimits[row, col] = v;
				AdhesiveLimits[col, row] = v;
			}
			row++;
		}
	}
}
