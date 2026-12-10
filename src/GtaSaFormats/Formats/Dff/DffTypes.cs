using System;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Dff;

/// <summary>Vector de 3 floats en el espacio del juego (metros, Z arriba; ver <see cref="GtaSpace"/>).</summary>
public readonly struct RwV3
{
	public readonly float X, Y, Z;
	public RwV3( float x, float y, float z ) { X = x; Y = y; Z = z; }

	public static RwV3 operator +( RwV3 a, RwV3 b ) => new RwV3( a.X + b.X, a.Y + b.Y, a.Z + b.Z );
	public static RwV3 operator -( RwV3 a, RwV3 b ) => new RwV3( a.X - b.X, a.Y - b.Y, a.Z - b.Z );
	public static RwV3 operator *( RwV3 a, float s ) => new RwV3( a.X * s, a.Y * s, a.Z * s );
	public static float Dot( RwV3 a, RwV3 b ) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
	public static RwV3 Cross( RwV3 a, RwV3 b ) => new RwV3( a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X );
	public float Length => MathF.Sqrt( X * X + Y * Y + Z * Z );
	public override string ToString() => $"({X:0.####}, {Y:0.####}, {Z:0.####})";
}

/// <summary>Coordenada de textura (U, V). V crece hacia abajo, como en D3D.</summary>
public readonly struct RwV2
{
	public readonly float U, V;
	public RwV2( float u, float v ) { U = u; V = v; }
}

/// <summary>Color RwRGBA: 4 bytes en orden R, G, B, A.</summary>
public readonly struct RwRgba
{
	public readonly byte R, G, B, A;
	public RwRgba( byte r, byte g, byte b, byte a ) { R = r; G = g; B = b; A = a; }
	public override string ToString() => $"{R},{G},{B},{A}";
}

/// <summary>Esfera envolvente de un morph target (centro y radio, en metros).</summary>
public readonly struct RwSphere
{
	public readonly RwV3 Center;
	public readonly float Radius;
	public RwSphere( RwV3 center, float radius ) { Center = center; Radius = radius; }
}

/// <summary>
/// Triángulo de una geometría: tres índices de vértice y el índice de material (en la lista de materiales de la
/// geometría). En el archivo se guarda como <c>u16 v1, u16 v0, u16 matId, u16 v2</c> (librw <c>Geometry::streamRead</c>).
/// </summary>
public readonly struct DffTriangle
{
	public readonly int V0, V1, V2, Material;
	public DffTriangle( int v0, int v1, int v2, int material ) { V0 = v0; V1 = v1; V2 = v2; Material = material; }
	public bool IsDegenerate => V0 == V1 || V1 == V2 || V0 == V2;
}

/// <summary>Lector de bytes con límites: cualquier lectura fuera de [inicio, fin) lanza <see cref="InvalidDataException"/>.</summary>
internal sealed class RwReader
{
	readonly byte[] _data;
	public int Pos;
	public readonly int End;

	public RwReader( byte[] data, int start, int end )
	{
		if ( start < 0 || end > data.Length || start > end )
			throw new InvalidDataException( $"Rango fuera de los datos ({start}..{end} de {data.Length})." );
		_data = data; Pos = start; End = end;
	}

	public int Remaining => End - Pos;

	void Need( int n )
	{
		if ( n < 0 || Pos + n > End ) throw new InvalidDataException( $"Datos truncados: se piden {n} B en {Pos}, el bloque termina en {End}." );
	}

	public byte U8() { Need( 1 ); return _data[Pos++]; }
	public ushort U16() { Need( 2 ); var v = BitConverter.ToUInt16( _data, Pos ); Pos += 2; return v; }
	public short I16() { Need( 2 ); var v = BitConverter.ToInt16( _data, Pos ); Pos += 2; return v; }
	public uint U32() { Need( 4 ); var v = BitConverter.ToUInt32( _data, Pos ); Pos += 4; return v; }
	public int I32() { Need( 4 ); var v = BitConverter.ToInt32( _data, Pos ); Pos += 4; return v; }
	public float F32() { Need( 4 ); var v = BitConverter.ToSingle( _data, Pos ); Pos += 4; return v; }
	public RwV2 V2() => new RwV2( F32(), F32() );
	public RwV3 V3() => new RwV3( F32(), F32(), F32() );
	public RwRgba Rgba() { Need( 4 ); var c = new RwRgba( _data[Pos], _data[Pos + 1], _data[Pos + 2], _data[Pos + 3] ); Pos += 4; return c; }
	public void Skip( int n ) { Need( n ); Pos += n; }

	public byte[] Bytes( int n )
	{
		Need( n );
		var b = new byte[n];
		Array.Copy( _data, Pos, b, 0, n );
		Pos += n;
		return b;
	}

	/// <summary>Cadena de longitud fija terminada en NUL (lo que sigue al NUL se ignora). ASCII.</summary>
	public string FixedString( int n )
	{
		Need( n );
		var len = 0;
		while ( len < n && _data[Pos + len] != 0 ) len++;
		var s = Encoding.ASCII.GetString( _data, Pos, len );
		Pos += n;
		return s;
	}

	/// <summary>Verifica que el lector consumió exactamente el bloque (para structs de tamaño conocido).</summary>
	public void ExpectEnd( string what )
	{
		if ( Pos != End ) throw new InvalidDataException( $"{what}: sobran {End - Pos} B." );
	}
}
