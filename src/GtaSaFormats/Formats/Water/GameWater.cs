using System;
using System.Collections.Generic;
using GtaSa.Formats.Data;

namespace GtaSa.Formats.Water;

/// <summary>Un vértice de la tabla de agua (<c>CWaterVertex</c>, 20 B): <c>x</c>, <c>y</c> en <c>int16</c> y los parámetros (<c>CRenPar</c>).</summary>
public struct WaterVertex
{
	public short X, Y;
	public float Z, BigWaves, SmallWaves;
	/// <summary><c>int8( flujo · 64 )</c>.</summary>
	public sbyte FlowX, FlowY;
}

/// <summary>
/// Un cuadrilátero o triángulo de agua (<c>CWaterQuad</c>/<c>CWaterTriangle</c>). Los vértices van ordenados como los deja
/// <c>AddWaterLevelQuad</c> (por <c>y</c> y luego <c>x</c>): v0 = (xMín, yMín), v1 = (xMáx, yMín), v2 = (xMín, yMáx), v3 = (xMáx,
/// yMáx). Un triángulo siempre tiene dos vértices con la misma <c>y</c> (v0 y v1, por <c>x</c> creciente) y el tercero (v2) con
/// la <c>x</c> de uno de ellos (esquina recta a la izquierda o a la derecha).
/// </summary>
public sealed class WaterPolygon
{
	public int[] V;
	/// <summary>Flag de <c>water.dat</c> sin el bit 0: no se dibuja (pero sí da nivel de agua).</summary>
	public bool Invisible;
	/// <summary>Solo es agua desde 6 m bajo su nivel hacia arriba (lagos sobre el suelo, <c>(Flags &amp; 2)</c>).</summary>
	public bool LimitedDepth;
	/// <summary>Línea de <c>water.dat</c>.</summary>
	public int Line;
	public bool IsQuad => V.Length == 4;
}

/// <summary>
/// Datos y consultas de agua de GTA SA: port de <c>CWaterLevel</c> (gta-reversed <c>WaterLevel.cpp</c> + Ghidra sobre
/// <c>gta_sa.exe</c> 1.0 US para lo que gta-reversed no tiene: <c>GetWaterLevelNoWaves</c> 0x6E8580, las pruebas de
/// cuadrilátero 0x6E5BB0 y triángulo 0x6E5E90, <c>AddWaveToResult</c> 0x6E81E0, <c>CalculateWavesOnlyForCoordinate2</c>
/// 0x6E7210, <c>FillQuadsAndTrianglesList</c> 0x6E7B30).
/// <list type="bullet">
/// <item>Carga: <c>AddWaterLevelVertex</c> (vértices únicos por x, y, z; fuera del mundo se recortan al borde y pierden sus
/// parámetros), <c>AddWaterLevelQuad</c>/<c>Triangle</c> (descartan los degenerados y ordenan los vértices) y
/// <c>FillQuadsAndTrianglesList</c> (lista de polígonos por bloque de 500 m: el mundo ±3000 m son 12 × 12 bloques).</item>
/// <item><see cref="GetWaterLevelNoWaves"/>: altura y amplitud de las olas en un punto (interpolada en el triángulo que lo
/// contiene), con la prueba de profundidad del juego (hasta 20 m sobre el agua; con profundidad limitada, desde 6 m bajo ella).
/// Fuera del mundo: nivel 0 y olas grandes 1,0.</item>
/// <item><see cref="GetWaterLevel"/>: nivel con olas (<c>AddWaveToResult</c>: la ola se muestrea en una malla de 2 m con
/// interpolación por triángulo), y opcionalmente la normal.</item>
/// <item><see cref="CalculateWavesOnlyForCoordinate"/>: las tres olas de la malla que se dibuja cerca de la cámara (altura,
/// normal, multiplicador de color y brillo).</item>
/// </list>
/// Sin portar: <c>GetWaterDepth</c>/<c>GetGroundLevel</c> (necesitan colisión), <c>TestLineAgainstWater</c>,
/// <c>FindNearestWaterAndItsFlow</c> (en <c>water.dat</c> de Steam todos los flujos son 0), niebla de agua, estelas de barcos.
/// </summary>
public sealed class GameWater
{
	public const int BlockSize = 500;
	public const int BlocksPerSide = 12;
	public const float WorldHalf = 3000f;
	/// <summary><c>WaterLevel::DETAILEDWATERDIST</c> (0x8D37D0): radio de la malla con olas.</summary>
	public const int DetailedWaterDist = 48;
	/// <summary>Capacidades de los arreglos del juego (<c>m_aVertices</c>, <c>WaterQuads</c>, <c>WaterTriangles</c>).</summary>
	public const int MaxVertices = 1021, MaxQuads = 301, MaxTriangles = 6;

	public List<WaterVertex> Vertices { get; } = new();
	public List<WaterPolygon> Quads { get; } = new();
	public List<WaterPolygon> Triangles { get; } = new();
	public List<string> Warnings { get; } = new();

	// Por bloque [x * 12 + y]: polígonos que lo tocan, primero los cuadriláteros y luego los triángulos (orden de FillQuadsAndTrianglesList).
	readonly List<WaterPolygon>[] _blocks = new List<WaterPolygon>[BlocksPerSide * BlocksPerSide];

	// ---- Carga ----

	public static GameWater Create( WaterDatFile dat )
	{
		var w = new GameWater();
		foreach ( var p in dat.Polygons )
		{
			var v = p.Vertices;
			if ( v.Length == 4 ) w.AddQuad( v, p.Flags, p.Line );
			else w.AddTriangle( v, p.Flags, p.Line );
		}
		w.FillBlocks();
		if ( w.Vertices.Count > MaxVertices || w.Quads.Count > MaxQuads || w.Triangles.Count > MaxTriangles )
			w.Warnings.Add( $"más datos de los que caben en los arreglos del juego ({w.Vertices.Count}/{MaxVertices} vértices, {w.Quads.Count}/{MaxQuads} cuadriláteros, {w.Triangles.Count}/{MaxTriangles} triángulos)" );
		return w;
	}

	/// <summary><c>AddWaterLevelVertex</c> 0x6E5A40.</summary>
	int AddVertex( WaterDatVertex d )
	{
		var x = (int)d.X;
		var y = (int)d.Y;
		var z = d.Z;
		var big = d.BigWaves;
		var small = d.SmallWaves;
		var fx = (sbyte)(int)(d.FlowX * 64f);
		var fy = (sbyte)(int)(d.FlowY * 64f);
		// WORLD_BOUNDS.DoConstrainPoint: fuera del mundo, al borde y sin parámetros (CRenPar{}).
		var cx = Math.Clamp( x, -3000, 3000 );
		var cy = Math.Clamp( y, -3000, 3000 );
		if ( cx != x || cy != y )
		{
			x = cx; y = cy; z = 0; big = 0; small = 0; fx = 0; fy = 0;
		}
		for ( var i = 0; i < Vertices.Count; i++ )
		{
			var v = Vertices[i];
			if ( v.X == x && v.Y == y && v.Z == z ) return i;
		}
		Vertices.Add( new WaterVertex { X = (short)x, Y = (short)y, Z = z, BigWaves = big, SmallWaves = small, FlowX = fx, FlowY = fy } );
		return Vertices.Count - 1;
	}

	/// <summary><c>AddWaterLevelQuad</c> 0x6E7EF0: solo rectángulos alineados con los ejes; vértices ordenados por y y luego x.</summary>
	void AddQuad( WaterDatVertex[] d, uint flags, int line )
	{
		if ( (int)d[0].X == (int)d[1].X && (int)d[0].X == (int)d[2].X && (int)d[0].X == (int)d[3].X ) return;
		if ( (int)d[0].Y == (int)d[1].Y && (int)d[0].Y == (int)d[2].Y && (int)d[0].Y == (int)d[3].Y ) return;
		var idx = new[] { AddVertex( d[0] ), AddVertex( d[1] ), AddVertex( d[2] ), AddVertex( d[3] ) };
		Array.Sort( idx, ( a, b ) =>
		{
			var va = Vertices[a];
			var vb = Vertices[b];
			return va.Y != vb.Y ? va.Y.CompareTo( vb.Y ) : va.X.CompareTo( vb.X );
		} );
		Quads.Add( new WaterPolygon { V = idx, Invisible = (flags & 1) == 0, LimitedDepth = (flags & 2) != 0, Line = line } );
	}

	/// <summary><c>AddWaterLevelTriangle</c> 0x6E7D40: dos vértices con la misma y (por x creciente) y el tercero.</summary>
	void AddTriangle( WaterDatVertex[] d, uint flags, int line )
	{
		if ( (int)d[0].X == (int)d[1].X && (int)d[0].X == (int)d[2].X ) return;
		if ( (int)d[0].Y == (int)d[1].Y && (int)d[0].Y == (int)d[2].Y ) return;
		var a = AddVertex( d[0] );
		var b = AddVertex( d[1] );
		var c = AddVertex( d[2] );
		int i0, i1, i2;
		var va = Vertices[a];
		var vb = Vertices[b];
		var vc = Vertices[c];
		if ( va.Y == vb.Y )
		{
			if ( va.X < vb.X ) { i0 = a; i1 = b; } else { i0 = b; i1 = a; }
			i2 = c;
		}
		else if ( va.Y == vc.Y )
		{
			if ( va.X >= vc.X ) { i0 = c; i1 = a; } else { i0 = a; i1 = c; }
			i2 = b;
		}
		else
		{
			if ( vb.X >= vc.X ) { i0 = c; i1 = b; } else { i0 = b; i1 = c; }
			i2 = a;
		}
		Triangles.Add( new WaterPolygon { V = new[] { i0, i1, i2 }, Invisible = (flags & 1) == 0, LimitedDepth = (flags & 2) != 0, Line = line } );
	}

	/// <summary><c>FillQuadsAndTrianglesList</c> 0x6E7B30: solapamiento estricto de la caja del polígono con el bloque.</summary>
	void FillBlocks()
	{
		for ( var bx = 0; bx < BlocksPerSide; bx++ )
			for ( var by = 0; by < BlocksPerSide; by++ )
			{
				var list = new List<WaterPolygon>();
				float minX = bx * BlockSize - WorldHalf, maxX = minX + BlockSize;
				float minY = by * BlockSize - WorldHalf, maxY = minY + BlockSize;
				foreach ( var q in Quads )
				{
					var v0 = Vertices[q.V[0]];
					var v1 = Vertices[q.V[1]];
					var v2 = Vertices[q.V[2]];
					if ( minX < v1.X && v0.X < maxX && minY < v2.Y && v0.Y < maxY ) list.Add( q );
				}
				foreach ( var t in Triangles )
				{
					var v0 = Vertices[t.V[0]];
					var v1 = Vertices[t.V[1]];
					var v2 = Vertices[t.V[2]];
					var yMin = Math.Min( v0.Y, v2.Y );
					var yMax = Math.Max( v0.Y, v2.Y );
					if ( minX < v1.X && v0.X < maxX && minY < yMax && yMin < maxY ) list.Add( t );
				}
				_blocks[bx * BlocksPerSide + by] = list;
			}
	}

	// ---- Consultas ----

	/// <summary>Bloque (bx, by) de un punto, o false si está fuera del mundo (<c>floor(x · 0,002 + 6)</c>).</summary>
	static bool BlockOf( float x, float y, out int bx, out int by )
	{
		bx = (int)MathF.Floor( x * 0.002f + 6f );
		by = (int)MathF.Floor( y * 0.002f + 6f );
		return bx >= 0 && bx < BlocksPerSide && by >= 0 && by < BlocksPerSide;
	}

	/// <summary>
	/// <c>GetWaterLevelNoWaves</c> 0x6E8580: nivel de agua y amplitud de las olas (grandes, pequeñas) en (x, y) para un cuerpo a
	/// altura z. false si no hay agua ahí (o está a más de 20 m bajo z, o 6 m sobre z con profundidad limitada).
	/// </summary>
	public bool GetWaterLevelNoWaves( float x, float y, float z, out float level, out float bigWaves, out float smallWaves )
	{
		if ( !BlockOf( x, y, out var bx, out var by ) )
		{
			level = 0f; bigWaves = 1f; smallWaves = 0f;
			return true;
		}
		foreach ( var p in _blocks[bx * BlocksPerSide + by] )
			if ( TestPolygon( p, x, y, out level, out bigWaves, out smallWaves ) && DepthOk( p, level, z ) ) return true;
		level = 0f; bigWaves = 0f; smallWaves = 0f;
		return false;
	}

	/// <summary>
	/// Igual que <see cref="GetWaterLevelNoWaves"/> sin la prueba de profundidad y devolviendo el polígono (null fuera del mundo:
	/// océano). Para dibujar: qué polígono cubre un punto del mapa. <paramref name="strict"/>: el punto debe estar dentro, no en el
	/// borde. <paramref name="visibleOnly"/>: salta los polígonos invisibles.
	/// </summary>
	public bool FindPolygon( float x, float y, out WaterPolygon poly, out float level, out float bigWaves, out float smallWaves,
		bool strict = false, bool visibleOnly = false )
	{
		poly = null;
		if ( !BlockOf( x, y, out var bx, out var by ) )
		{
			level = 0f; bigWaves = 1f; smallWaves = 0f;
			return true;
		}
		foreach ( var p in _blocks[bx * BlocksPerSide + by] )
		{
			if ( visibleOnly && p.Invisible ) continue;
			if ( !Contains( p, x, y, strict ) ) continue;
			Evaluate( p, x, y, out level, out bigWaves, out smallWaves );
			poly = p;
			return true;
		}
		level = 0f; bigWaves = 0f; smallWaves = 0f;
		return false;
	}

	static bool DepthOk( WaterPolygon p, float level, float z )
	{
		if ( level - 6f > z && p.LimitedDepth ) return false;
		return level + 20f >= z;
	}

	/// <summary>Pruebas 0x6E5BB0 (cuadrilátero) y 0x6E5E90 (triángulo): ¿(x, y) dentro?, e interpolación de z y olas.</summary>
	bool TestPolygon( WaterPolygon p, float x, float y, out float level, out float big, out float small )
	{
		if ( !Contains( p, x, y, false ) ) { level = big = small = 0f; return false; }
		Evaluate( p, x, y, out level, out big, out small );
		return true;
	}

	/// <summary>¿(x, y) dentro del polígono? (borde incluido, o solo el interior con <paramref name="strict"/>).</summary>
	public bool Contains( WaterPolygon p, float x, float y, bool strict )
	{
		var v0 = Vertices[p.V[0]];
		var v1 = Vertices[p.V[1]];
		var v2 = Vertices[p.V[2]];
		if ( strict ? x <= v0.X || x >= v1.X : x < v0.X || x > v1.X ) return false;
		if ( p.IsQuad )
			return strict ? y > v0.Y && y < v2.Y : y >= v0.Y && y <= v2.Y;
		var yMin = Math.Min( v0.Y, v2.Y );
		var yMax = Math.Max( v0.Y, v2.Y );
		if ( strict ? y <= yMin || y >= yMax : y < yMin || y > yMax ) return false;
		var fx = (x - v0.X) / (v1.X - v0.X);
		var fy = (y - v0.Y) / (v2.Y - v0.Y);
		if ( v0.X == v2.X ) return strict ? fx + fy < 1f : fx + fy <= 1f;   // esquina recta en v0
		return strict ? fx > fy : fx >= fy;                                   // esquina recta en v1
	}

	/// <summary>Altura y olas interpoladas en (x, y) dentro de un polígono (sin comprobar que esté dentro).</summary>
	public void Evaluate( WaterPolygon p, float x, float y, out float level, out float big, out float small )
	{
		var v0 = Vertices[p.V[0]];
		var v1 = Vertices[p.V[1]];
		var v2 = Vertices[p.V[2]];
		var fx = (x - v0.X) / (v1.X - v0.X);
		var fy = (y - v0.Y) / (v2.Y - v0.Y);
		if ( p.IsQuad )
		{
			if ( fx + fy > 1f )
			{
				var v3 = Vertices[p.V[3]];
				var gy = 1f - fy;
				var gx = 1f - fx;
				level = (v1.Z - v3.Z) * gy + (v2.Z - v3.Z) * gx + v3.Z;
				big = (v1.BigWaves - v3.BigWaves) * gy + (v2.BigWaves - v3.BigWaves) * gx + v3.BigWaves;
				small = (v1.SmallWaves - v3.SmallWaves) * gy + (v2.SmallWaves - v3.SmallWaves) * gx + v3.SmallWaves;
			}
			else
			{
				level = (v1.Z - v0.Z) * fx + (v2.Z - v0.Z) * fy + v0.Z;
				big = (v1.BigWaves - v0.BigWaves) * fx + (v2.BigWaves - v0.BigWaves) * fy + v0.BigWaves;
				small = (v1.SmallWaves - v0.SmallWaves) * fx + (v2.SmallWaves - v0.SmallWaves) * fy + v0.SmallWaves;
			}
		}
		else if ( v0.X == v2.X )
		{
			level = (v1.Z - v0.Z) * fx + (v2.Z - v0.Z) * fy + v0.Z;
			big = (v1.BigWaves - v0.BigWaves) * fx + (v2.BigWaves - v0.BigWaves) * fy + v0.BigWaves;
			small = (v1.SmallWaves - v0.SmallWaves) * fx + (v2.SmallWaves - v0.SmallWaves) * fy + v0.SmallWaves;
		}
		else
		{
			var gx = 1f - fx;
			level = (v0.Z - v1.Z) * gx + (v2.Z - v1.Z) * fy + v1.Z;
			big = (v2.BigWaves - v1.BigWaves) * fy + (v0.BigWaves - v1.BigWaves) * gx + v1.BigWaves;
			small = (v2.SmallWaves - v1.SmallWaves) * fy + (v0.SmallWaves - v1.SmallWaves) * gx + v1.SmallWaves;
		}
	}

	// ---- Olas ----

	/// <summary><c>CMaths::ms_SinTable</c> (0xBB3E00): 256 senos.</summary>
	static readonly float[] SinTable = BuildSinTable();
	static float[] BuildSinTable()
	{
		var t = new float[256];
		var step = MathF.PI * 2f / 256f;
		for ( var i = 0; i < 256; i++ ) t[i] = MathF.Sin( i * step );
		return t;
	}

	/// <summary><c>faWaveMultipliersX</c> 0x8D38C8 y <c>faWaveMultipliersY</c> 0x8D38E8.</summary>
	static readonly float[] WaveMultX = { 1.00f, 0.85f, 0.73f, 0.77f, 0.75f, 0.80f, 0.73f, 0.80f };
	static readonly float[] WaveMultY = { 0.75f, 0.90f, 0.95f, 0.82f, 0.70f, 0.75f, 0.90f, 1.00f };

	/// <summary>Constantes del ejecutable: 256 / 2π (0x85A778) y 2π dividido por los períodos y las longitudes de onda.</summary>
	const float ToTable = 40.7436638f;
	const float W1Time = 0.00125663704f, W1Space = 0.09817477f;
	const float W2Time = 0.0017951959f, W2X = 0.24166098f, W2Y = 0.12083049f;
	const float W3Time = 0.0020943952f, W3Y = 0.31415927f;

	static float Sin( float rad ) => SinTable[(int)(rad * ToTable) & 0xFF];
	static float Cos( float rad ) => SinTable[(int)((rad + MathF.PI * 0.5f) * ToTable) & 0xFF];

	/// <summary>
	/// <c>CalculateWavesOnlyForCoordinate2</c> 0x6E7210: suma a <paramref name="result"/> las tres olas en el punto entero
	/// (x, y). <paramref name="timeMs"/> = <c>CTimer::m_snTimeInMilliseconds</c> − <c>m_nWaterTimeOffset</c> (sin signo);
	/// <paramref name="wavyness"/> = <c>CWeather::Wavyness</c>.
	/// </summary>
	public static void AddWaves( int x, int y, float bigWaves, float smallWaves, uint timeMs, float wavyness, ref float result )
	{
		x = Math.Abs( x );
		y = Math.Abs( y );
		var mult = WaveMultX[(x / 2) & 7] * WaveMultY[(y / 2) & 7] * wavyness;
		float fx = x, fy = y;
		var p1 = (timeMs % 5000u) * W1Time + (fy + fx) * W1Space;
		result += Sin( p1 ) * 2f * mult * bigWaves;
		var p2 = (timeMs % 3500u) * W2Time + fy * W2Y + fx * W2X;
		result += Sin( p2 ) * 1f * mult * smallWaves;
		var p3 = (timeMs % 3000u) * W3Time + fy * W3Y;
		result += Sin( p3 ) * 0.5f * mult * smallWaves;
	}

	/// <summary>
	/// <c>CalculateWavesOnlyForCoordinate</c> 0x6E6EF0 (la de la malla con olas): suma las olas a <paramref name="wave"/> y da la
	/// normal (sin normalizar la de cada ola, como el ejecutable), el multiplicador de color (<c>0,27 + 0,65 · brillo</c>) y el
	/// brillo del sol (<paramref name="sunGlare"/> = <c>CWeather::SunGlare</c>).
	/// </summary>
	public static void CalculateWaves( int x, int y, float bigWaves, float smallWaves, uint timeMs, float wavyness, float sunGlare,
		ref float wave, out float colourMult, out float glare, out float nx, out float ny, out float nz )
	{
		x = Math.Abs( x );
		y = Math.Abs( y );
		var mult = WaveMultX[(x / 2) & 7] * WaveMultY[(y / 2) & 7] * wavyness;
		float fx = x, fy = y;
		var p1 = (timeMs % 5000u) * W1Time + (fy + fx) * W1Space;
		wave += Sin( p1 ) * 2f * mult * bigWaves;
		var n1 = -(Cos( p1 ) * 2f * mult * bigWaves * W1Space);
		nx = n1; ny = n1; nz = 1f;
		var p2 = (timeMs % 3500u) * W2Time + fy * W2Y + fx * W2X;
		wave += Sin( p2 ) * 1f * mult * smallWaves;
		var n2 = Cos( p2 ) * 1f * mult * smallWaves * W2X;
		nx += n2; ny += n2;
		var p3 = (timeMs % 3000u) * W3Time + fy * W3Y;
		wave += Sin( p3 ) * 0.5f * mult * smallWaves;
		nx += Cos( p3 ) * 0.5f * mult * smallWaves * W3Y;

		var len = MathF.Sqrt( nx * nx + ny * ny + nz * nz );
		if ( len > 0f ) { nx /= len; ny /= len; nz /= len; }
		var level = (nx + ny + nz) * 0.577f;
		colourMult = MathF.Max( level, 0f ) * 0.65f + 0.27f;
		var g = level * 8f - 5f;
		glare = g < 0f ? 0f : MathF.Min( g, 0.99f ) * sunGlare;
	}

	/// <summary>
	/// <c>AddWaveToResult</c> 0x6E81E0: suma la ola a <paramref name="level"/> muestreando la malla de 2 m del juego (la celda
	/// de (x, y) se parte en dos triángulos y se interpola; la ola solo está definida en esos puntos). La normal sale de
	/// los dos vectores del triángulo.
	/// </summary>
	public static void AddWaveToResult( float x, float y, float bigWaves, float smallWaves, uint timeMs, float wavyness,
		ref float level, out float nx, out float ny, out float nz )
	{
		var hx = x * 0.5f;
		var hy = y * 0.5f;
		var fx = hx - MathF.Floor( hx );
		var fy = hy - MathF.Floor( hy );
		var ix = (int)(MathF.Floor( hx ) * 2f);
		var iy = (int)(MathF.Floor( hy ) * 2f);
		float w00 = 0, w10 = 0, w01 = 0, w11 = 0;
		if ( fy + fx < 1f )
		{
			AddWaves( ix, iy, bigWaves, smallWaves, timeMs, wavyness, ref w00 );
			AddWaves( ix + 2, iy, bigWaves, smallWaves, timeMs, wavyness, ref w10 );
			AddWaves( ix, iy + 2, bigWaves, smallWaves, timeMs, wavyness, ref w01 );
			level += w00 + (w10 - w00) * fx + (w01 - w00) * fy;
			// (2,0,a) × (0,2,b) = (−2a, −2b, 4)
			Normalise( -2f * (w10 - w00), -2f * (w01 - w00), 4f, out nx, out ny, out nz );
		}
		else
		{
			AddWaves( ix + 2, iy + 2, bigWaves, smallWaves, timeMs, wavyness, ref w11 );
			AddWaves( ix, iy + 2, bigWaves, smallWaves, timeMs, wavyness, ref w01 );
			AddWaves( ix + 2, iy, bigWaves, smallWaves, timeMs, wavyness, ref w10 );
			level += (1f - fy) * (w10 - w11) + (1f - fx) * (w01 - w11) + w11;
			// (−2,0,c) × (0,−2,d) = (2c, 2d, 4)
			Normalise( 2f * (w01 - w11), 2f * (w10 - w11), 4f, out nx, out ny, out nz );
		}
	}

	static void Normalise( float x, float y, float z, out float nx, out float ny, out float nz )
	{
		var l = MathF.Sqrt( x * x + y * y + z * z );
		if ( l <= 0f ) { nx = 0; ny = 0; nz = 1; return; }
		nx = x / l; ny = y / l; nz = z / l;
	}

	/// <summary>
	/// <c>GetWaterLevel</c> 0x6EB690: nivel del agua con olas en (x, y) para un cuerpo a altura z. Si el agua está a más de 3 m
	/// sobre z y el cuerpo no toca el agua (<paramref name="touchingWater"/>), no cuenta. La normal es la de la ola (arriba si
	/// no hay).
	/// </summary>
	public bool GetWaterLevel( float x, float y, float z, bool touchingWater, uint timeMs, float wavyness, out float level,
		out float nx, out float ny, out float nz )
	{
		nx = 0; ny = 0; nz = 1;
		if ( !GetWaterLevelNoWaves( x, y, z, out level, out var big, out var small ) ) return false;
		if ( !touchingWater && level - z > 3f )
		{
			level = 0f;
			return false;
		}
		AddWaveToResult( x, y, big, small, timeMs, wavyness, ref level, out nx, out ny, out nz );
		return true;
	}

	/// <summary>Nivel con olas sin la normal ni la prueba de contacto.</summary>
	public bool GetWaterLevel( float x, float y, float z, uint timeMs, float wavyness, out float level ) =>
		GetWaterLevel( x, y, z, true, timeMs, wavyness, out level, out _, out _, out _ );

	// ---- Color ----

	/// <summary>
	/// Alfa de las dos capas de agua (<c>RenderWater</c> 0x6EF673): <c>a</c> = alfa del timecyc · 0,5 para la segunda y
	/// <c>min( 255, 256 · a / (256 − a) )</c> para la primera, que sumadas dan el mismo alfa total.
	/// </summary>
	public static void LayerAlphas( float waterAlpha, out int alpha0, out int alpha1 )
	{
		var a = (int)(waterAlpha * 0.5f);
		alpha1 = a;
		alpha0 = a >= 256 ? 255 : Math.Min( 255, (a << 8) / (256 - a) );
	}
}
