// 03f (PR 9): el campo de plantas y los objetos procedurales del fork contra los nuestros.
//   plants-port     compara PlantField / PlantScatter / ProcObjects del fork (Game/Plants) con los de gtasa2sbox sobre los COL e instancias
//                   reales, desde varias posiciones de cámara: fuentes, entidades cercanas, triángulos, plantas, objetos, viento
//   plants-census   la salida de GtaSaTool plants-census con el fork

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	static readonly (string Name, float X, float Y, float Z)[] PlantSpots =
	{
		("Grove Street", 2495f, -1667f, 13f), ("Downtown LS", 1480f, -1700f, 20f), ("Mount Chiliad", -2350f, -1500f, 450f),
		("Bone County", -400f, 2200f, 40f), ("Palomino Creek", 2300f, 100f, 28f), ("Las Venturas", 2040f, 1280f, 14f),
		("Flint County", -1000f, -1100f, 60f), ("San Fierro", -2000f, 300f, 35f), ("Red County", 600f, -500f, 25f),
	};

	static bool Close( float a, float b, float tol = 1e-3f ) => MathF.Abs( a - b ) <= tol * MathF.Max( 1f, MathF.Max( MathF.Abs( a ), MathF.Abs( b ) ) );
	static bool Close3( Ours.Dff.RwV3 a, Vector3 b ) => Close( a.X, b.x ) && Close( a.Y, b.y ) && Close( a.Z, b.z );

	sealed class PlantWorld
	{
		public ForkMap Fork;
		public Ours.Map.MapData OursMap;
		public Ours.Data.SurfaceTable OursTable;
		public Fork.SurfaceTable ForkTable;
		public Ours.Plants.PlantsFile OursPlants;
		public Fork.PlantsData ForkPlants;
		public Ours.Plants.ProcObjFile OursProc;
		public Fork.ProcObjectData ForkProc;
		public Dictionary<string, Ours.Col.ColModel> OursCols = new( StringComparer.OrdinalIgnoreCase );
		public Dictionary<string, Fork.ColModel> ForkCols = new( StringComparer.OrdinalIgnoreCase );
	}

	static PlantWorld LoadPlantWorld()
	{
		var w = new PlantWorld();
		using var files = new DiskFiles();
		w.OursMap = Ours.Map.MapData.Load( files );
		w.Fork = new ForkMap();
		byte[] B( string r ) => File.ReadAllBytes( Path.Combine( Dir, r ) );
		var info = B( "data/surfinfo.dat" );
		w.OursTable = Ours.Data.SurfaceTable.Parse( info, null, null );
		w.ForkTable = Fork.SurfaceTable.Read( new MemoryStream( info ), null, null );
		var pb = B( "data/plants.dat" );
		w.OursPlants = Ours.Plants.PlantsFile.Parse( pb );
		w.ForkPlants = Fork.PlantsData.Read( new MemoryStream( pb ) );
		var ob = B( "data/procobj.dat" );
		w.OursProc = Ours.Plants.ProcObjFile.Parse( ob );
		w.ForkProc = Fork.ProcObjectData.Read( new MemoryStream( ob ) );
		foreach ( var (_, data) in All( ".col" ).Where( e => e.Label.StartsWith( "models/gta3.img" ) ) )
		{
			foreach ( var m in Ours.Col.ColFile.Parse( data ) ) w.OursCols.TryAdd( m.Name, m );
			foreach ( var m in Fork.ColFile.Read( new MemoryStream( data, false ) ) ) w.ForkCols.TryAdd( m.ModelName, m );
		}
		return w;
	}

	static void PlantsPort()
	{
		var t = new Tally();
		var w = LoadPlantWorld();
		var instances = w.Fork.Map.Instances;
		var forkMap = new Fork.WorldMap( w.Fork.Map, w.Fork.Definitions.GetValueOrDefault );
		t.Add( "COL leídos (nuestro / fork)", null, w.OursCols.Count );
		t.Add( w.OursCols.Count == w.ForkCols.Count ? "COL de gta3.img: mismo número" : "COL: distinto número", w.OursCols.Count == w.ForkCols.Count ? null : $"{w.OursCols.Count} vs {w.ForkCols.Count}" );

		// IsPlantFriendly por modelo
		var friendlyOurs = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		var friendlyFork = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var (name, m) in w.OursCols ) if ( Ours.Plants.PlantField.IsPlantFriendly( w.OursTable, m.Triangles.Select( x => x.Material ) ) ) friendlyOurs.Add( name );
		foreach ( var (name, m) in w.ForkCols ) if ( Fork.PlantField.IsPlantFriendly( w.ForkTable, m.MeshFaces.Select( x => x.Surface.Material ) ) ) friendlyFork.Add( name );
		t.Add( friendlyOurs.SetEquals( friendlyFork ) ? "IsPlantFriendly: mismos modelos" : "IsPlantFriendly: modelos distintos", friendlyOurs.SetEquals( friendlyFork ) ? null : $"{friendlyOurs.Count} vs {friendlyFork.Count}" );
		t.Add( "modelos amigos de plantas", null, friendlyFork.Count );

		var rotsOk = true;
		var procA = new List<Ours.Plants.ProcPlacement>();
		var procB = new List<Fork.ProcPlacement>();
		var scratchA = new List<Ours.Plants.PlantInstance>();
		var scratchB = new List<Fork.PlantInstance>();

		foreach ( var (spot, x, y, z) in PlantSpots )
		{
			var camA = new Ours.Dff.RwV3( x, y, z );
			var camB = new Vector3( x, y, z );
			var srcA = new List<Ours.Plants.PlantSource>();
			var srcB = new List<Fork.PlantSource>();
			for ( var i = 0; i < instances.Count; i++ )
			{
				var mi = w.OursMap.Instances[i];
				var def = w.Fork.Definitions.GetValueOrDefault( instances[i].Id );
				if ( mi.Def == null || def == null || mi.Def.Kind != Ours.Map.IdeObjectKind.Object || def.Kind != Fork.ItemKind.Object ) continue;
				if ( !Fork.WorldRules.IsInArea( instances[i].Area, 0 ) ) continue;
				var dx = mi.Inst.Pos.X - x; var dy = mi.Inst.Pos.Y - y;
				if ( dx * dx + dy * dy > 1500f * 1500f ) continue;
				if ( !w.OursCols.TryGetValue( mi.Def.Model, out var ca ) || !w.ForkCols.TryGetValue( def.Model, out var cb ) ) continue;
				var sa = Ours.Plants.PlantField.BuildSource( i, ca, w.OursTable, mi.Inst.Pos, Ours.World.WorldRules.EntityRotation( mi.Inst ) );
				var sb = Fork.PlantField.BuildSource( i, cb, w.ForkTable, instances[i].Position, Fork.WorldRules.EntityRotation( instances[i] ) );
				if ( (sa == null) != (sb == null) ) { t.Add( "BuildSource: uno es null y el otro no", $"{spot} {mi.Def.Model}" ); continue; }
				if ( sa == null ) continue;
				var same = sa.TriangleCount == sb.TriangleCount && sa.Vertices.Length == sb.Vertices.Length && sa.Indices.SequenceEqual( sb.Indices ) && sa.Material.SequenceEqual( sb.Material )
					&& sa.Light.SequenceEqual( sb.Light ) && Close3( sa.Center, sb.Center ) && Close( sa.Radius, sb.Radius );
				for ( var k = 0; same && k < sa.Vertices.Length; k++ ) same &= Close3( sa.Vertices[k], sb.Vertices[k] );
				t.Add( same ? "BuildSource: igual (triángulos, índices, materiales, luz, centro, radio, vértices)" : "BuildSource: distinto", same ? null : $"{spot} {mi.Def.Model} #{i}" );
				srcA.Add( sa );
				srcB.Add( sb );
			}
			t.Add( $"fuentes en {spot}", null, srcB.Count );

			var nearA = Ours.Plants.PlantField.NearSources( srcA, camA );
			var nearB = Fork.PlantField.NearSources( srcB, camB );
			var nearSame = nearA.Select( s => s.Key ).SequenceEqual( nearB.Select( s => s.Key ) );
			t.Add( nearSame ? "NearSources: mismas entidades en el mismo orden" : "NearSources: distintas", nearSame ? null : spot );

			var trisA = Ours.Plants.PlantField.Collect( nearA, camA, w.OursTable, w.OursPlants );
			var trisB = Fork.PlantField.Collect( nearB, camB, w.ForkTable, w.ForkPlants );
			var trisSame = trisA.Count == trisB.Count;
			t.Add( trisSame ? "Collect: mismo número de triángulos" : "Collect: distinto número", trisSame ? null : $"{spot}: {trisA.Count} vs {trisB.Count}" );
			t.Add( $"triángulos en {spot}", null, trisB.Count );
			var n = Math.Min( trisA.Count, trisB.Count );
			for ( var i = 0; i < n; i++ )
			{
				var a = trisA[i]; var b = trisB[i];
				var same = a.SourceKey == b.SourceKey && a.Index == b.Index && a.SurfaceId == b.SurfaceId && a.Light == b.Light && a.CreatesPlants == b.CreatesPlants && a.CreatesObjects == b.CreatesObjects
					&& a.Num0 == b.Num0 && a.Num1 == b.Num1 && a.Num2 == b.Num2 && Close3( a.V1, b.V1 ) && Close3( a.V2, b.V2 ) && Close3( a.V3, b.V3 ) && Close3( a.Center, b.Center ) && Close( a.SphereRadius, b.SphereRadius );
				t.Add( same ? "triángulo: igual" : "triángulo: distinto", same ? null : $"{spot} #{i}" );
				if ( !same ) continue;

				// plantas
				if ( a.CreatesPlants && a.Prop != null )
					for ( var k = 0; k < 3; k++ )
					{
						if ( a.Prop.Plants[k].ModelId == Ours.Plants.PlantData.NoModel || a.Num( k ) == 0 ) continue;
						scratchA.Clear(); scratchB.Clear();
						Ours.Plants.PlantScatter.Generate( a, k, camA, scratchA );
						Fork.PlantScatter.Generate( b, k, camB, scratchB );
						var ps = scratchA.Count == scratchB.Count;
						for ( var j = 0; ps && j < scratchA.Count; j++ )
							ps &= Close3( scratchA[j].Pos, scratchB[j].Pos ) && Close( scratchA[j].ScaleXY, scratchB[j].ScaleXY ) && Close( scratchA[j].ScaleZ, scratchB[j].ScaleZ ) && Close( scratchA[j].WindFactor, scratchB[j].WindFactor );
						t.Add( ps ? "Generate: iguales" : "Generate: distintas", ps ? null : $"{spot} #{i} def {k}" );
						t.Add( "plantas generadas", null, scratchB.Count );
						foreach ( var dist in new[] { 10f, 45f, 62f, 79f, 95f } )
						{
							Ours.Plants.PlantScatter.BaseColor( a.Prop.Plants[k], dist, 60f, out var r1, out var g1, out var b1, out var a1 );
							Fork.PlantScatter.BaseColor( b.Prop.Plants[k], dist, 60f, out var r2, out var g2, out var b2, out var a2 );
							if ( (r1, g1, b1, a1) != (r2, g2, b2, a2) ) t.Add( "BaseColor distinto", $"{spot} #{i} def {k} dist {dist}" );
						}
					}

				// objetos
				if ( a.CreatesObjects )
				{
					procA.Clear(); procB.Clear();
					for ( var d = 0; d < w.OursProc.Defs.Count; d++ )
					{
						var da = w.OursProc.Defs[d]; var db = w.ForkProc.Definitions[d];
						if ( da.SurfaceId != a.SurfaceId ) continue;
						Ours.Plants.ProcObjects.Place( a, da, 1234 + d, camA, procA );
						Fork.ProcObjects.Place( b, db, 1234 + d, camB, procB );
					}
					var os = procA.Count == procB.Count;
					for ( var j = 0; os && j < procA.Count; j++ )
					{
						var p = procA[j]; var q = procB[j];
						os &= p.Def.Model == q.Def.Model && Close3( p.Pos, q.Pos ) && Close3( p.Normal, q.Normal ) && Close( p.Rotation, q.Rotation ) && Close( p.ScaleXY, q.ScaleXY )
							&& Close( p.ScaleZ, q.ScaleZ ) && Close( p.OffsetZ, q.OffsetZ ) && p.Aligned == q.Aligned;
					}
					t.Add( os ? "ProcObjects.Place: iguales" : "ProcObjects.Place: distintos", os ? null : $"{spot} #{i}" );
					t.Add( "objetos procedurales colocados", null, procB.Count );
				}
			}
		}

		// viento
		var windSame = true;
		var rng = new Random( 5 );
		for ( var k = 0; k < 20000; k++ )
		{
			var wind = k % 3 == 0 ? 0.1f : k % 3 == 1 ? 0.3f : 0.4f + (float)rng.NextDouble();
			var ms = (uint)rng.Next();
			var seed = (ushort)rng.Next( 0, 0x8000 );
			windSame &= Ours.Plants.PlantScatter.WindBending( wind, ms, seed ) == Fork.PlantScatter.WindBending( wind, ms, seed );
		}
		t.Add( windSame ? "WindBending (20 000 entradas): igual" : "WindBending: distinto", null );

		var rand = new Ours.Plants.MsvcRand( 77 );
		var rand2 = new Fork.MsvcRand( 77 );
		var randSame = true;
		for ( var k = 0; k < 100000; k++ ) randSame &= rand.Next() == rand2.Next();
		t.Add( randSame ? "MsvcRand (100 000): igual" : "MsvcRand: distinto", null );
		t.Add( rotsOk ? "ok" : "no", null );
		t.Print();
	}

	static int PlantsCensus( string[] a )
	{
		var w = LoadPlantWorld();
		var instances = w.Fork.Map.Instances;
		var table = w.ForkTable;
		var plants = w.ForkPlants;
		var procobj = w.ForkProc;
		var pos = new Vector3( 2495f, -1667f, 13f );
		var list = a.Contains( "--lista" );
		var pi = Array.IndexOf( a, "--pos" );
		if ( pi >= 0 )
		{
			var p = a[pi + 1].Split( ',' ).Select( s => float.Parse( s, CultureInfo.InvariantCulture ) ).ToArray();
			pos = new Vector3( p[0], p[1], p.Length > 2 ? p[2] : 0f );
		}

		Console.WriteLine( $"plants.dat: {plants.Rows} filas, {plants.Surfaces.Count} superficies (máx. {Fork.PlantsData.MaxSurfaces}) (lector del fork)" );
		Console.WriteLine( "  ranuras: " + string.Join( ", ", plants.Surfaces.GroupBy( s => s.SlotId ).OrderBy( g => g.Key ).Select( g => $"{g.Key}: {g.Count()}" ) ) );
		var defs = plants.Surfaces.SelectMany( s => s.Plants.Select( ( p, k ) => (S: s, K: k, P: p) ) ).Where( x => x.P.ModelId != Fork.PlantDefinition.NoModel ).ToList();
		Console.WriteLine( $"  definiciones: {defs.Count}; modelos {string.Join( ",", defs.GroupBy( x => x.P.ModelId ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}; texturas {string.Join( ",", defs.GroupBy( x => x.P.UvOffset ).OrderBy( g => g.Key ).Select( g => $"{g.Key}×{g.Count()}" ) )}" );
		Console.WriteLine( $"  densidad total por m² (suma de definiciones): {defs.Sum( x => x.P.Density ):0.00}; con viento ≠ 0: {defs.Count( x => x.P.WindScale != 0 )}" );

		var friendly = Enumerable.Range( 0, Fork.SurfaceTable.Count ).Where( id => table.Get( id ).ProcPlant ).ToList();
		var withoutRow = friendly.Where( id => plants.Get( id ) == null ).Select( id => Fork.SurfaceTable.Names[id] ).ToList();
		var withoutFlag = plants.Surfaces.Where( s => !table.Get( s.SurfaceId ).ProcPlant ).Select( s => Fork.SurfaceTable.Names[s.SurfaceId] ).ToList();
		Console.WriteLine( $"surfinfo.dat: {friendly.Count} superficies con ProcPlant; sin fila en plants.dat: {withoutRow.Count} [{string.Join( ", ", withoutRow )}]; con fila pero sin ProcPlant: {withoutFlag.Count} [{string.Join( ", ", withoutFlag )}]" );

		Console.WriteLine( $"procobj.dat: {procobj.Definitions.Count} filas, {procobj.Definitions.Select( d => d.SurfaceId ).Distinct().Count()} superficies, {procobj.Definitions.Select( d => d.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).Count()} modelos; en rejilla: {procobj.Definitions.Count( d => d.UseGrid )}; alineados: {procobj.Definitions.Count( d => d.Align )}" );
		var unknownSurf = procobj.Definitions.Where( d => d.SurfaceId == 0 ).Select( d => d.SurfaceName ).Distinct().ToList();
		var noObjFlag = procobj.Definitions.Where( d => !table.Get( d.SurfaceId ).ProcObj ).Select( d => d.SurfaceName ).Distinct().ToList();
		Console.WriteLine( $"  superficies desconocidas (DEFAULT): {unknownSurf.Count} [{string.Join( ", ", unknownSurf )}]; sin ProcObj en surfinfo: {noObjFlag.Count} [{string.Join( ", ", noObjFlag )}]" );

		var byName = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		foreach ( var d in w.Fork.Definitions.Values ) byName[d.Model] = d.Id;
		var missing = procobj.Definitions.Where( d => !byName.ContainsKey( d.Model ) ).Select( d => d.Model ).Distinct( StringComparer.OrdinalIgnoreCase ).ToList();
		Console.WriteLine( $"  modelos de procobj.dat que no están en ningún IDE: {missing.Count} [{string.Join( ", ", missing )}]" );
		var needSurfaces = procobj.Definitions.Select( d => d.SurfaceId ).Distinct().Count();
		Console.WriteLine( $"  superficies de procobj con plantas a la vez: {procobj.Definitions.Select( d => d.SurfaceId ).Distinct().Count( id => plants.Get( id ) != null )} de {needSurfaces}" );

		Console.WriteLine( $"COL leídos: {w.ForkCols.Count}" );
		var sw = Stopwatch.StartNew();
		var sources = new List<Fork.PlantSource>();
		var friendlyModels = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		var considered = 0;
		for ( var i = 0; i < instances.Count; i++ )
		{
			var def = w.Fork.Definitions.GetValueOrDefault( instances[i].Id );
			if ( def == null || def.Kind != Fork.ItemKind.Object || !Fork.WorldRules.IsInArea( instances[i].Area, Fork.WorldRules.AreaNormalWorld ) ) continue;
			if ( !w.ForkCols.TryGetValue( def.Model, out var col ) ) continue;
			var dx = instances[i].Position.x - pos.x; var dy = instances[i].Position.y - pos.y;
			if ( dx * dx + dy * dy > 1500f * 1500f ) continue;
			considered++;
			var src = Fork.PlantField.BuildSource( i, col, table, instances[i].Position, Fork.WorldRules.EntityRotation( instances[i] ) );
			if ( src == null ) continue;
			friendlyModels.Add( def.Model );
			sources.Add( src );
		}
		Console.WriteLine( $"Alrededor de {pos.x:0}, {pos.y:0}, {pos.z:0} (1500 m): {considered} instancias con COL, {sources.Count} amigas de plantas ({friendlyModels.Count} modelos)" );

		var near = Fork.PlantField.NearSources( sources, pos );
		var tris = Fork.PlantField.Collect( near, pos, table, plants );
		var scratch = new List<Fork.PlantInstance>();
		var counts = new int[3];
		foreach ( var tri in tris )
			if ( tri.CreatesPlants )
				for ( var k = 0; k < 3; k++ )
				{
					if ( tri.Prop.Plants[k].ModelId == Fork.PlantDefinition.NoModel || tri.Num( k ) == 0 ) continue;
					var before = scratch.Count;
					Fork.PlantScatter.Generate( tri, k, pos, scratch );
					counts[k] += scratch.Count - before;
				}
		Console.WriteLine( $"Campo: {near.Count} entidades cercanas (≤40), {tris.Count} triángulos (≤256; {tris.Count( t => t.CreatesPlants )} con plantas, {tris.Count( t => t.CreatesObjects )} con objetos); " +
			$"{scratch.Count} plantas (def. 0/1/2: {counts[0]}/{counts[1]}/{counts[2]})" );
		var bySurface = tris.GroupBy( t => Fork.SurfaceTable.Names[t.SurfaceId] ).OrderByDescending( g => g.Count() ).Take( 8 );
		Console.WriteLine( "  superficies: " + string.Join( ", ", bySurface.Select( g => $"{g.Key} ×{g.Count()}" ) ) );

		var placements = new List<Fork.ProcPlacement>();
		foreach ( var tri in tris )
		{
			if ( !tri.CreatesObjects ) continue;
			foreach ( var d in procobj.Definitions )
				if ( d.SurfaceId == tri.SurfaceId && byName.TryGetValue( d.Model, out var id ) )
					Fork.ProcObjects.Place( tri, d, id, pos, placements );
		}
		Console.WriteLine( $"Objetos procedurales: {placements.Count} ({placements.Count( p => p.Aligned )} alineados); modelos: {string.Join( ", ", placements.GroupBy( p => p.Def.Model ).OrderByDescending( g => g.Count() ).Take( 6 ).Select( g => $"{g.Key} ×{g.Count()}" ) )}" );
		return 0;
	}
}
