using System;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Dff;

/// <summary>Triángulo de un rompible: tres índices de vértice y su material (<c>BreakInfoTriangle</c> + índice de material).</summary>
public readonly struct BreakableTriangle
{
	public readonly int V0, V1, V2, Material;
	public BreakableTriangle( int v0, int v1, int v2, int material ) { V0 = v0; V1 = v1; V2 = v2; Material = material; }
}

/// <summary>Material de un rompible: textura y máscara (nombres del TXD del modelo) y color (<c>BreakInfoColor</c>, 0–1).</summary>
public readonly struct BreakableMaterial
{
	public readonly string Texture, Mask;
	public readonly float R, G, B;
	public BreakableMaterial( string texture, string mask, float r, float g, float b ) { Texture = texture; Mask = mask; R = r; G = g; B = b; }
}

/// <summary>
/// Breakable PLG de una geometría (<c>rwID_BREAKABLEPLUGIN</c> 0x0253F2FD, <c>BreakableStreamRead</c> 0x59CEC0): la malla en
/// la que se parte el objeto. En el archivo: <c>u32</c> cabecera (0 = sin datos), el <c>BreakInfo_t</c> de 0x34 B de 32 bits
/// (regla de posición <c>u32</c>@0, vértices <c>u16</c>@4, triángulos <c>u16</c>@0x14, materiales <c>u16</c>@0x20; el resto son
/// punteros que se rehacen) y después, seguidos: posiciones (3 float), UV (2 float), colores (RGBA), triángulos (3 <c>u16</c>),
/// material por triángulo (<c>u16</c>), nombres de textura (32 B c/u), de máscara (32 B c/u) y color de material (3 float).
/// </summary>
public sealed class DffBreakable
{
	/// <summary>Tamaño de <c>BreakInfo_t</c> en el juego de 32 bits.</summary>
	public const int InfoSize = 0x34;

	/// <summary><c>eBreakablePluginPositionRule</c>: 0 = origen del objeto, 1 = centro de la caja del COL.</summary>
	public uint PositionRule;
	public RwV3[] Positions;
	public RwV2[] TexCoords;
	public RwRgba[] Colors;
	public BreakableTriangle[] Triangles;
	public BreakableMaterial[] Materials;

	/// <summary>Lee los bytes del chunk (<see cref="DffGeometry.BreakableData"/>). Null si la cabecera es 0.</summary>
	public static DffBreakable Parse( byte[] chunk )
	{
		if ( chunk == null ) throw new ArgumentNullException( nameof( chunk ) );
		var r = new RwReader( chunk, 0, chunk.Length );
		if ( r.U32() == 0 ) return null;

		var info = r.Pos;
		var b = new DffBreakable();
		b.PositionRule = r.U32();
		r.Pos = info + 4; int nv = r.U16();
		r.Pos = info + 0x14; int nt = r.U16();
		r.Pos = info + 0x20; int nm = r.U16();
		r.Pos = info + InfoSize;
		if ( b.PositionRule > 1 ) throw new InvalidDataException( $"Breakable: regla de posición {b.PositionRule} desconocida." );

		b.Positions = new RwV3[nv];
		for ( var i = 0; i < nv; i++ ) b.Positions[i] = r.V3();
		b.TexCoords = new RwV2[nv];
		for ( var i = 0; i < nv; i++ ) b.TexCoords[i] = r.V2();
		b.Colors = new RwRgba[nv];
		for ( var i = 0; i < nv; i++ ) b.Colors[i] = r.Rgba();
		var idx = new int[nt * 3];
		for ( var i = 0; i < idx.Length; i++ )
		{
			idx[i] = r.U16();
			if ( idx[i] >= nv ) throw new InvalidDataException( $"Breakable: triángulo {i / 3} con vértice {idx[i]} de {nv}." );
		}
		var mat = new int[nt];
		for ( var i = 0; i < nt; i++ )
		{
			mat[i] = r.U16();
			if ( mat[i] >= nm ) throw new InvalidDataException( $"Breakable: triángulo {i} con material {mat[i]} de {nm}." );
		}
		b.Triangles = new BreakableTriangle[nt];
		for ( var i = 0; i < nt; i++ ) b.Triangles[i] = new BreakableTriangle( idx[i * 3], idx[i * 3 + 1], idx[i * 3 + 2], mat[i] );
		var tex = new string[nm];
		for ( var i = 0; i < nm; i++ ) tex[i] = Name( r.Bytes( 32 ) );
		var mask = new string[nm];
		for ( var i = 0; i < nm; i++ ) mask[i] = Name( r.Bytes( 32 ) );
		b.Materials = new BreakableMaterial[nm];
		for ( var i = 0; i < nm; i++ ) b.Materials[i] = new BreakableMaterial( tex[i], mask[i], r.F32(), r.F32(), r.F32() );
		if ( r.Remaining != 0 ) throw new InvalidDataException( $"Breakable: sobran {r.Remaining} B." );
		return b;
	}

	static string Name( byte[] raw )
	{
		var n = Array.IndexOf( raw, (byte)0 );
		return Encoding.ASCII.GetString( raw, 0, n < 0 ? raw.Length : n );
	}
}
