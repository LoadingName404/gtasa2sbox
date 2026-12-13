using System.Globalization;
using GtaSa.Formats.Data;
using GtaSa.Formats.Water;

/// <summary>
/// water-dump (tarea 02h): lee <c>data/water.dat</c> con el lector de la biblioteca, arma <see cref="GameWater"/> (el port de
/// <c>CWaterLevel</c>), compara los conteos con los arreglos del juego y muestra niveles de agua y olas en puntos, la
/// geometría plana y la malla con olas alrededor de una posición. Con <c>--tsv</c> vuelca los vértices únicos y los polígonos
/// (los compara <c>_scripts/water_validate.py</c> contra una lectura independiente en Python).
/// </summary>
static class WaterCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>water-dump [carpeta del juego] [--archivo water1.dat] [--pos x,y] [--hora-ms n] [--tsv extracted/..]</summary>
	public static int Dump( string[] a )
	{
		string Opt( string name ) { var i = Array.IndexOf( a, name ); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
		var opts = new HashSet<string> { Opt( "--archivo" ), Opt( "--pos" ), Opt( "--hora-ms" ), Opt( "--tsv" ) };
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) && !opts.Contains( x ) ) ?? DefaultGameDir;
		var name = Opt( "--archivo" ) ?? "water.dat";
		var tsv = Opt( "--tsv" );
		if ( tsv != null && !Path.GetFullPath( tsv ).Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
		{
			Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." );
			return 1;
		}
		var ms = uint.Parse( Opt( "--hora-ms" ) ?? "12345", CultureInfo.InvariantCulture );
		var path = Path.Combine( dir, "data", name );
		var dat = WaterDatFile.Parse( File.ReadAllBytes( path ) );
		Console.WriteLine( $"{path}: {dat.Polygons.Count} polígonos ({dat.QuadCount} cuadriláteros, {dat.TriangleCount} triángulos)" );
		foreach ( var w in dat.Warnings ) Console.WriteLine( $"  aviso: {w}" );
		var water = GameWater.Create( dat );
		foreach ( var w in water.Warnings ) Console.WriteLine( $"  aviso: {w}" );
		var invisible = water.Quads.Count( q => q.Invisible ) + water.Triangles.Count( t => t.Invisible );
		var limited = water.Quads.Count( q => q.LimitedDepth ) + water.Triangles.Count( t => t.LimitedDepth );
		Console.WriteLine( $"GameWater: {water.Vertices.Count}/{GameWater.MaxVertices} vértices únicos, {water.Quads.Count}/{GameWater.MaxQuads} cuadriláteros, " +
			$"{water.Triangles.Count}/{GameWater.MaxTriangles} triángulos, {invisible} invisibles, {limited} con profundidad limitada" );

		var perBlock = new int[GameWater.BlocksPerSide * GameWater.BlocksPerSide];
		var covered = 0;
		for ( var bx = 0; bx < GameWater.BlocksPerSide; bx++ )
			for ( var by = 0; by < GameWater.BlocksPerSide; by++ )
			{
				var cx = bx * GameWater.BlockSize - GameWater.WorldHalf + GameWater.BlockSize / 2f;
				var cy = by * GameWater.BlockSize - GameWater.WorldHalf + GameWater.BlockSize / 2f;
				if ( water.GetWaterLevelNoWaves( cx, cy, 0f, out _, out _, out _ ) ) covered++;
				perBlock[bx * GameWater.BlocksPerSide + by] = 1;
			}
		Console.WriteLine( $"  centros de bloque con agua: {covered}/{perBlock.Length}" );

		// Cobertura del mapa: muestreo cada 20 m en todo el mundo (agua con z = 0, 'tocando' el agua).
		long total = 0, wet = 0;
		for ( var y = -2990; y < 3000; y += 20 )
			for ( var x = -2990; x < 3000; x += 20 )
			{
				total++;
				if ( water.GetWaterLevelNoWaves( x, y, 0f, out _, out _, out _ ) ) wet++;
			}
		Console.WriteLine( $"  puntos con agua (a z = 0, cada 20 m): {wet}/{total} ({100.0 * wet / total:0.0} %)" );

		Console.WriteLine( "  puntos conocidos (x, y, z → nivel, olas grandes, pequeñas, nivel con olas):" );
		foreach ( var (x, y, z, what) in new (float, float, float, string)[]
		{
			( 2400, -1900, 0, "mar al este de Los Santos" ), ( 0, -3200, 0, "mar fuera del mundo" ), ( 2500, 2500, 0, "interior de Las Venturas" ),
			( -1610 + 10, 168 - 10, 0, "triángulo de San Fierro" ), ( -750, -1980, 5, "lago invisible" ), ( 2000, -1000, 0, "tierra (Los Santos)" ),
		} )
		{
			var ok = water.GetWaterLevel( x, y, z, true, ms, 0.5f, out var lvl, out var nx, out var ny, out var nz );
			water.GetWaterLevelNoWaves( x, y, z, out var l0, out var big, out var small );
			Console.WriteLine( $"    {what,-28} ({x,6:0}, {y,6:0}, {z,3:0}) → {(ok ? "agua" : "sin agua")}: nivel {l0:0.###}, olas {big:0.###}/{small:0.###}, con olas {lvl:0.###}, normal ({nx:0.###}, {ny:0.###}, {nz:0.###})" );
		}

		var pos = Opt( "--pos" )?.Split( ',' ).Select( s => float.Parse( s, CultureInfo.InvariantCulture ) ).ToArray() ?? new[] { 2400f, -1900f };
		var range = WaterRange.AroundCamera( pos[0], pos[1] );
		var fv = new List<WaterVert>();
		var fi = new List<int>();
		var sw = System.Diagnostics.Stopwatch.StartNew();
		WaterGeometry.BuildFlat( water, range, pos[0], pos[1], 1200f, fv, fi );
		var tFlat = sw.Elapsed.TotalMilliseconds;
		var dv = new List<WaterVert>();
		var di = new List<int>();
		sw.Restart();
		WaterGeometry.BuildDetail( water, range, pos[0], pos[1], ms, 0.5f, 1f, 200, 220, 255, dv, di );
		var tDetail = sw.Elapsed.TotalMilliseconds;
		Console.WriteLine( $"  en ({pos[0]:0}, {pos[1]:0}) rango x {range.MinX}..{range.MaxX}, y {range.MinY}..{range.MaxY}:" );
		Console.WriteLine( $"    plana: {fv.Count} vértices, {fi.Count / 3} triángulos ({tFlat:0.0} ms)" );
		Console.WriteLine( $"    con olas: {dv.Count} vértices, {di.Count / 3} triángulos ({tDetail:0.0} ms); z de {(dv.Count > 0 ? dv.Min( v => v.Z ) : 0):0.###} a {(dv.Count > 0 ? dv.Max( v => v.Z ) : 0):0.###}" );

		if ( tsv != null )
		{
			Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) ) );
			using var o = new StreamWriter( tsv );
			o.WriteLine( "# vértices: idx x y z big small flowX flowY" );
			for ( var i = 0; i < water.Vertices.Count; i++ )
			{
				var v = water.Vertices[i];
				o.WriteLine( string.Join( "\t", "V", i, v.X, v.Y, v.Z.ToString( "0.#####", CultureInfo.InvariantCulture ), v.BigWaves.ToString( "0.#####", CultureInfo.InvariantCulture ),
					v.SmallWaves.ToString( "0.#####", CultureInfo.InvariantCulture ), v.FlowX, v.FlowY ) );
			}
			foreach ( var q in water.Quads ) o.WriteLine( string.Join( "\t", "Q", q.Line, string.Join( ",", q.V ), q.Invisible ? 1 : 0, q.LimitedDepth ? 1 : 0 ) );
			foreach ( var t in water.Triangles ) o.WriteLine( string.Join( "\t", "T", t.Line, string.Join( ",", t.V ), t.Invisible ? 1 : 0, t.LimitedDepth ? 1 : 0 ) );
			Console.WriteLine( $"  volcado en {tsv}" );
		}
		return 0;
	}
}
