using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GtaSa.Formats.Data;

namespace GtaSa.Formats.Plants;

/// <summary>Una definición de planta de <c>plants.dat</c> (<c>CPlantSurfPropPlantData</c>): lo que crece en una superficie.</summary>
public sealed class PlantData
{
	/// <summary>Modelo del juego de hierba (0..3) dentro de su juego, o <see cref="NoModel"/> si la fila no existe.</summary>
	public int ModelId = NoModel;
	public const int NoModel = 0xFFFF;
	/// <summary>Textura <c>txgrass{slot}_{UvOffset}</c> de <c>plant1.txd</c> (0..3).</summary>
	public int UvOffset;
	public byte R = 255, G = 255, B = 255, A = 255;
	public byte Intensity = 255, IntensityVariation;
	public float ScaleXY = 1f, ScaleZ = 1f, ScaleVarXY, ScaleVarZ;
	public float WindScale, WindVariation;
	/// <summary>Plantas por m² de superficie.</summary>
	public float Density;
}

/// <summary>Propiedades de plantas de una superficie (<c>CPlantSurfProp</c>): hasta 3 definiciones y la ranura de modelos/textura.</summary>
public sealed class PlantSurfProp
{
	public int SurfaceId;
	/// <summary>0..3: juego de modelos y de texturas (<c>m_SlotId</c>). La ranura 0 usa <c>grass0_*</c> / <c>txgrass0_*</c>; las demás, <c>grass{0,1}_1</c> / <c>txgrass{slot &amp; 1}_*</c> (ver docs/vegetacion.md).</summary>
	public int SlotId;
	public readonly PlantData[] Plants = { new PlantData(), new PlantData(), new PlantData() };
}

/// <summary>
/// <c>data/plants.dat</c> (<c>CPlantSurfPropMgr::LoadPlantsDat</c>, gta-reversed <c>PlantSurfPropMgr.cpp</c>): por superficie del juego, hasta
/// tres definiciones de planta (PCDid 0..2). Cada fila trae 18 campos separados por espacios o tabuladores:
/// nombre, PCDid, SlotID, ModelID, UVoff, R, G, B, I, VarI, A, SclXY, SclZ, SclVarXY, SclVarZ, WBendScl, WBendVar, Density.
/// Los comentarios empiezan con <c>;</c> y <c>;the end</c> termina el archivo. Igual que el juego, un nombre desconocido o una fila corta
/// aborta la lectura (aquí, con <see cref="InvalidDataException"/>) y se pueden usar como mucho 57 superficies.
/// </summary>
public sealed class PlantsFile
{
	/// <summary><c>MAX_SURFACE_PTR_PROPERTIES</c>: <c>GetSurfProperties</c> devuelve null para ids de 178 en adelante.</summary>
	public const int MaxSurfaceId = 178;
	/// <summary><c>MAX_SURFACE_PROPERTIES</c>.</summary>
	public const int MaxSurfaces = 57;

	readonly PlantSurfProp[] _bySurface = new PlantSurfProp[MaxSurfaceId];
	public readonly List<PlantSurfProp> Surfaces = new List<PlantSurfProp>();
	public int Rows { get; private set; }

	/// <summary><c>CPlantSurfPropMgr::GetSurfProperties</c>: null si la superficie no crece nada.</summary>
	public PlantSurfProp Get( int surfaceId ) => surfaceId >= 0 && surfaceId < MaxSurfaceId ? _bySurface[surfaceId] : null;

	public static PlantsFile Parse( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var f = new PlantsFile();
		var lineNo = 0;
		foreach ( var raw in Encoding.Latin1.GetString( data ).Split( '\n' ) )
		{
			lineNo++;
			var line = raw.Trim( '\r', ' ', '\t', '\0', '\u001a' );
			if ( line.Length == 0 ) continue;
			if ( line == ";the end" ) break;
			if ( line[0] == ';' ) continue;
			var t = line.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries );

			var id = SurfaceTable.IdFromName( t[0] );
			if ( id == 0 ) throw new InvalidDataException( $"plants.dat línea {lineNo}: superficie desconocida '{t[0]}'." );
			if ( t.Length < 18 ) throw new InvalidDataException( $"plants.dat línea {lineNo}: {t.Length} campos, se esperan 18." );
			var prop = f.Get( id );
			if ( prop == null )
			{
				if ( f.Surfaces.Count >= MaxSurfaces ) throw new InvalidDataException( $"plants.dat línea {lineNo}: más de {MaxSurfaces} superficies." );
				if ( id >= MaxSurfaceId ) throw new InvalidDataException( $"plants.dat línea {lineNo}: la superficie '{t[0]}' no admite plantas." );
				prop = new PlantSurfProp { SurfaceId = id };
				f._bySurface[id] = prop;
				f.Surfaces.Add( prop );
			}

			var pcd = Int( t[1] );
			if ( pcd < 0 || pcd > 2 ) pcd = 0;
			prop.SlotId = Int( t[2] );
			var p = prop.Plants[pcd];
			p.ModelId = Int( t[3] ) & 0xFFFF;
			p.UvOffset = Int( t[4] ) & 0xFFFF;
			p.R = (byte)Int( t[5] ); p.G = (byte)Int( t[6] ); p.B = (byte)Int( t[7] );
			p.Intensity = (byte)Int( t[8] ); p.IntensityVariation = (byte)Int( t[9] );
			p.A = (byte)Int( t[10] );
			p.ScaleXY = Flt( t[11] ); p.ScaleZ = Flt( t[12] ); p.ScaleVarXY = Flt( t[13] ); p.ScaleVarZ = Flt( t[14] );
			p.WindScale = Flt( t[15] ); p.WindVariation = Flt( t[16] );
			p.Density = Flt( t[17] );
			f.Rows++;
		}
		return f;
	}

	// atoi / atof: lo que no es número cuenta 0 (como la CRT).
	static int Int( string s ) => int.TryParse( s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v ) ? v : 0;
	static float Flt( string s ) => float.TryParse( s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v ) ? v : 0f;
}
