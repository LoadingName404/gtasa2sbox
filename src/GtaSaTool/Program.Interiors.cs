using System.Diagnostics;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

/// <summary>
/// enex-census (tarea 02j): las entradas/salidas de los IPL (<see cref="EntryExitTable"/>) y las instancias de interior por área:
/// pares enlazados, destinos sin objetos, marcadores por área y lo que cuesta armar el <see cref="WorldLayout"/> de un interior.
/// </summary>
static class InteriorCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	public static int Census( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var list = a.Contains( "--lista" );
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		var table = new EntryExitTable( map );
		var all = table.All;
		Console.WriteLine( $"enex: {all.Count} en {map.Ipls.Count( l => l.Ipl.EntryExits.Count > 0 )} IPL; {all.Count( e => e.Link != null )} enlazadas, {table.OpenedBurglary} con BurglaryAccess (abiertas aquí)" );

		var flags = new SortedDictionary<string, int>();
		foreach ( var e in all )
			foreach ( var f in Enum.GetValues<EntryExit.Flag>() )
				if ( e.Has( f ) ) flags[f.ToString()] = flags.GetValueOrDefault( f.ToString() ) + 1;
		Console.WriteLine( "  banderas: " + string.Join( ", ", flags.Select( kv => $"{kv.Key} {kv.Value}" ) ) );
		Console.WriteLine( $"  con ángulo ≠ 0: {all.Count( e => e.EntranceAngleRad != 0f )}; con SkyColor: {all.Count( e => e.SkyColor != 0 )}; horario ≠ 0–24: {all.Count( e => !(e.TimeOn == 0 && e.TimeOff == 24) )}");

		// Instancias por área de interior (el byte bajo de InstanceType).
		var perArea = new SortedDictionary<int, int>();
		var modelsPerArea = new SortedDictionary<int, HashSet<string>>();
		foreach ( var mi in map.Instances )
		{
			if ( mi.Def == null ) continue;
			var ar = mi.Inst.Interior;
			perArea[ar] = perArea.GetValueOrDefault( ar ) + 1;
			if ( !modelsPerArea.TryGetValue( ar, out var s ) ) modelsPerArea[ar] = s = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			s.Add( mi.Def.Model );
		}
		Console.WriteLine( $"áreas con instancias: {perArea.Count}: " + string.Join( ", ", perArea.Select( kv => $"{kv.Key}:{kv.Value}" ) ) );

		// Destinos: área de llegada y si hay objetos en ella.
		var dest = new SortedDictionary<int, int>();
		var noObjects = new List<string>();
		foreach ( var e in all )
		{
			var d = EntryExitTable.Destination( e );
			dest[d.Area] = dest.GetValueOrDefault( d.Area ) + 1;
			if ( d.Area != WorldRules.AreaNormalWorld && !perArea.ContainsKey( d.Area ) ) noObjects.Add( e.Name );
		}
		Console.WriteLine( $"destinos por área: " + string.Join( ", ", dest.Select( kv => $"{kv.Key}:{kv.Value}" ) ) );
		Console.WriteLine( $"entradas cuyo destino es un interior sin objetos: {noObjects.Count} ({string.Join( " ", noObjects.Distinct().Take( 20 ) )})" );

		// ¿Las salidas caen cerca de objetos de su área? (distancia al más cercano)
		int far = 0, ok = 0;
		foreach ( var e in all )
		{
			var d = EntryExitTable.Destination( e );
			if ( d.Area == 0 ) continue;
			var best = float.MaxValue;
			foreach ( var mi in map.Instances )
			{
				if ( mi.Def == null || mi.Inst.Interior != d.Area ) continue;
				var dx = mi.Inst.Pos.X - d.ExitPos.X; var dy = mi.Inst.Pos.Y - d.ExitPos.Y; var dz = mi.Inst.Pos.Z - d.ExitPos.Z;
				best = MathF.Min( best, dx * dx + dy * dy + dz * dz );
			}
			if ( best < 30f * 30f ) ok++; else far++;
		}
		Console.WriteLine( $"salidas a interior a menos de 30 m de un objeto de su área: {ok}; más lejos o sin objetos: {far}" );

		// Pares: la salida del interior lleva de vuelta al exterior.
		int pairs = 0, pairsToWorld = 0;
		foreach ( var e in all.Where( x => x.Link != null ) ) { pairs++; if ( e.Link.Area == 0 || e.Area == 0 ) pairsToWorld++; }
		Console.WriteLine( $"mitades enlazadas: {pairs}, con una de las dos en el mundo abierto: {pairsToWorld}" );

		if ( list )
			foreach ( var e in all )
				Console.WriteLine( $"{e.Index,4} {e.Name,-8} área {e.Area,2} enlace {(e.Link != null ? e.Link.Index.ToString() : "-"),4} flags {(int)e.Flags,5:X4} centro {e.Center} salida {e.ExitPos} rumbo {e.ExitAngleDeg:0} cielo {e.SkyColor} horas {e.TimeOn}-{e.TimeOff}" );

		// Costo de armar el layout de un interior (lo que hará el streamer al entrar).
		var sw = Stopwatch.StartNew();
		var world = new WorldLayout( map, WorldRules.AreaNormalWorld, null );
		Console.WriteLine( $"WorldLayout área 0: {sw.ElapsedMilliseconds} ms, {world.Count( true )} instancias" );
		foreach ( var ar in perArea.Keys.Where( k => k != 0 && k != WorldRules.AreaEverywhere ).Take( 3 ) )
		{
			sw.Restart();
			var l = new WorldLayout( map, ar, null );
			Console.WriteLine( $"WorldLayout área {ar}: {sw.ElapsedMilliseconds} ms, {l.Count( true )} instancias" );
		}
		return 0;
	}

	static int Count( this WorldLayout w, bool included )
	{
		var n = 0;
		for ( var i = 0; i < w.Count; i++ ) if ( w.Included[i] == included ) n++;
		return n;
	}
}
