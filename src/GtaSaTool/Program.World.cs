using System.Diagnostics;
using GtaSa.Formats.Col;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

/// <summary>Tarea 02e: la escena de San Andreas sin editor (punto de aparición, instancias cercanas, suelo bajo el spawn).</summary>
static class WorldCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>world-zone [carpeta] [--radio m] [--cerca m] [--pos x,y]</summary>
	public static int Zone( string[] a )
	{
		string dir = DefaultGameDir;
		float radius = 250f, near = 60f;
		RwV3? pos = null;
		for ( var i = 0; i < a.Length; i++ )
		{
			if ( a[i] == "--radio" ) radius = float.Parse( a[++i], System.Globalization.CultureInfo.InvariantCulture );
			else if ( a[i] == "--cerca" ) near = float.Parse( a[++i], System.Globalization.CultureInfo.InvariantCulture );
			else if ( a[i] == "--pos" )
			{
				var p = a[++i].Split( ',' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
				pos = new RwV3( p[0], p[1], p.Length > 2 ? p[2] : 0f );
			}
			else if ( !a[i].StartsWith( "--" ) ) dir = a[i];
		}

		var sw = Stopwatch.StartNew();
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		Console.WriteLine( $"MapData: {map.Instances.Count} instancias en {sw.ElapsedMilliseconds} ms" );

		var spawn = SpawnChoice.GroveStreet( map );
		Console.WriteLine( $"spawn ({(spawn.FromData ? $"enex {SpawnChoice.EntryExitName}" : "respaldo fijo")}): {spawn.PosGta}, rumbo {spawn.Heading * 180f / MathF.PI:0.#}°" );
		var center = pos ?? spawn.PosGta;

		sw.Restart();
		// Las instancias del mundo abierto que el streamer recorre (WorldLayout: área 0/13, con definición), sin los LOD.
		var w = new WorldLayout( map, WorldRules.AreaNormalWorld, null );
		var sel = new List<(int Instance, float Distance)>();
		for ( var i = 0; i < w.Count; i++ )
		{
			if ( !w.Included[i] || w.BigBuilding[i] ) continue;
			float dx = w.Position[i].X - center.X, dy = w.Position[i].Y - center.Y;
			var d = MathF.Sqrt( dx * dx + dy * dy );
			if ( d <= radius ) sel.Add( (i, d) );
		}
		sel.Sort( ( x, y ) => x.Distance.CompareTo( y.Distance ) );
		Console.WriteLine( $"mundo abierto a menos de {radius} m de {center} en {sw.ElapsedMilliseconds} ms: {sel.Count} instancias sin LOD, " +
			$"{sel.Count( e => w.Invisible[e.Instance] )} invisibles, {sel.Count( e => map.Instances[e.Instance].Def.Kind == IdeObjectKind.TimeObject )} tobj, " +
			$"{sel.Select( e => map.Instances[e.Instance].Def.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).Count()} modelos" );
		var nearSel = sel.Where( e => e.Distance <= near ).ToList();
		Console.WriteLine( $"  a menos de {near} m: {nearSel.Count} instancias" );
		var headingOnly = sel.Count( e => WorldRules.UsesHeadingOnly( map.Instances[e.Instance].Inst ) );
		var tilted = sel.Count( e => { var q = map.Instances[e.Instance].Inst.RotationFile; return WorldRules.UsesHeadingOnly( map.Instances[e.Instance].Inst ) && (q.X != 0 || q.Y != 0); } );
		Console.WriteLine( $"  rotación: {headingOnly} solo rumbo ({tilted} con x/y pequeños que el juego descarta), {sel.Count - headingOnly} cuaternión completo" );
		var area13 = sel.Count( e => map.Instances[e.Instance].Inst.Interior == WorldRules.AreaEverywhere );
		Console.WriteLine( $"  con área 13 (todas las áreas): {area13}" );

		// Suelo bajo el spawn con los COL de las instancias cercanas: lo que hará DropToFloor de Sandbox (traza hacia abajo).
		var cols = LoadCols( dir );
		var top = spawn.PosGta + new RwV3( 0, 0, 1f );
		float? best = null;
		string bestModel = null;
		var bestMat = -1;
		foreach ( var e in sel )
		{
			if ( e.Distance > 200f ) break;
			var mi = map.Instances[e.Instance];
			if ( !cols.TryGetValue( mi.Def.Model, out var col ) ) continue;
			var rot = WorldRules.EntityRotation( mi.Inst );
			var inv = new GtaQuat( -rot.X, -rot.Y, -rot.Z, rot.W );
			var o = Rotate( inv, top - mi.Inst.Pos );
			var d = Rotate( inv, new RwV3( 0, 0, -1 ) );
			if ( RayCol( col, o, d, out var t, out var mat ) && (best == null || t < best) ) { best = t; bestModel = mi.Def.Model; bestMat = mat; }
		}
		if ( best == null ) Console.WriteLine( "  suelo bajo el spawn: NINGUNO (el jugador caería)" );
		else Console.WriteLine( $"  suelo bajo el spawn: z = {top.Z - best.Value:0.000} m ({best.Value:0.00} m bajo el punto+1 m), modelo {bestModel}, material {bestMat}" );
		return best == null ? 1 : 0;
	}

	static Dictionary<string, ColModel> LoadCols( string dir )
	{
		var cols = new Dictionary<string, ColModel>( StringComparer.OrdinalIgnoreCase );
		using var img = new ImgArchive( File.OpenRead( Path.Combine( dir, "models", "gta3.img" ) ) );
		foreach ( var e in img.Entries )
			if ( e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) )
				foreach ( var m in ColFile.Parse( img.Read( e.Name ) ) ) cols.TryAdd( m.Name, m );
		return cols;
	}

	/// <summary>v' = q v q*.</summary>
	static RwV3 Rotate( GtaQuat q, RwV3 v )
	{
		var u = new RwV3( q.X, q.Y, q.Z );
		var t = RwV3.Cross( u, v ) * 2f;
		return v + t * q.W + RwV3.Cross( u, t );
	}

	/// <summary>Primer impacto de un rayo (espacio local del COL) contra triángulos (por los dos lados), cajas y esferas.</summary>
	static bool RayCol( ColModel col, RwV3 o, RwV3 d, out float best, out int mat )
	{
		best = float.MaxValue; mat = -1;
		foreach ( var tri in col.Triangles )
		{
			var a = col.Vertices[tri.A]; var b = col.Vertices[tri.B]; var c = col.Vertices[tri.C];
			var e1 = b - a; var e2 = c - a;
			var p = RwV3.Cross( d, e2 );
			var det = RwV3.Dot( e1, p );
			if ( MathF.Abs( det ) < 1e-9f ) continue;
			var inv = 1f / det;
			var s = o - a;
			var u = RwV3.Dot( s, p ) * inv;
			if ( u < 0 || u > 1 ) continue;
			var q = RwV3.Cross( s, e1 );
			var v = RwV3.Dot( d, q ) * inv;
			if ( v < 0 || u + v > 1 ) continue;
			var t = RwV3.Dot( e2, q ) * inv;
			if ( t > 0 && t < best ) { best = t; mat = tri.Material; }
		}
		foreach ( var box in col.Boxes )
		{
			float t0 = 0, t1 = float.MaxValue;
			var ok = true;
			for ( var k = 0; k < 3 && ok; k++ )
			{
				float oo = k == 0 ? o.X : k == 1 ? o.Y : o.Z, dd = k == 0 ? d.X : k == 1 ? d.Y : d.Z;
				float mn = k == 0 ? box.Min.X : k == 1 ? box.Min.Y : box.Min.Z, mx = k == 0 ? box.Max.X : k == 1 ? box.Max.Y : box.Max.Z;
				if ( MathF.Abs( dd ) < 1e-9f ) { if ( oo < mn || oo > mx ) ok = false; continue; }
				var ta = (mn - oo) / dd; var tb = (mx - oo) / dd;
				if ( ta > tb ) (ta, tb) = (tb, ta);
				t0 = MathF.Max( t0, ta ); t1 = MathF.Min( t1, tb );
				if ( t0 > t1 ) ok = false;
			}
			if ( ok && t0 > 0 && t0 < best ) { best = t0; mat = box.Surface.Material; }
		}
		foreach ( var sp in col.Spheres )
		{
			var m = o - sp.Center;
			var bq = RwV3.Dot( m, d );
			var cq = RwV3.Dot( m, m ) - sp.Radius * sp.Radius;
			var disc = bq * bq - cq;
			if ( disc < 0 ) continue;
			var t = -bq - MathF.Sqrt( disc );
			if ( t > 0 && t < best ) { best = t; mat = sp.Surface.Material; }
		}
		return mat >= 0;
	}
}
