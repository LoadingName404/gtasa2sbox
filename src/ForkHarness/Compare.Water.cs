// 03f (PR 6): el port del fork de CWaterLevel (GTA/Game/Water/WaterLevel.cs, WaterGeometry.cs) contra el nuestro (GameWater,
// WaterGeometry), con los mismos polígonos de water.dat. Todo tiene que dar igual: vértices únicos, polígonos, niveles y olas en
// una malla de puntos, la geometría plana y con olas alrededor de varias cámaras, el desplazamiento de textura y los alfas.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	static void WaterPort( Tally t, Ours.Data.WaterDatFile oursDat, Fork.WaterData forkData )
	{
		var a = Ours.Water.GameWater.Create( oursDat );
		var b = Fork.WaterLevel.Create( forkData );
		void Check( string what, bool ok, string example = null ) => t.Add( ok ? $"port: {what} igual" : $"port: {what} distinto", ok ? null : example );

		t.Add( "port: vértices únicos / cuadriláteros / triángulos", null, b.Vertices.Count );
		Check( "conteos (vértices, cuadriláteros, triángulos)", a.Vertices.Count == b.Vertices.Count && a.Quads.Count == b.Quads.Count && a.Triangles.Count == b.Triangles.Count,
			$"{a.Vertices.Count}/{a.Quads.Count}/{a.Triangles.Count} vs {b.Vertices.Count}/{b.Quads.Count}/{b.Triangles.Count}" );
		Check( "avisos de capacidad", a.Warnings.Count == b.Warnings.Count );

		for ( var i = 0; i < Math.Min( a.Vertices.Count, b.Vertices.Count ); i++ )
		{
			var u = a.Vertices[i];
			var v = b.Vertices[i];
			Check( "vértice", u.X == v.X && u.Y == v.Y && u.Z == v.Z && u.BigWaves == v.BigWaves && u.SmallWaves == v.SmallWaves && u.FlowX == v.FlowX && u.FlowY == v.FlowY, $"#{i}" );
		}

		bool SamePolys( List<Ours.Water.WaterPolygon> x, List<Fork.WaterLevelPolygon> y ) =>
			x.Count == y.Count && x.Zip( y ).All( p => p.First.V.SequenceEqual( p.Second.V ) && p.First.Invisible == p.Second.Invisible && p.First.LimitedDepth == p.Second.LimitedDepth && p.First.Line == p.Second.Line );
		Check( "cuadriláteros (vértices, flags, línea)", SamePolys( a.Quads, b.Quads ) );
		Check( "triángulos (vértices, flags, línea)", SamePolys( a.Triangles, b.Triangles ) );

		// nivel y olas en una malla de puntos (con tres alturas de cuerpo: la prueba de profundidad) y los dos modos de FindPolygon
		long points = 0, wet = 0, different = 0;
		for ( var y = -3100; y <= 3100; y += 17 )
			for ( var x = -3100; x <= 3100; x += 17 )
				foreach ( var z in new[] { -30f, 0f, 40f } )
				{
					points++;
					var ra = a.GetWaterLevelNoWaves( x + 0.25f, y + 0.5f, z, out var la, out var ba, out var sa );
					var rb = b.GetWaterLevelNoWaves( x + 0.25f, y + 0.5f, z, out var lb, out var bb, out var sb );
					if ( ra ) wet++;
					if ( ra != rb || la != lb || ba != bb || sa != sb ) different++;
				}
		t.Add( "port: puntos de nivel de agua comprobados", null, (int)points );
		t.Add( "port: de ellos con agua", null, (int)wet );
		Check( "GetWaterLevelNoWaves en todos los puntos", different == 0, $"{different} puntos" );

		different = 0;
		points = 0;
		foreach ( var strict in new[] { false, true } )
			for ( var y = -3100; y <= 3100; y += 23 )
				for ( var x = -3100; x <= 3100; x += 23 )
				{
					points++;
					var ra = a.FindPolygon( x, y, out var pa, out var la, out var ba, out var sa, strict, true );
					var rb = b.FindPolygon( x, y, out var pb, out var lb, out var bb, out var sb, strict, true );
					var polyA = pa is null ? -1 : a.Quads.Concat( a.Triangles ).ToList().IndexOf( pa );
					var polyB = pb is null ? -1 : b.Quads.Concat( b.Triangles ).ToList().IndexOf( pb );
					if ( ra != rb || la != lb || ba != bb || sa != sb || polyA != polyB ) different++;
				}
		Check( "FindPolygon (estricto y no, solo visibles)", different == 0, $"{different} de {points}" );

		// nivel con olas y normal, con el reloj del juego en varios instantes y con las dos pruebas de contacto
		different = 0;
		points = 0;
		foreach ( var ms in new uint[] { 0, 1234, 4999, 12345, 3_000_000_001u } )
			foreach ( var wavy in new[] { 0.3f, 1f } )
				for ( var y = -2990; y <= 2990; y += 61 )
					for ( var x = -2990; x <= 2990; x += 61 )
						foreach ( var touching in new[] { true, false } )
						{
							points++;
							var ra = a.GetWaterLevel( x + 0.3f, y + 0.7f, 0f, touching, ms, wavy, out var la, out var nxa, out var nya, out var nza );
							var rb = b.GetWaterLevel( x + 0.3f, y + 0.7f, 0f, touching, ms, wavy, out var lb, out var nxb, out var nyb, out var nzb );
							if ( ra != rb || la != lb || nxa != nxb || nya != nyb || nza != nzb ) different++;
						}
		Check( "GetWaterLevel con olas y normal", different == 0, $"{different} de {points}" );

		// las olas de la malla que se dibuja, punto a punto
		different = 0;
		points = 0;
		foreach ( var ms in new uint[] { 0, 777, 4321, 99999 } )
			for ( var y = -64; y <= 64; y += 2 )
				for ( var x = -64; x <= 64; x += 2 )
				{
					points++;
					float wa = 1f, wb = 1f;
					Ours.Water.GameWater.CalculateWaves( x, y, 0.8f, 0.6f, ms, 0.7f, 0.9f, ref wa, out var cma, out var ga, out var nxa, out var nya, out var nza );
					Fork.WaterLevel.CalculateWaves( x, y, 0.8f, 0.6f, ms, 0.7f, 0.9f, ref wb, out var cmb, out var gb, out var nxb, out var nyb, out var nzb );
					if ( wa != wb || cma != cmb || ga != gb || nxa != nxb || nya != nyb || nza != nzb ) different++;
				}
		Check( "CalculateWaves (altura, color, brillo, normal)", different == 0, $"{different} de {points}" );

		different = 0;
		for ( var al = 0; al <= 255; al++ )
		{
			Ours.Water.GameWater.LayerAlphas( al, out var a0, out var a1 );
			Fork.WaterLevel.LayerAlphas( al, out var b0, out var b1 );
			if ( a0 != b0 || a1 != b1 ) different++;
		}
		Check( "LayerAlphas (0 a 255)", different == 0, $"{different} de 256" );

		// geometría alrededor de varias cámaras: tierra, costa, mar, esquinas del mundo y fuera de él
		var cameras = new (float X, float Y)[] { (2400, -1900), (0, -3200), (2500, 2500), (-1610, 168), (-750, -1980), (2000, -1000), (-2990, -2990), (3100, 3100), (-3400, 600), (350, -2150), (1300, -3010) };
		foreach ( var (cx, cy) in cameras )
		{
			var ra = Ours.Water.WaterRange.AroundCamera( cx, cy );
			var rb = Fork.WaterRange.AroundCamera( cx, cy );
			var sameRange = ra.MinX == rb.MinX && ra.MaxX == rb.MaxX && ra.MinY == rb.MinY && ra.MaxY == rb.MaxY;
			var fva = new List<Ours.Water.WaterVert>();
			var fvb = new List<Fork.WaterMeshVertex>();
			var fia = new List<int>();
			var fib = new List<int>();
			Ours.Water.WaterGeometry.BuildFlat( a, ra, cx, cy, 1300f, fva, fia );
			Fork.WaterGeometry.BuildFlat( b, rb, cx, cy, 1300f, fvb, fib );
			var flat = sameRange && fia.SequenceEqual( fib ) && fva.Count == fvb.Count && fva.Zip( fvb ).All( p => p.First.X == p.Second.X && p.First.Y == p.Second.Y && p.First.Z == p.Second.Z && p.First.R == p.Second.R && p.First.G == p.Second.G && p.First.B == p.Second.B );
			Check( "geometría plana", flat, $"cámara ({cx}, {cy}): {fva.Count}/{fia.Count} vs {fvb.Count}/{fib.Count}" );

			var dva = new List<Ours.Water.WaterVert>();
			var dvb = new List<Fork.WaterMeshVertex>();
			var dia = new List<int>();
			var dib = new List<int>();
			Ours.Water.WaterGeometry.BuildDetail( a, ra, cx, cy, 12345, 0.5f, 1f, 60, 100, 125, dva, dia );
			Fork.WaterGeometry.BuildDetail( b, rb, cx, cy, 12345, 0.5f, 1f, 60, 100, 125, dvb, dib );
			var detail = dia.SequenceEqual( dib ) && dva.Count == dvb.Count && dva.Zip( dvb ).All( p => p.First.X == p.Second.X && p.First.Y == p.Second.Y && p.First.Z == p.Second.Z && p.First.R == p.Second.R && p.First.G == p.Second.G && p.First.B == p.Second.B );
			Check( "malla con olas", detail, $"cámara ({cx}, {cy}): {dva.Count}/{dia.Count} vs {dvb.Count}/{dib.Count}" );
			t.Add( "port: triángulos de la malla con olas (suma de las cámaras)", null, dib.Count / 3 );
			t.Add( "port: triángulos de la malla plana (suma de las cámaras)", null, fib.Count / 3 );
		}

		// los desplazamientos de textura de las dos capas, paso a paso
		var sa2 = new Ours.Water.WaterTextureShift();
		var sb2 = new Fork.WaterTextureShift();
		var same = true;
		uint now = 5;
		for ( var i = 0; i < 4000; i++ )
		{
			now += (uint)(13 + i % 11);
			var step = 0.3f + i % 7 * 0.4f;
			var flow = (i % 5) * 0.1f;
			sa2.Update( step, flow, -flow, now, 0.3f + i % 4 * 0.2f );
			sb2.Update( step, flow, -flow, now, 0.3f + i % 4 * 0.2f );
			same &= sa2.FirstU == sb2.FirstU && sa2.FirstV == sb2.FirstV && sa2.SecondU == sb2.SecondU && sa2.SecondV == sb2.SecondV;
		}
		Check( "WaterTextureShift (4000 pasos)", same );
	}
}
