using System;
using System.Collections.Generic;

namespace GtaSa.Formats.Water;

/// <summary>Vértice de la malla de agua, en metros del juego. <c>R,G,B</c>: color de vértice (solo la malla con olas).</summary>
public struct WaterVert
{
	public float X, Y, Z;
	public byte R, G, B;
}

/// <summary>Rectángulo de la malla con olas alrededor de la cámara (<c>CameraRangeMinX/MaxX/MinY/MaxY</c>), en múltiplos de 2 m.</summary>
public readonly struct WaterRange : IEquatable<WaterRange>
{
	public readonly int MinX, MaxX, MinY, MaxY;
	public WaterRange( int minX, int maxX, int minY, int maxY ) { MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; }

	/// <summary><c>CWaterLevel::SetCameraRange</c> 0x6E9C80: ±<see cref="GameWater.DetailedWaterDist"/> m alrededor de la cámara, a múltiplos de 2.</summary>
	public static WaterRange AroundCamera( float camX, float camY )
	{
		static int Min( float p ) => 2 * (int)MathF.Floor( (p - GameWater.DetailedWaterDist) / 2f );
		static int Max( float p ) => 2 * (int)MathF.Ceiling( (p + GameWater.DetailedWaterDist) / 2f );
		return new WaterRange( Min( camX ), Max( camX ), Min( camY ), Max( camY ) );
	}

	public bool Equals( WaterRange o ) => MinX == o.MinX && MaxX == o.MaxX && MinY == o.MinY && MaxY == o.MaxY;
	public override bool Equals( object obj ) => obj is WaterRange r && Equals( r );
	public override int GetHashCode() => HashCode.Combine( MinX, MaxX, MinY, MaxY );
}

/// <summary>
/// Geometría del agua que arma <c>CWaterLevel::RenderWater</c> (0x6EF650):
/// <list type="bullet">
/// <item><b>Plana</b> (<c>RenderFlatWaterRectangle/Triangle</c>): cada polígono visible de <c>water.dat</c> sin olas, recortado para
/// dejar libre el rectángulo de la cámara (el juego lo hace partiendo cada polígono contra <c>CameraRange*</c> en
/// <c>RenderWaterRectangle</c>/<c>Triangle</c>), más un cuadrado de 500 m por cada bloque fuera del mundo (océano a nivel 0 con olas
/// grandes 1,0, <c>RenderWater</c>).</item>
/// <item><b>Con olas</b> (<c>RenderHighDetailWaterRectangle/Triangle</c>, 0x6EB810 y 0x6EDDC0): malla de 2 m dentro del
/// rectángulo de la cámara; cada vértice sube con <see cref="GameWater.CalculateWaves"/> (amplitud completa hasta 36 m de la cámara
/// y desvanecida a cero a los 48) y toma el color del agua × el multiplicador de la ola.</item>
/// </list>
/// APROXIMACIÓN: el juego parte los rectángulos con una malla regular por polígono y los triángulos con celdas cortadas; aquí
/// una malla global de 2 m con la diagonal elegida por celda (mismo resultado, otra triangulación), y sin la partición de
/// <c>BigPolySize</c> (168 m), que solo sirve a la precisión de los vértices del juego.
/// </summary>
public static class WaterGeometry
{
	/// <summary>Cuadrados de 500 m fuera del mundo a menos de <paramref name="radius"/> de la cámara (esquina mínima, en metros).</summary>
	public static IEnumerable<(int X, int Y)> OutsideBlocks( float camX, float camY, float radius )
	{
		var x0 = (int)MathF.Floor( (camX - radius + GameWater.WorldHalf) / GameWater.BlockSize );
		var x1 = (int)MathF.Floor( (camX + radius + GameWater.WorldHalf) / GameWater.BlockSize );
		var y0 = (int)MathF.Floor( (camY - radius + GameWater.WorldHalf) / GameWater.BlockSize );
		var y1 = (int)MathF.Floor( (camY + radius + GameWater.WorldHalf) / GameWater.BlockSize );
		for ( var bx = x0; bx <= x1; bx++ )
			for ( var by = y0; by <= y1; by++ )
			{
				if ( bx >= 0 && bx < GameWater.BlocksPerSide && by >= 0 && by < GameWater.BlocksPerSide ) continue;
				yield return (bx * GameWater.BlockSize - (int)GameWater.WorldHalf, by * GameWater.BlockSize - (int)GameWater.WorldHalf);
			}
	}

	// ---------------------------------------------------------------- plana

	/// <summary>
	/// Agua plana (sin olas) fuera de <paramref name="range"/>: polígonos visibles + océano de los bloques fuera del mundo a
	/// menos de <paramref name="oceanRadius"/> de (camX, camY). Triángulos antihorarios vistos desde arriba.
	/// </summary>
	public static void BuildFlat( GameWater water, WaterRange range, float camX, float camY, float oceanRadius,
		List<WaterVert> verts, List<int> indices )
	{
		verts.Clear();
		indices.Clear();
		var poly = new List<(float X, float Y)>( 8 );
		foreach ( var q in water.Quads )
		{
			if ( q.Invisible ) continue;
			var v = water.Vertices;
			poly.Clear();
			poly.Add( (v[q.V[0]].X, v[q.V[0]].Y) );
			poly.Add( (v[q.V[1]].X, v[q.V[1]].Y) );
			poly.Add( (v[q.V[3]].X, v[q.V[3]].Y) );
			poly.Add( (v[q.V[2]].X, v[q.V[2]].Y) );
			EmitOutside( poly, range, verts, indices, ( x, y ) => { water.Evaluate( q, x, y, out var z, out _, out _ ); return z; } );
		}
		foreach ( var t in water.Triangles )
		{
			if ( t.Invisible ) continue;
			var v = water.Vertices;
			poly.Clear();
			poly.Add( (v[t.V[0]].X, v[t.V[0]].Y) );
			poly.Add( (v[t.V[1]].X, v[t.V[1]].Y) );
			poly.Add( (v[t.V[2]].X, v[t.V[2]].Y) );
			if ( Area( poly ) < 0f ) poly.Reverse();
			EmitOutside( poly, range, verts, indices, ( x, y ) => { water.Evaluate( t, x, y, out var z, out _, out _ ); return z; } );
		}
		foreach ( var (bx, by) in OutsideBlocks( camX, camY, oceanRadius ) )
		{
			poly.Clear();
			poly.Add( (bx, by) );
			poly.Add( (bx + GameWater.BlockSize, by) );
			poly.Add( (bx + GameWater.BlockSize, by + GameWater.BlockSize) );
			poly.Add( (bx, by + GameWater.BlockSize) );
			EmitOutside( poly, range, verts, indices, ( x, y ) => 0f );
		}
	}

	static float Area( List<(float X, float Y)> p )
	{
		var a = 0f;
		for ( var i = 0; i < p.Count; i++ )
		{
			var (x0, y0) = p[i];
			var (x1, y1) = p[(i + 1) % p.Count];
			a += x0 * y1 - x1 * y0;
		}
		return a * 0.5f;
	}

	/// <summary>Parte del polígono convexo fuera del rectángulo: izquierda, derecha, y abajo y arriba entre las dos.</summary>
	static void EmitOutside( List<(float X, float Y)> poly, WaterRange r, List<WaterVert> verts, List<int> indices, Func<float, float, float> z )
	{
		var left = Clip( poly, 0, r.MinX, true );
		var right = Clip( poly, 0, r.MaxX, false );
		var mid = Clip( Clip( poly, 0, r.MinX, false ), 0, r.MaxX, true );
		var bottom = Clip( mid, 1, r.MinY, true );
		var top = Clip( mid, 1, r.MaxY, false );
		foreach ( var p in new[] { left, right, bottom, top } ) Fan( p, verts, indices, z );
	}

	/// <summary>Sutherland–Hodgman contra un semiplano: eje 0 = x, 1 = y; <paramref name="keepBelow"/> deja lo que es ≤ el valor, si no lo ≥.</summary>
	static List<(float X, float Y)> Clip( List<(float X, float Y)> input, int axis, float value, bool keepBelow )
	{
		var output = new List<(float X, float Y)>( input.Count + 2 );
		if ( input.Count == 0 ) return output;
		float D( (float X, float Y) p ) => (keepBelow ? value - (axis == 0 ? p.X : p.Y) : (axis == 0 ? p.X : p.Y) - value);
		for ( var i = 0; i < input.Count; i++ )
		{
			var a = input[i];
			var b = input[(i + 1) % input.Count];
			var da = D( a );
			var db = D( b );
			if ( da >= 0f ) output.Add( a );
			if ( da >= 0f != db >= 0f )
			{
				var t = da / (da - db);
				output.Add( (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t) );
			}
		}
		return output;
	}

	static void Fan( List<(float X, float Y)> p, List<WaterVert> verts, List<int> indices, Func<float, float, float> z )
	{
		// Descarta lo degenerado (un borde común deja polígonos de área cero).
		if ( p.Count < 3 || MathF.Abs( Area( p ) ) < 0.01f ) return;
		var first = verts.Count;
		foreach ( var (x, y) in p ) verts.Add( new WaterVert { X = x, Y = y, Z = z( x, y ), R = 255, G = 255, B = 255 } );
		for ( var i = 1; i < p.Count - 1; i++ )
		{
			indices.Add( first );
			indices.Add( first + i );
			indices.Add( first + i + 1 );
		}
	}

	// ----------------------------------------------------------- con olas

	/// <summary>
	/// Malla con olas dentro de <paramref name="range"/>, alrededor de la cámara (camX, camY).
	/// <paramref name="timeMs"/> = <c>CTimer::m_snTimeInMilliseconds</c>; <paramref name="waterR"/>/G/B = color del agua del timecyc.
	/// </summary>
	public static void BuildDetail( GameWater water, WaterRange range, float camX, float camY, uint timeMs, float wavyness, float sunGlare,
		byte waterR, byte waterG, byte waterB, List<WaterVert> verts, List<int> indices )
	{
		verts.Clear();
		indices.Clear();
		const int Step = 2;
		var nx = (range.MaxX - range.MinX) / Step + 1;
		var ny = (range.MaxY - range.MinY) / Step + 1;
		if ( nx < 2 || ny < 2 ) return;
		var map = new int[nx * ny];
		Array.Fill( map, -1 );

		int Vertex( int i, int j )
		{
			var k = j * nx + i;
			if ( map[k] >= 0 ) return map[k];
			var x = range.MinX + i * Step;
			var y = range.MinY + j * Step;
			// Nivel y amplitud en el vértice (en el borde entre polígonos vale cualquiera de los dos).
			if ( !water.FindPolygon( x, y, out _, out var level, out var big, out var small, strict: false, visibleOnly: true ) )
			{
				level = 0f; big = 0f; small = 0f;
			}
			// Amplitud completa hasta 3/4 del radio y desvanecida a cero en el radio (FUN_006E91D0).
			var d = MathF.Sqrt( (camX - x) * (camX - x) + (camY - y) * (camY - y) ) / GameWater.DetailedWaterDist;
			var fade = d <= 1f ? (d > 0.75f ? (1f - d) * 4f : 1f) : 0f;
			var z = level;
			GameWater.CalculateWaves( x, y, fade * big, fade * small, timeMs, wavyness, sunGlare, ref z, out var colourMult, out _, out _, out _, out _ );
			map[k] = verts.Count;
			verts.Add( new WaterVert
			{
				X = x, Y = y, Z = z,
				R = (byte)(int)(waterR * colourMult), G = (byte)(int)(waterG * colourMult), B = (byte)(int)(waterB * colourMult),
			} );
			return map[k];
		}

		bool In( float x, float y ) => water.FindPolygon( x, y, out _, out _, out _, out _, strict: true, visibleOnly: true );

		for ( var j = 0; j < ny - 1; j++ )
			for ( var i = 0; i < nx - 1; i++ )
			{
				float x0 = range.MinX + i * Step, y0 = range.MinY + j * Step;
				// Diagonal a–d: a = (x0,y0), b = (x0+2,y0), c = (x0,y0+2), d = (x0+2,y0+2). Los baricentros de cada mitad deben
				// quedar dentro del polígono (estricto: el de la mitad equivocada cae sobre el borde diagonal).
				var a1 = In( x0 + 4f / 3f, y0 + 2f / 3f );
				var a2 = In( x0 + 2f / 3f, y0 + 4f / 3f );
				if ( a1 && a2 )
				{
					int a = Vertex( i, j ), b = Vertex( i + 1, j ), c = Vertex( i, j + 1 ), d = Vertex( i + 1, j + 1 );
					AddTri( indices, a, b, d );
					AddTri( indices, a, d, c );
				}
				else if ( a1 || a2 )
				{
					int a = Vertex( i, j ), b = Vertex( i + 1, j ), c = Vertex( i, j + 1 ), d = Vertex( i + 1, j + 1 );
					if ( a1 ) AddTri( indices, a, b, d );
					else AddTri( indices, a, d, c );
				}
				else
				{
					var b1 = In( x0 + 2f / 3f, y0 + 2f / 3f );
					var b2 = In( x0 + 4f / 3f, y0 + 4f / 3f );
					if ( !b1 && !b2 ) continue;
					int a = Vertex( i, j ), b = Vertex( i + 1, j ), c = Vertex( i, j + 1 ), d = Vertex( i + 1, j + 1 );
					if ( b1 ) AddTri( indices, a, b, c );
					if ( b2 ) AddTri( indices, b, d, c );
				}
			}

		// Solo los vértices usados (la malla es global y casi siempre se usan todos).
	}

	static void AddTri( List<int> idx, int a, int b, int c ) { idx.Add( a ); idx.Add( b ); idx.Add( c ); }
}

/// <summary>
/// Desplazamiento de las dos capas de textura del agua (<c>RenderWater</c> 0x6EF673, antes de dibujar): las dos acumulan el
/// flujo (<c>m_CurrentFlow</c>, 0 con los datos de Steam) y la segunda capa oscila con el seno/coseno de un ciclo de 4096 ms,
/// escalado por <c>CWeather::Wavyness</c>; la primera capa oscila en V con un ciclo de 8192 ms. UV de cada capa:
/// <c>mundo(m) / tamaño + desplazamiento</c> con tamaño 25 m (primera) y 12,5 m (segunda).
/// </summary>
public sealed class WaterTextureShift
{
	// 0x8D3824..0x8D3830: acumuladores (empiezan en 0,5).
	float _ax = 0.5f, _ay = 0.5f, _bx = 0.5f, _by = 0.5f;

	/// <summary><c>TextureShiftFirstU/V</c> (0xC2117C, 0xC21178) y <c>TextureShiftSecondU/V</c> (0xC21184, 0xC21180).</summary>
	public float FirstU { get; private set; } = 0.5f;
	public float FirstV { get; private set; } = 0.5f;
	public float SecondU { get; private set; } = 0.5f;
	public float SecondV { get; private set; } = 0.5f;

	/// <param name="timeStep"><c>CTimer::ms_fTimeStep</c> (1 = 1/50 s).</param>
	public void Update( float timeStep, float flowX, float flowY, uint timeMs, float wavyness )
	{
		var f1 = timeStep * flowX * 0.04f;
		var f2 = timeStep * flowY * 0.04f;
		_ax += 0.08f * f1;
		_ay += 0.08f * f2;
		if ( _ax > 1f ) _ax -= 1f;
		if ( _ay > 1f ) _ay -= 1f;
		_bx += f1 * 0.04f;
		_by += f2 * 0.04f;
		if ( _bx > 1f ) _bx -= 1f;
		if ( _by > 1f ) _by -= 1f;

		var a1 = (timeMs & 0xFFFu) * 0.0015339808f;
		SecondU = MathF.Sin( a1 ) * wavyness * 0.08f + _ax;
		SecondV = MathF.Cos( a1 ) * wavyness * 0.08f + _ay;
		var a2 = (timeMs & 0x1FFFu) * 0.00076699040f;
		FirstU = _bx;
		FirstV = MathF.Cos( a2 ) * 0.024f + _by;
	}
}
