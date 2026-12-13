using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GtaSa.Formats.Data;

namespace GtaSa.Formats.Plants;

/// <summary>Una fila de <c>procobj.dat</c> (<c>ProcSurfaceInfo_c</c>): un objeto que se genera sobre una superficie.</summary>
public sealed class ProcObjDef
{
	public int SurfaceId;
	public string SurfaceName, Model;
	/// <summary>Un objeto cada <c>Spacing</c>² m² de media.</summary>
	public float Spacing;
	/// <summary>Distancia mínima a la cámara (m). El juego la sube a 80 como mínimo (<c>Init</c>).</summary>
	public float MinDist;
	public float MinRotRad, MaxRotRad;
	public float MinScale, MaxScale, MinScaleZ, MaxScaleZ;
	public float OffsetMinZ, OffsetMaxZ;
	public bool Align;
	/// <summary>Colocar en una rejilla rígida en vez de al azar.</summary>
	public bool UseGrid;
	public int Line;

	/// <summary><c>m_fSquaredSpacingRadius</c> = 1 / spacing².</summary>
	public float InvSpacingSquared => 1f / (Spacing * Spacing);
	/// <summary><c>m_fSquaredMinDistance</c>.</summary>
	public float MinDistSquared => MinDist * MinDist;
}

/// <summary>
/// <c>data/procobj.dat</c> (<c>ProcObjectMan_c::LoadDataFile</c>): 14 campos por fila (<c>sscanf "%s %s %f %f %d %d %f %f %f %f %f %f %d %d"</c>),
/// comentarios con <c>#</c>. Los nombres de superficie que no existen caen en DEFAULT, como <c>GetSurfaceIdFromName</c>.
/// </summary>
public sealed class ProcObjFile
{
	public const float MinimumMinDist = 80f;
	public readonly List<ProcObjDef> Defs = new List<ProcObjDef>();

	public static ProcObjFile Parse( byte[] data )
	{
		var f = new ProcObjFile();
		foreach ( var l in TextLines.Read( data ) )
		{
			if ( l.Count < 14 ) throw new InvalidDataException( $"procobj.dat línea {l.Number}: {l.Count} campos, se esperan 14: {l.Raw}" );
			f.Defs.Add( new ProcObjDef
			{
				SurfaceName = l[0],
				SurfaceId = SurfaceTable.IdFromName( l[0] ),
				Model = l[1],
				Spacing = l.Float( 2 ),
				MinDist = MathF.Max( l.Float( 3 ), MinimumMinDist ),
				MinRotRad = l.Int( 4 ) * (MathF.PI / 180f),
				MaxRotRad = l.Int( 5 ) * (MathF.PI / 180f),
				MinScale = l.Float( 6 ), MaxScale = l.Float( 7 ), MinScaleZ = l.Float( 8 ), MaxScaleZ = l.Float( 9 ),
				OffsetMinZ = l.Float( 10 ), OffsetMaxZ = l.Float( 11 ),
				Align = l.Int( 12 ) != 0,
				UseGrid = l.Int( 13 ) != 0,
				Line = l.Number,
			} );
		}
		return f;
	}
}
