using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Col;

/// <summary>Versión del formato de un modelo de colisión (cuarto carácter del fourcc: COLL, COL2, COL3, COL4).</summary>
public enum ColVersion { Coll = 1, Col2 = 2, Col3 = 3, Col4 = 4 }

/// <summary>
/// Superficie de una esfera o caja (<c>TSurface</c>, 4 B): material del juego (<c>eSurfaceType</c>, índice en
/// <c>surfinfo.dat</c>), pieza (<c>flag</c>: pieza de coche/ped), brillo y luz (<c>tColLighting</c>: nibble bajo día,
/// alto noche).
/// </summary>
public readonly struct ColSurface
{
	public readonly byte Material, Flag, Brightness, Light;
	public ColSurface( byte material, byte flag, byte brightness, byte light ) { Material = material; Flag = flag; Brightness = brightness; Light = light; }
}

public readonly struct ColSphere
{
	public readonly RwV3 Center;
	public readonly float Radius;
	public readonly ColSurface Surface;
	public ColSphere( RwV3 center, float radius, ColSurface surface ) { Center = center; Radius = radius; Surface = surface; }
}

public readonly struct ColBox
{
	public readonly RwV3 Min, Max;
	public readonly ColSurface Surface;
	public ColBox( RwV3 min, RwV3 max, ColSurface surface ) { Min = min; Max = max; Surface = surface; }
}

/// <summary>
/// Triángulo de la malla de colisión: tres índices de vértice, material del juego y luz (<c>CColTriangle</c>). Las caras
/// del juego van en sentido <b>horario</b> visto desde el lado de la normal (<c>CColTrianglePlane</c> usa
/// <c>(C − A) × (B − A)</c>), al revés que las de los DFF: ver <c>docs/formatos.md</c> → COL.
/// </summary>
public readonly struct ColTriangle
{
	public readonly int A, B, C;
	public readonly byte Material, Light;
	public ColTriangle( int a, int b, int c, byte material, byte light ) { A = a; B = b; C = c; Material = material; Light = light; }
}

/// <summary>Grupo de caras (<c>TFaceGroup</c>, solo COL2+ con el flag 8): caja y rango inclusivo de triángulos.</summary>
public readonly struct ColFaceGroup
{
	public readonly RwV3 Min, Max;
	public readonly int First, Last;
	public ColFaceGroup( RwV3 min, RwV3 max, int first, int last ) { Min = min; Max = max; First = first; Last = last; }
}

/// <summary>Un modelo de colisión de un archivo COL. Todo en el espacio del juego (metros).</summary>
/// <summary>Cajas envolventes de un modelo de colisión (<c>CBoundingBox</c> y <c>CSphere</c> de <c>CColModel</c>), en metros del juego.</summary>
public readonly struct ColBounds
{
	public readonly RwV3 Min, Max;
	public readonly RwSphere Sphere;
	public ColBounds( RwV3 min, RwV3 max, RwSphere sphere ) { Min = min; Max = max; Sphere = sphere; }
}

public sealed class ColModel
{
	public string Name;
	/// <summary>Id de modelo del encabezado (el juego lo usa de pista; manda el nombre).</summary>
	public int ModelId;
	public ColVersion Version;
	public RwV3 BoundsMin, BoundsMax;
	public RwSphere BoundsSphere;
	/// <summary>Flags del encabezado de COL2+ (1 conos, 2 no vacío, 8 grupos de caras, 16 sombra); 0 en COLL.</summary>
	public uint Flags;
	public ColSphere[] Spheres = Array.Empty<ColSphere>();
	public ColBox[] Boxes = Array.Empty<ColBox>();
	/// <summary>Líneas de suspensión (COL2+) o líneas heredadas (COLL): solo se cuentan, el juego del mapa no las usa.</summary>
	public int LineCount;
	public RwV3[] Vertices = Array.Empty<RwV3>();
	public ColTriangle[] Triangles = Array.Empty<ColTriangle>();
	public ColFaceGroup[] FaceGroups = Array.Empty<ColFaceGroup>();
	/// <summary>Malla de sombra (COL3+, flag 16): se lee y se guarda, no se usa para física.</summary>
	public RwV3[] ShadowVertices = Array.Empty<RwV3>();
	public ColTriangle[] ShadowTriangles = Array.Empty<ColTriangle>();

	public bool IsEmpty => Spheres.Length == 0 && Boxes.Length == 0 && Triangles.Length == 0;
}

/// <summary>Un modelo dentro de un archivo COL sin haberlo leído: nombre, versión y dónde está (para índices baratos).</summary>
public readonly struct ColHeader
{
	public readonly string Name;
	public readonly int ModelId;
	public readonly ColVersion Version;
	/// <summary>Posición del encabezado del modelo respecto al inicio de los datos pasados al lector.</summary>
	public readonly long Offset;
	/// <summary>Tamaño total (encabezado de 8 B + contenido).</summary>
	public readonly long Size;

	public ColHeader( string name, int modelId, ColVersion version, long offset, long size ) { Name = name; ModelId = modelId; Version = version; Offset = offset; Size = size; }
}

/// <summary>
/// Lector de archivos COL de GTA SA: uno o varios modelos seguidos. Cada uno empieza con el encabezado de 32 B
/// (<c>fourcc</c>, <c>u32 tamaño</c> sin contar los 8 primeros, <c>char[22] nombre</c>, <c>u16 id</c>), seguido de las
/// cajas envolventes y los volúmenes. Referencias: <c>CFileLoader::LoadCollisionModel/Ver2/Ver3/Ver4</c> de gta-reversed
/// y <c>ColHelpers.h</c>.
/// <list type="bullet">
/// <item><b>COLL</b>: cajas (radio, centro, min, max); luego tres bloques con contador u32: esferas (20 B), líneas
/// (24 B), cajas (28 B), vértices (3 floats), triángulos (u32 a, b, c + <c>TSurface</c>, 16 B).</item>
/// <item><b>COL2/3/4</b>: cajas (min, max, centro, radio); cabecera con contadores y offsets (relativos al byte siguiente
/// al fourcc): esferas (centro, radio, superficie; 20 B), cajas (28 B), vértices comprimidos (3 × i16 / 128), grupos de
/// caras (28 B, justo antes de los triángulos con su contador u32), triángulos (u16 a, b, c, u8 material, u8 luz; 8 B).
/// El número de vértices no se guarda: es el mayor índice + 1. COL3 añade la malla de sombra; COL4 un u32 más.</item>
/// </list>
/// Recibe <c>byte[]</c>; lanza <see cref="InvalidDataException"/> con datos malos.
/// </summary>
public static class ColFile
{
	const int HeaderSize = 32;

	/// <summary>Lee todos los modelos del archivo. El relleno de ceros al final del sector se ignora.</summary>
	public static List<ColModel> Parse( byte[] data )
	{
		var models = new List<ColModel>();
		foreach ( var h in ScanHeaders( data ) )
			models.Add( ParseModel( data, h ) );
		return models;
	}

	/// <summary>Lista los encabezados sin leer el contenido. Para antes del primer bloque que no empiece con COLx.</summary>
	public static List<ColHeader> ScanHeaders( byte[] data )
	{
		var list = new List<ColHeader>();
		long pos = 0;
		while ( pos + HeaderSize <= data.Length )
		{
			var h = ReadHeader( data, (int)pos );
			if ( h == null ) break; // relleno al final, como hace CFileLoader::LoadCollisionFile
			if ( pos + h.Value.Size > data.Length )
				throw new InvalidDataException( $"COL '{h.Value.Name}' ({h.Value.Size} B en {pos}) no cabe en {data.Length} B." );
			list.Add( h.Value );
			pos += h.Value.Size;
		}
		return list;
	}

	/// <summary>Interpreta un encabezado de 32 B en <paramref name="pos"/> de <paramref name="data"/>; null si no empieza con COLx.</summary>
	public static ColHeader? ReadHeader( byte[] data, int pos )
	{
		if ( pos < 0 || pos + HeaderSize > data.Length ) return null;
		if ( data[pos] != 'C' || data[pos + 1] != 'O' || data[pos + 2] != 'L' ) return null;
		ColVersion version;
		switch ( (char)data[pos + 3] )
		{
			case 'L': version = ColVersion.Coll; break;
			case '2': version = ColVersion.Col2; break;
			case '3': version = ColVersion.Col3; break;
			case '4': version = ColVersion.Col4; break;
			default: return null;
		}
		var size = (long)BitConverter.ToUInt32( data, pos + 4 ) + 8;
		var len = 0;
		while ( len < 22 && data[pos + 8 + len] != 0 ) len++;
		var name = Encoding.ASCII.GetString( data, pos + 8, len );
		return new ColHeader( name, BitConverter.ToUInt16( data, pos + 30 ), version, pos, size );
	}

	/// <summary>Bytes del encabezado más las cajas envolventes: lo que necesita <see cref="ReadBounds"/>.</summary>
	public const int HeaderAndBoundsSize = HeaderSize + 40;

	/// <summary>
	/// Solo las cajas envolventes (caja y esfera) del modelo cuyo encabezado empieza en <paramref name="pos"/>, sin leer los
	/// volúmenes: lo que el mundo necesita de cada modelo para los sectores (<c>CEntity::GetBoundRect</c>) y la distancia de
	/// dibujo (<c>GetBoundRadius</c>). Necesita <see cref="HeaderAndBoundsSize"/> bytes. Null si no empieza con COLx.
	/// </summary>
	public static ColBounds? ReadBounds( byte[] data, int pos )
	{
		var h = ReadHeader( data, pos );
		if ( h == null ) return null;
		if ( h.Value.Size < HeaderAndBoundsSize || pos + HeaderAndBoundsSize > data.Length )
			throw new InvalidDataException( $"COL '{h.Value.Name}': faltan las cajas envolventes." );
		var r = new RwReader( data, pos + HeaderSize, pos + HeaderAndBoundsSize );
		if ( h.Value.Version == ColVersion.Coll )
		{
			var radius = r.F32();
			var center = V3( r );
			return new ColBounds( V3( r ), V3( r ), new RwSphere( center, radius ) );
		}
		var min = V3( r );
		var max = V3( r );
		var c = V3( r );
		return new ColBounds( min, max, new RwSphere( c, r.F32() ) );
	}

	/// <summary>Lee el modelo cuyo encabezado se obtuvo con <see cref="ScanHeaders"/> o <see cref="ReadHeader"/>.</summary>
	public static ColModel ParseModel( byte[] data, ColHeader h )
	{
		if ( h.Size < HeaderSize || h.Offset + h.Size > data.Length )
			throw new InvalidDataException( $"COL '{h.Name}': tamaño {h.Size} fuera de los datos ({data.Length} B)." );
		var model = new ColModel { Name = h.Name, ModelId = h.ModelId, Version = h.Version };
		// El lector solo ve el modelo: [inicio, fin) = sus bytes. Los offsets de COL2+ cuentan desde el byte 4.
		var start = (int)h.Offset;
		var end = (int)(h.Offset + h.Size);
		var r = new RwReader( data, start + HeaderSize, end );
		if ( h.Version == ColVersion.Coll ) ReadLegacy( r, model );
		else ReadModern( data, start, end, r, model );
		return model;
	}

	// ------------------------------------------------------------------ COLL

	static void ReadLegacy( RwReader r, ColModel m )
	{
		var radius = r.F32();
		var center = V3( r );
		m.BoundsSphere = new RwSphere( center, radius );
		m.BoundsMin = V3( r );
		m.BoundsMax = V3( r );

		var n = Count( r, 20, "esferas" );
		m.Spheres = new ColSphere[n];
		for ( var i = 0; i < n; i++ )
		{
			var rad = r.F32();
			var c = V3( r );
			m.Spheres[i] = new ColSphere( c, rad, Surface( r ) );
		}

		m.LineCount = Count( r, 24, "líneas" );
		r.Skip( m.LineCount * 24 );

		n = Count( r, 28, "cajas" );
		m.Boxes = new ColBox[n];
		for ( var i = 0; i < n; i++ )
		{
			var min = V3( r );
			var max = V3( r );
			m.Boxes[i] = new ColBox( min, max, Surface( r ) );
		}

		n = Count( r, 12, "vértices" );
		m.Vertices = new RwV3[n];
		for ( var i = 0; i < n; i++ ) m.Vertices[i] = V3( r );

		n = Count( r, 16, "triángulos" );
		m.Triangles = new ColTriangle[n];
		for ( var i = 0; i < n; i++ )
		{
			int a = (int)r.U32(), b = (int)r.U32(), c = (int)r.U32();
			var s = Surface( r );
			// Como CFileLoader::LoadCollisionModel: el triángulo se queda con el material y la luz de la superficie.
			m.Triangles[i] = new ColTriangle( a, b, c, s.Material, s.Light );
		}
		CheckIndices( m.Triangles, m.Vertices.Length, m.Name );
		if ( n > 0 || m.Spheres.Length > 0 || m.Boxes.Length > 0 ) m.Flags = 2;
	}

	// ------------------------------------------------------------------ COL2 / COL3 / COL4

	static void ReadModern( byte[] data, int start, int end, RwReader r, ColModel m )
	{
		var min = V3( r );
		var max = V3( r );
		var center = V3( r );
		var radius = r.F32();
		m.BoundsMin = min; m.BoundsMax = max; m.BoundsSphere = new RwSphere( center, radius );

		int nSpheres = r.U16(), nBoxes = r.U16(), nFaces = r.U16(), nLines = r.U8();
		r.U8();
		m.Flags = r.U32();
		m.LineCount = nLines;
		long offSpheres = r.U32(), offBoxes = r.U32(), offLines = r.U32(), offVerts = r.U32(), offFaces = r.U32();
		r.U32(); // offPlanes (triángulos con plano precalculado; siempre 0 en archivos)
		long offShdwVerts = 0, offShdwFaces = 0;
		var nShdwFaces = 0;
		if ( m.Version >= ColVersion.Col3 )
		{
			nShdwFaces = (int)r.U32();
			offShdwVerts = r.U32();
			offShdwFaces = r.U32();
		}
		if ( m.Version == ColVersion.Col4 ) r.U32();

		// Posiciones absolutas: los offsets cuentan desde el byte siguiente al fourcc.
		int Abs( long off, string what )
		{
			var p = start + 4 + off;
			if ( off < HeaderSize - 4 || p > end ) throw new InvalidDataException( $"COL '{m.Name}': offset de {what} ({off}) fuera del modelo." );
			return (int)p;
		}

		if ( nSpheres > 0 )
		{
			var s = Sub( data, Abs( offSpheres, "esferas" ), nSpheres * 20L, end, m.Name, "esferas" );
			m.Spheres = new ColSphere[nSpheres];
			for ( var i = 0; i < nSpheres; i++ )
			{
				var c = V3( s );
				var rad = s.F32();
				m.Spheres[i] = new ColSphere( c, rad, Surface( s ) );
			}
		}

		if ( nBoxes > 0 )
		{
			var s = Sub( data, Abs( offBoxes, "cajas" ), nBoxes * 28L, end, m.Name, "cajas" );
			m.Boxes = new ColBox[nBoxes];
			for ( var i = 0; i < nBoxes; i++ )
			{
				var bmin = V3( s );
				var bmax = V3( s );
				m.Boxes[i] = new ColBox( bmin, bmax, Surface( s ) );
			}
		}

		if ( nFaces > 0 )
		{
			var facesAt = Abs( offFaces, "triángulos" );
			var s = Sub( data, facesAt, nFaces * 8L, end, m.Name, "triángulos" );
			m.Triangles = new ColTriangle[nFaces];
			var maxIndex = -1;
			for ( var i = 0; i < nFaces; i++ )
			{
				int a = s.U16(), b = s.U16(), c = s.U16();
				var mat = s.U8();
				var light = s.U8();
				m.Triangles[i] = new ColTriangle( a, b, c, mat, light );
				maxIndex = Math.Max( maxIndex, Math.Max( a, Math.Max( b, c ) ) );
			}

			if ( (m.Flags & 8) != 0 )
			{
				// Los grupos van justo antes de los triángulos: [grupos][u32 contador][triángulos].
				var countAt = facesAt - 4;
				if ( countAt < start + HeaderSize ) throw new InvalidDataException( $"COL '{m.Name}': grupos de caras fuera del modelo." );
				var count = (int)BitConverter.ToUInt32( data, countAt );
				var groupsAt = countAt - count * 28L;
				if ( count < 0 || groupsAt < start + HeaderSize ) throw new InvalidDataException( $"COL '{m.Name}': {count} grupos de caras no caben." );
				var g = Sub( data, (int)groupsAt, count * 28L, end, m.Name, "grupos de caras" );
				m.FaceGroups = new ColFaceGroup[count];
				for ( var i = 0; i < count; i++ )
				{
					var gmin = V3( g );
					var gmax = V3( g );
					int first = g.U16(), last = g.U16();
					m.FaceGroups[i] = new ColFaceGroup( gmin, gmax, first, last );
				}
			}

			if ( maxIndex >= 0 )
			{
				var nVerts = maxIndex + 1;
				m.Vertices = ReadCompressed( data, Abs( offVerts, "vértices" ), nVerts, end, m.Name, "vértices" );
			}
		}

		if ( m.Version >= ColVersion.Col3 && (m.Flags & 16) != 0 && nShdwFaces > 0 )
		{
			var facesAt = Abs( offShdwFaces, "triángulos de sombra" );
			var s = Sub( data, facesAt, nShdwFaces * 8L, end, m.Name, "triángulos de sombra" );
			m.ShadowTriangles = new ColTriangle[nShdwFaces];
			var maxIndex = -1;
			for ( var i = 0; i < nShdwFaces; i++ )
			{
				int a = s.U16(), b = s.U16(), c = s.U16();
				var mat = s.U8();
				var light = s.U8();
				m.ShadowTriangles[i] = new ColTriangle( a, b, c, mat, light );
				maxIndex = Math.Max( maxIndex, Math.Max( a, Math.Max( b, c ) ) );
			}
			if ( maxIndex >= 0 )
				m.ShadowVertices = ReadCompressed( data, Abs( offShdwVerts, "vértices de sombra" ), maxIndex + 1, end, m.Name, "vértices de sombra" );
			CheckIndices( m.ShadowTriangles, m.ShadowVertices.Length, m.Name );
		}

		CheckIndices( m.Triangles, m.Vertices.Length, m.Name );
		_ = offLines; // las líneas de suspensión no se leen (ver ColModel.LineCount)
	}

	static RwV3[] ReadCompressed( byte[] data, int at, int count, int end, string name, string what )
	{
		var s = Sub( data, at, count * 6L, end, name, what );
		var v = new RwV3[count];
		for ( var i = 0; i < count; i++ )
			v[i] = new RwV3( s.I16() / 128f, s.I16() / 128f, s.I16() / 128f );
		return v;
	}

	// ------------------------------------------------------------------ auxiliares

	static RwReader Sub( byte[] data, int at, long bytes, int end, string name, string what )
	{
		if ( at < 0 || bytes < 0 || at + bytes > end )
			throw new InvalidDataException( $"COL '{name}': {what} ({bytes} B en {at}) se salen del modelo (termina en {end})." );
		return new RwReader( data, at, (int)(at + bytes) );
	}

	static int Count( RwReader r, int itemSize, string what )
	{
		var n = r.U32();
		if ( n * (long)itemSize > r.Remaining )
			throw new InvalidDataException( $"COL: {n} {what} no caben en los {r.Remaining} B que quedan." );
		return (int)n;
	}

	static RwV3 V3( RwReader r ) => new RwV3( r.F32(), r.F32(), r.F32() );

	static ColSurface Surface( RwReader r ) => new ColSurface( r.U8(), r.U8(), r.U8(), r.U8() );

	static void CheckIndices( ColTriangle[] tris, int vertexCount, string name )
	{
		foreach ( var t in tris )
			if ( t.A >= vertexCount || t.B >= vertexCount || t.C >= vertexCount )
				throw new InvalidDataException( $"COL '{name}': triángulo con índice fuera de los {vertexCount} vértices." );
	}
}
