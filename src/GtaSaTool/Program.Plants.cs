using System.Diagnostics;
using System.Globalization;
using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;
using GtaSa.Formats.Map;
using GtaSa.Formats.Plants;
using GtaSa.Formats.World;

/// <summary>
/// plants-census (tarea 02l): lee <c>plants.dat</c> y <c>procobj.dat</c> con la biblioteca, los cruza con <c>surfinfo.dat</c> y el IDE y simula
/// el campo de plantas (<see cref="PlantField"/>) alrededor de un punto con los COL reales del mapa.
/// </summary>
static class PlantCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>plants-census [carpeta] [--pos x,y,z] [--lista]</summary>
	public static int Census( string[] a )
	{
		var dir = DefaultGameDir;
		var list = false;
		var pos = new RwV3( 2495f, -1667f, 13f ); // Grove Street
		for ( var i = 0; i < a.Length; i++ )
		{
			if ( a[i] == "--lista" ) list = true;
			else if ( a[i] == "--pos" )
			{
				var p = a[++i].Split( ',' ).Select( s => float.Parse( s, CultureInfo.InvariantCulture ) ).ToArray();
				pos = new RwV3( p[0], p[1], p.Length > 2 ? p[2] : 0f );
			}
			else if ( !a[i].StartsWith( "--" ) ) dir = a[i];
		}

		var table = SurfaceTable.Parse( File.ReadAllBytes( Path.Combine( dir, "data", "surfinfo.dat" ) ) );
		var plants = PlantsFile.Parse( File.ReadAllBytes( Path.Combine( dir, "data", "plants.dat" ) ) );
		var procobj = ProcObjFile.Parse( File.ReadAllBytes( Path.Combine( dir, "data", "procobj.dat" ) ) );

		Console.WriteLine( $"plants.dat: {plants.Rows} filas, {plants.Surfaces.Count} superficies (máx. {PlantsFile.MaxSurfaces})" );
		Console.WriteLine( "  ranuras: " + string.Join( ", ", plants.Surfaces.GroupBy( s => s.SlotId ).OrderBy( g => g.Key ).Select( g => $"{g.Key}: {g.Count()}" ) ) );
		var defs = plants.Surfaces.SelectMany( s => s.Plants.Select( ( p, k ) => (S: s, K: k, P: p) ) ).Where( x => x.P.ModelId != PlantData.NoModel ).ToList();
		Console.WriteLine( $"  definiciones: {defs.Count}; modelos {string.Join( ",", defs.GroupBy( x => x.P.ModelId ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}; texturas {string.Join( ",", defs.GroupBy( x => x.P.UvOffset ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  densidad total por m² (suma de definiciones): {defs.Sum( x => x.P.Density ):0.00}; con viento ≠ 0: {defs.Count( x => x.P.WindScale != 0 )}" );

		var friendly = Enumerable.Range( 0, SurfaceTable.Count ).Where( id => table.Get( id ).ProcPlant ).ToList();
		var withoutRow = friendly.Where( id => plants.Get( id ) == null ).Select( id => SurfaceTable.Names[id] ).ToList();
		var withoutFlag = plants.Surfaces.Where( s => !table.Get( s.SurfaceId ).ProcPlant ).Select( s => SurfaceTable.Names[s.SurfaceId] ).ToList();
		Console.WriteLine( $"surfinfo.dat: {friendly.Count} superficies con ProcPlant; sin fila en plants.dat: {withoutRow.Count} [{string.Join( ", ", withoutRow )}]; con fila pero sin ProcPlant: {withoutFlag.Count} [{string.Join( ", ", withoutFlag )}]" );

		Console.WriteLine( $"procobj.dat: {procobj.Defs.Count} filas, {procobj.Defs.Select( d => d.SurfaceId ).Distinct().Count()} superficies, {procobj.Defs.Select( d => d.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).Count()} modelos; en rejilla: {procobj.Defs.Count( d => d.UseGrid )}; alineados: {procobj.Defs.Count( d => d.Align )}" );
		var unknownSurf = procobj.Defs.Where( d => d.SurfaceId == 0 ).Select( d => d.SurfaceName ).Distinct().ToList();
		var noObjFlag = procobj.Defs.Where( d => !table.Get( d.SurfaceId ).ProcObj ).Select( d => d.SurfaceName ).Distinct().ToList();
		Console.WriteLine( $"  superficies desconocidas (DEFAULT): {unknownSurf.Count} [{string.Join( ", ", unknownSurf )}]; sin ProcObj en surfinfo: {noObjFlag.Count} [{string.Join( ", ", noObjFlag )}]" );

		var sw = Stopwatch.StartNew();
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		var byName = map.Objects.Values.GroupBy( o => o.Model.ToLowerInvariant() ).ToDictionary( g => g.Key, g => g.Last().Id );
		var missing = procobj.Defs.Where( d => !byName.ContainsKey( d.Model.ToLowerInvariant() ) ).Select( d => d.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList();
		Console.WriteLine( $"  modelos de procobj.dat que no están en ningún IDE: {missing.Count} [{string.Join( ", ", missing )}]  (mapa leído en {sw.ElapsedMilliseconds} ms)" );
		var needSurfaces = procobj.Defs.Select( d => d.SurfaceId ).Distinct().Count();
		Console.WriteLine( $"  superficies de procobj con plantas a la vez: {procobj.Defs.Select( d => d.SurfaceId ).Distinct().Count( id => plants.Get( id ) != null )} de {needSurfaces}" );

		// Simulación: los COL del mapa alrededor de pos.
		sw.Restart();
		var cols = new Dictionary<string, ColModel>( StringComparer.OrdinalIgnoreCase );
		using ( var img = new ImgArchive( File.OpenRead( Path.Combine( dir, "models", "gta3.img" ) ) ) )
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) )
					foreach ( var m in ColFile.Parse( img.Read( e.Name ) ) ) cols.TryAdd( m.Name, m );
		Console.WriteLine( $"COL leídos: {cols.Count} en {sw.ElapsedMilliseconds} ms" );

		sw.Restart();
		var sources = new List<PlantSource>();
		var friendlyModels = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		var considered = 0;
		for ( var i = 0; i < map.Instances.Count; i++ )
		{
			var mi = map.Instances[i];
			if ( mi.Def == null || mi.Def.Kind != IdeObjectKind.Object || !WorldRules.IsInArea( mi.Inst.Interior, WorldRules.AreaNormalWorld ) ) continue;
			if ( !cols.TryGetValue( mi.Def.Model, out var col ) ) continue;
			var dx = mi.Inst.Pos.X - pos.X; var dy = mi.Inst.Pos.Y - pos.Y;
			if ( dx * dx + dy * dy > 1500f * 1500f ) continue;
			considered++;
			var src = PlantField.BuildSource( i, col, table, mi.Inst.Pos, WorldRules.EntityRotation( mi.Inst ) );
			if ( src == null ) continue;
			friendlyModels.Add( mi.Def.Model );
			sources.Add( src );
		}
		Console.WriteLine( $"Alrededor de {pos} (1500 m): {considered} instancias con COL, {sources.Count} amigas de plantas ({friendlyModels.Count} modelos) en {sw.ElapsedMilliseconds} ms" );

		sw.Restart();
		var near = PlantField.NearSources( sources, pos );
		var tris = PlantField.Collect( near, pos, table, plants );
		var scratch = new List<PlantInstance>();
		var counts = new int[3];
		foreach ( var t in tris )
			if ( t.CreatesPlants )
				for ( var k = 0; k < 3; k++ )
				{
					if ( t.Prop.Plants[k].ModelId == PlantData.NoModel || t.Num( k ) == 0 ) continue;
					var before = scratch.Count;
					PlantScatter.Generate( t, k, pos, scratch );
					counts[k] += scratch.Count - before;
				}
		Console.WriteLine( $"Campo: {near.Count} entidades cercanas (≤40), {tris.Count} triángulos (≤256; {tris.Count( t => t.CreatesPlants )} con plantas, {tris.Count( t => t.CreatesObjects )} con objetos); " +
			$"{scratch.Count} plantas (def. 0/1/2: {counts[0]}/{counts[1]}/{counts[2]}) en {sw.ElapsedMilliseconds} ms" );
		foreach ( var t in tris.Take( 5 ) )
			Console.WriteLine( $"    triángulo cercano: centro {t.Center} {SurfaceTable.Names[t.SurfaceId]} área {PlantScatter.Area( t.V1, t.V2, t.V3 ):0.0} m² plantas {t.Num0}/{t.Num1}/{t.Num2} luz día {t.Light & 15} noche {t.Light >> 4}" );
		var bySurface = tris.GroupBy( t => SurfaceTable.Names[t.SurfaceId] ).OrderByDescending( g => g.Count() ).Take( 8 );
		Console.WriteLine( "  superficies: " + string.Join( ", ", bySurface.Select( g => $"{g.Key} ×{g.Count()}" ) ) );

		var placements = new List<ProcPlacement>();
		sw.Restart();
		foreach ( var t in tris )
		{
			if ( !t.CreatesObjects ) continue;
			foreach ( var d in procobj.Defs )
				if ( d.SurfaceId == t.SurfaceId && byName.TryGetValue( d.Model.ToLowerInvariant(), out var id ) )
					ProcObjects.Place( t, d, id, pos, placements );
		}
		Console.WriteLine( $"Objetos procedurales: {placements.Count} ({placements.Count( p => p.Aligned )} alineados) en {sw.ElapsedMilliseconds} ms; " +
			$"modelos: {string.Join( ", ", placements.GroupBy( p => p.Def.Model ).OrderByDescending( g => g.Count() ).Take( 6 ).Select( g => $"{g.Key} ×{g.Count()}" ) )}" );
		if ( list )
			foreach ( var p in placements.Take( 40 ) )
				Console.WriteLine( $"    {p.Def.Model,-22} {p.Pos} rot {p.Rotation:0.00} esc {p.ScaleXY:0.00}/{p.ScaleZ:0.00} z+{p.OffsetZ:0.00}{(p.Aligned ? " alineado" : "")}" );
		return 0;
	}
}
