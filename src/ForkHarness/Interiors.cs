// 03f (PR 8): las entradas/salidas (enex) y los interiores del fork contra los nuestros.
//   enex            compara EntryExitTable del fork (hecha con las secciones enex de MapSections, 03c) con la de gtasa2sbox
//                   (hecha con IplFile): campos, pares, horarios, IsInArea, Bounds, marcadores por área, Destination/Use
//   enex-census     la salida de GtaSaTool enex-census con el fork (tabla, instancias por área, destinos, WorldLayout por área)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	/// <summary>Las enex de los IPL de texto en el orden del .dat, como las reúne GTAMount.EntryExits del fork.</summary>
	static List<Fork.EntryExitPlacement> ForkEntryExits( ForkMap fm )
	{
		var list = new List<Fork.EntryExitPlacement>();
		foreach ( var ipl in fm.Map.Ipls.Where( p => !p.IsStream ) )
		{
			if ( fm.IplBytes.TryGetValue( (ipl.Name.ToLowerInvariant(), false), out var bytes ) )
				list.AddRange( Fork.MapSections.Read( new MemoryStream( bytes, false ) ).EntryExits );
		}

		return list;
	}

	static Ours.Dff.RwV3 R( Vector3 v ) => new( v.x, v.y, v.z );

	static void Enex()
	{
		var t = new Tally();
		using var files = new DiskFiles();
		var oursMap = Ours.Map.MapData.Load( files );
		var fm = new ForkMap();
		var placements = ForkEntryExits( fm );
		var ours = new Ours.World.EntryExitTable( oursMap );
		var fork = new Fork.EntryExitTable( placements );

		t.Add( ours.All.Count == fork.All.Count ? "enex: mismo número" : "enex: distinto número", ours.All.Count == fork.All.Count ? null : $"{ours.All.Count} vs {fork.All.Count}" );
		t.Add( "enex (fork)", null, fork.All.Count );
		t.Add( ours.OpenedBurglary == fork.OpenedBurglary ? "BurglaryAccess abiertas: igual" : "BurglaryAccess abiertas: distinto", ours.OpenedBurglary == fork.OpenedBurglary ? null : $"{ours.OpenedBurglary} vs {fork.OpenedBurglary}" );

		var rng = new Random( 11 );
		var n = Math.Min( ours.All.Count, fork.All.Count );
		for ( var i = 0; i < n; i++ )
		{
			var a = ours.All[i];
			var b = fork.All[i];
			var same = a.Index == b.Index && a.Name == b.Name && a.Left == b.Left && a.Bottom == b.Bottom && a.Right == b.Right && a.Top == b.Top
				&& a.EntranceZ == b.EntranceZ && a.EntranceAngleRad == b.EntranceAngleRad && a.ExitPos.X == b.ExitPos.x && a.ExitPos.Y == b.ExitPos.y && a.ExitPos.Z == b.ExitPos.z
				&& a.ExitAngleDeg == b.ExitAngleDeg && (int)a.Flags == (int)b.Flags && a.Area == b.Area && a.SkyColor == b.SkyColor && a.NumPeds == b.NumPeds
				&& a.TimeOn == b.TimeOn && a.TimeOff == b.TimeOff && a.Enabled == b.Enabled;
			t.Add( same ? "enex: campos iguales" : "enex: campos distintos", same ? null : $"{i} {a.Name}" );
			var link = a.Link?.Index == b.Link?.Index;
			t.Add( link ? "enex: enlace igual" : "enex: enlace distinto", link ? null : $"{i} {a.Name}" );

			var c = a.Center;
			t.Add( c.X == b.Center.x && c.Y == b.Center.y && c.Z == b.Center.z ? "Center igual" : "Center distinto", null );
			a.Bounds( out var ax0, out var ay0, out var ax1, out var ay1 );
			b.Bounds( out var bx0, out var by0, out var bx1, out var by1 );
			t.Add( ax0 == bx0 && ay0 == by0 && ax1 == bx1 && ay1 == by1 ? "Bounds igual" : "Bounds distinto", ax0 == bx0 && ay0 == by0 && ax1 == bx1 && ay1 == by1 ? null : $"{i} {a.Name}" );

			var hours = true;
			for ( var h = 0; h < 24; h++ ) hours &= a.IsOpenAt( h ) == b.IsOpenAt( h );
			t.Add( hours ? "IsOpenAt (24 horas) igual" : "IsOpenAt distinto", hours ? null : $"{i} {a.Name}" );

			// IsInArea: el centro, las esquinas, fuera, con z a distintas alturas y puntos al azar cerca
			var inside = true;
			var pts = new List<(float, float, float)>();
			for ( var k = 0; k < 40; k++ )
			{
				var rx = (float)(rng.NextDouble() * 2 - 1) * (b.Right - b.Left + 2f);
				var ry = (float)(rng.NextDouble() * 2 - 1) * (b.Top - b.Bottom + 2f);
				var rz = (float)(rng.NextDouble() * 4 - 2);
				pts.Add( (c.X + rx, c.Y + ry, c.Z + rz) );
			}
			pts.Add( (c.X, c.Y, c.Z) );
			pts.Add( (c.X, c.Y, c.Z + 0.99f) );
			pts.Add( (c.X, c.Y, c.Z + 1.01f) );
			foreach ( var (x, y, z) in pts )
			{
				var pa = new Ours.Dff.RwV3( x, y, z );
				var pb = new Vector3( x, y, z );
				inside &= a.IsInArea( pa ) == b.IsInArea( pb ) && a.Distance2D( pa ) == b.Distance2D( pb );
				t.Add( "IsInArea evaluados", null, 1 );
			}
			t.Add( inside ? "IsInArea / Distance2D igual" : "IsInArea / Distance2D distinto", inside ? null : $"{i} {a.Name}" );

			foreach ( var area in new[] { 0, 1, 2, 3, 5, 18 } )
			{
				var same2 = Ours.World.EntryExitTable.ShowsMarker( a, area ) == Fork.EntryExitTable.ShowsMarker( b, area );
				if ( !same2 ) t.Add( "ShowsMarker distinto", $"{i} {a.Name} área {area}" );
			}
		}

		// At(): el punto sobre cada centro devuelve las mismas entradas
		var atSame = true;
		foreach ( var a in ours.All )
		{
			var ra = ours.At( a.Center ).Select( e => e.Index ).ToList();
			var rb = fork.At( new Vector3( a.Center.X, a.Center.Y, a.Center.Z ) ).Select( e => e.Index ).ToList();
			if ( !ra.SequenceEqual( rb ) ) { atSame = false; t.Add( "At() distinto", a.Name ); }
		}
		t.Add( atSame ? "At() sobre cada centro: igual" : "At(): distinto", null );

		// Destination y Use: una secuencia de usos (el destino recuerda por cuál se entró) igual en las dos
		var seqSame = true;
		for ( var i = 0; i < n; i++ )
		{
			var a = ours.All[i];
			var b = fork.All[i];
			var da = Ours.World.EntryExitTable.Destination( a );
			var db = Fork.EntryExitTable.Destination( b );
			seqSame &= da.Index == db.Index;
		}
		var used = Enumerable.Range( 0, n ).Where( i => ours.All[i].Link != null ).ToList();
		for ( var k = 0; k < 2000 && used.Count > 0; k++ )
		{
			var i = used[rng.Next( used.Count )];
			var da = Ours.World.EntryExitTable.Use( ours.All[i] );
			var db = Fork.EntryExitTable.Use( fork.All[i] );
			seqSame &= da.Index == db.Index && da.Link?.Index == db.Link?.Index;
		}
		t.Add( seqSame ? "Destination / Use (2 000 usos al azar): igual" : "Destination / Use: distinto", null );
		t.Print();
	}

	static int EnexCensus( string[] a )
	{
		var list = a.Contains( "--lista" );
		var fm = new ForkMap();
		var placements = ForkEntryExits( fm );
		var table = new Fork.EntryExitTable( placements );
		var all = table.All;
		Console.WriteLine( $"enex: {all.Count} en {fm.Map.Ipls.Count( l => !l.IsStream )} IPL de texto; {all.Count( e => e.Link != null )} enlazadas, {table.OpenedBurglary} con BurglaryAccess (abiertas aquí) (tabla del fork)" );

		var flags = new SortedDictionary<string, int>();
		foreach ( var e in all )
			foreach ( var f in Enum.GetValues<Fork.EntryExit.Flag>() )
				if ( e.Has( f ) ) flags[f.ToString()] = flags.GetValueOrDefault( f.ToString() ) + 1;
		Console.WriteLine( "  banderas: " + string.Join( ", ", flags.Select( kv => $"{kv.Key} {kv.Value}" ) ) );
		Console.WriteLine( $"  con ángulo ≠ 0: {all.Count( e => e.EntranceAngleRad != 0f )}; con SkyColor: {all.Count( e => e.SkyColor != 0 )}; horario ≠ 0–24: {all.Count( e => !(e.TimeOn == 0 && e.TimeOff == 24) )}" );

		var perArea = new SortedDictionary<int, int>();
		var instances = fm.Map.Instances;
		for ( var i = 0; i < instances.Count; i++ )
		{
			if ( !fm.Definitions.ContainsKey( instances[i].Id ) ) continue;
			var ar = instances[i].Area;
			perArea[ar] = perArea.GetValueOrDefault( ar ) + 1;
		}
		Console.WriteLine( $"áreas con instancias: {perArea.Count}: " + string.Join( ", ", perArea.Select( kv => $"{kv.Key}:{kv.Value}" ) ) );

		var dest = new SortedDictionary<int, int>();
		var noObjects = new List<string>();
		foreach ( var e in all )
		{
			var d = Fork.EntryExitTable.Destination( e );
			dest[d.Area] = dest.GetValueOrDefault( d.Area ) + 1;
			if ( d.Area != Fork.WorldRules.AreaNormalWorld && !perArea.ContainsKey( d.Area ) ) noObjects.Add( e.Name );
		}
		Console.WriteLine( "destinos por área: " + string.Join( ", ", dest.Select( kv => $"{kv.Key}:{kv.Value}" ) ) );
		Console.WriteLine( $"entradas cuyo destino es un interior sin objetos: {noObjects.Count} ({string.Join( " ", noObjects.Distinct().Take( 20 ) )})" );

		int far = 0, ok = 0;
		foreach ( var e in all )
		{
			var d = Fork.EntryExitTable.Destination( e );
			if ( d.Area == 0 ) continue;
			var best = float.MaxValue;
			for ( var i = 0; i < instances.Count; i++ )
			{
				if ( !fm.Definitions.ContainsKey( instances[i].Id ) || instances[i].Area != d.Area ) continue;
				var p = instances[i].Position - d.ExitPos;
				best = MathF.Min( best, p.x * p.x + p.y * p.y + p.z * p.z );
			}
			if ( best < 30f * 30f ) ok++; else far++;
		}
		Console.WriteLine( $"salidas a interior a menos de 30 m de un objeto de su área: {ok}; más lejos o sin objetos: {far}" );

		int pairs = 0, pairsToWorld = 0;
		foreach ( var e in all.Where( x => x.Link != null ) ) { pairs++; if ( e.Link.Area == 0 || e.Area == 0 ) pairsToWorld++; }
		Console.WriteLine( $"mitades enlazadas: {pairs}, con una de las dos en el mundo abierto: {pairsToWorld}" );

		if ( list )
			foreach ( var e in all )
				Console.WriteLine( $"{e.Index,4} {e.Name,-8} área {e.Area,2} enlace {(e.Link != null ? e.Link.Index.ToString() : "-"),4} flags {(int)e.Flags,5:X4} centro {e.Center} salida {e.ExitPos} rumbo {e.ExitAngleDeg:0} cielo {e.SkyColor} horas {e.TimeOn}-{e.TimeOff}" );

		// El diseño del mundo de cada área (lo que arma el streamer al entrar)
		var map = new Fork.WorldMap( fm.Map, fm.Definitions.GetValueOrDefault );
		var sw = Stopwatch.StartNew();
		var rules = new Fork.SanAndreasLodRules();
		var world = new Fork.WorldLayout( map, Fork.WorldRules.AreaNormalWorld, _ => null, rules );
		Console.WriteLine( $"WorldLayout área 0: {sw.ElapsedMilliseconds} ms, {Enumerable.Range( 0, world.Count ).Count( i => world.Included[i] )} instancias" );
		foreach ( var ar in perArea.Keys.Where( k => k != 0 && k != Fork.WorldRules.AreaEverywhere ).Take( 3 ) )
		{
			sw.Restart();
			var l = new Fork.WorldLayout( map, ar, _ => null, rules );
			Console.WriteLine( $"WorldLayout área {ar}: {sw.ElapsedMilliseconds} ms, {Enumerable.Range( 0, l.Count ).Count( i => l.Included[i] )} instancias" );
		}
		return 0;
	}
}
