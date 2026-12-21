using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Fork = Renderware;

/// <summary>
/// Tarea 04d: <c>col-areas</c>. Las áreas de <c>CColStore</c> con el port del fork (<c>CollisionStore</c>, enlazado desde el clon) sobre los
/// datos que lee el fork: cuántos archivos COL hay, el tamaño de sus áreas y, para varios puntos del mapa (y pares de jugadores
/// separados), qué archivos carga el juego, cuántas instancias reciben colisión y con cuántos triángulos. Sirve para medir lo que
/// cuesta la colisión de cada jugador en el host.
/// </summary>
public static partial class Program
{
	/// <summary>Puntos de prueba (GTA, x, y): uno por zona del mapa.</summary>
	static readonly (string Name, float X, float Y)[] ColAreaPoints =
	{
		("Grove Street", 2495f, -1687f),
		("Downtown LS", 1594f, -1290f),
		("Santa Maria Beach", 370f, -1800f),
		("Blueberry", 230f, -160f),
		("Mount Chiliad", -2320f, -1640f),
		("Downtown SF", -1900f, 900f),
		("Las Venturas Strip", 2040f, 1300f),
		("Desierto (Las Brujas)", -400f, 2250f),
		("Mar abierto", 3500f, -3500f),
	};

	/// <summary>col-areas [carpeta] [--lista]: --lista imprime cada archivo con su área.</summary>
	static int ColAreas( string[] a )
	{
		bool list = a.Contains( "--lista" );
		var sw = Stopwatch.StartNew();
		var fm = new ForkMap();
		var map = new Fork.WorldMap( fm.Map, fm.Definitions.GetValueOrDefault );
		Console.WriteLine( $"MapData: {map.Count} instancias en {sw.ElapsedMilliseconds} ms" );

		// Los COL de los IMG en el orden del directorio (CStreaming::LoadCdDirectory: gta3.img y después gta_int.img), y cada modelo leído
		sw.Restart();
		var archives = new List<(string Name, IReadOnlyList<string> Models)>();
		var models = new Dictionary<string, Fork.ColModel>( StringComparer.OrdinalIgnoreCase );
		var triangles = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		foreach ( var rel in new[] { "models/gta3.img", "models/gta_int.img" } )
		{
			if ( !File.Exists( Path.Combine( Dir, rel ) ) ) continue;
			using var img = new Fork.ImgArchive( Fs, rel );
			foreach ( var e in img.Entries.Where( e => e.Size > 0 && e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) ) )
			{
				using var ms = new MemoryStream();
				using ( var s = img.Open( e ) ) s.CopyTo( ms );
				ms.Position = 0;
				var read = Fork.ColFile.Read( ms );
				archives.Add( (Path.GetFileNameWithoutExtension( e.Name ).ToLowerInvariant(), read.Select( m => m.ModelName ).ToList()) );
				foreach ( var m in read )
				{
					models[m.ModelName] = m; // el último gana, como en el juego
					triangles[m.ModelName] = m.MeshFaces.Length + m.Boxes.Length * 12 + m.Spheres.Length * 20;
				}
			}
		}
		Console.WriteLine( $"COL: {archives.Count} archivos, {models.Count} modelos en {sw.ElapsedMilliseconds} ms" );

		var layout = new Fork.WorldLayout( map, Fork.WorldRules.AreaNormalWorld, m => models.TryGetValue( m, out var c ) ? c.Bounds : null, new Fork.SanAndreasLodRules() );

		// object.dat: esas instancias son CObject (el DynamicObject del streamer lleva su colisión), no edificios
		var objectDat = Fork.ObjectData.Read( new MemoryStream( File.ReadAllBytes( Path.Combine( Dir, "data/object.dat" ) ) ), Fork.GameVersion.SanAndreas,
			name => fm.AllDefinitions.Any( d => d.Model.Equals( name, StringComparison.OrdinalIgnoreCase ) ) );
		bool IsObject( int i ) => map.Definitions[i] is { } d && objectDat.Get( d.Model ) is not null;

		static bool HasVolumes( Fork.ColModel c ) => c.Spheres.Length + c.Boxes.Length + c.MeshFaces.Length > 0;
		sw.Restart();
		var store = new Fork.CollisionStore( map, archives,
			m => models.TryGetValue( m, out var c ) ? (c.Bounds, HasVolumes( c )) : null,
			i => !layout.BigBuilding[i] && !IsObject( i ) );
		Console.WriteLine( $"CollisionStore en {sw.ElapsedMilliseconds} ms: {store.Slots.Count - 1} archivos (+ generic), {store.ModelsInSeveralArchives} modelos en más de un archivo, " +
			$"{store.InstancesWithoutArchive} instancias con volúmenes sin archivo" );

		var slots = store.Slots.Skip( 1 ).ToList();
		var withArea = slots.Where( s => s.HasArea ).ToList();
		Console.WriteLine( $"  con área: {withArea.Count}; procedurales: {slots.Count( s => s.Procedural )} ({string.Join( ", ", slots.Where( s => s.Procedural ).Select( s => s.Name ) )}); " +
			$"interiores: {slots.Count( s => s.Interior )}" );
		var sides = withArea.Select( s => MathF.Max( s.Right - s.Left, s.Top - s.Bottom ) ).OrderBy( v => v ).ToList();
		Console.WriteLine( $"  lado mayor del área (con los 120 de margen): mín {sides[0]:0}, mediana {sides[sides.Count / 2]:0}, p90 {sides[sides.Count * 9 / 10]:0}, máx {sides[^1]:0}" );
		int withCollision = slots.Sum( s => s.Instances.Length );
		Console.WriteLine( $"  instancias con colisión propia (no edificios grandes ni object.dat): {withCollision}; " +
			$"de object.dat (las lleva su DynamicObject): {Enumerable.Range( 0, map.Count ).Count( i => store.SlotOf[i] >= 0 && IsObject( i ) )}; " +
			$"edificios grandes con volúmenes: {Enumerable.Range( 0, map.Count ).Count( i => store.SlotOf[i] >= 0 && layout.BigBuilding[i] )}" );
		var procInstances = slots.Where( s => s.Procedural ).Sum( s => s.Instances.Length );
		Console.WriteLine( $"  instancias de los procedurales (siempre cargados): {procInstances}" );

		if ( list )
			foreach ( var s in slots )
				Console.WriteLine( $"    {s.Index,3} {s.Name,-14} {(s.Interior ? "int " : "    ")}{(s.Procedural ? "proc " : "     ")}" +
					(s.HasArea ? $"({s.Left,6:0}, {s.Bottom,6:0}) - ({s.Right,6:0}, {s.Top,6:0})" : "sin área".PadRight( 32 )) + $" {s.Instances.Length,5} instancias" );

		int Triangles( IEnumerable<int> slotIndices ) => slotIndices.Sum( s => store.Slots[s].Instances.Sum( i => triangles.GetValueOrDefault( map.Definitions[i].Model ) ) );
		int Instances( IEnumerable<int> slotIndices ) => slotIndices.Sum( s => store.Slots[s].Instances.Length );
		int UniqueModels( IEnumerable<int> slotIndices ) => slotIndices.SelectMany( s => store.Slots[s].Instances ).Select( i => map.Definitions[i].Id ).Distinct().Count();

		// el mapa entero: todos los archivos a la vez (como cualquier mapa de Sandbox)
		var all = Enumerable.Range( 1, store.Slots.Count - 1 ).ToList();
		var allNoInt = all.Where( s => !store.Slots[s].Interior ).ToList();
		Console.WriteLine( $"Mapa entero: {Instances( all )} instancias, {UniqueModels( all )} modelos, {Triangles( all )} triángulos; sin interiores: {Instances( allNoInt )} instancias, {Triangles( allNoInt )} triángulos" );
		Console.WriteLine( $"  triángulos únicos (una vez por modelo): {all.SelectMany( s => store.Slots[s].Instances ).Select( i => map.Definitions[i].Model ).Distinct( StringComparer.OrdinalIgnoreCase ).Sum( m => triangles.GetValueOrDefault( m ) )}" );

		// un jugador en cada punto: lo que carga LoadCollision
		Console.WriteLine();
		Console.WriteLine( "Un jugador (LoadCollision; el área entera):" );
		Console.WriteLine( $"  {"punto",-24} {"archivos",8} {"instancias",10} {"modelos",8} {"triángulos",10}  archivos" );
		var load = new List<int>();
		var remove = new List<int>();
		var perPoint = new Dictionary<string, List<int>>();
		foreach ( var (name, x, y) in ColAreaPoints )
		{
			ResetActive( store );
			store.Update( new[] { new Fork.CollisionCentre( new Vector3( x, y, 20f ), 0 ) }, load, remove );
			var needed = load.Where( s => !store.Slots[s].Procedural ).ToList();
			perPoint[name] = needed;
			Console.WriteLine( $"  {name,-24} {needed.Count,8} {Instances( needed ),10} {UniqueModels( needed ),8} {Triangles( needed ),10}  {string.Join( " ", needed.Select( s => store.Slots[s].Name ) )}" );
		}

		// margen real: cuánto falta desde cada punto hasta el borde del área más cercana que lo contiene (lo que el jugador puede alejarse)
		Console.WriteLine();
		Console.WriteLine( "Distancia del punto al borde de cada área que lo contiene (lo que se puede alejar sin que esa colisión se vaya):" );
		foreach ( var (name, x, y) in ColAreaPoints )
		{
			var inside = perPoint[name].Select( s => store.Slots[s] ).Select( s => MathF.Min( MathF.Min( x - s.Left, s.Right - x ), MathF.Min( y - s.Bottom, s.Top - y ) ) ).ToList();
			Console.WriteLine( inside.Count == 0 ? $"  {name,-24} ninguna" : $"  {name,-24} mín {inside.Min(),5:0}  máx {inside.Max(),5:0}" );
		}

		// el suelo bajo cada punto: ¿hay alguna instancia con colisión cuyo rectángulo lo cubre, y está en un archivo cargado?
		// pares de jugadores lejos: lo que el host carga con los dos, contra lo que carga con uno
		Console.WriteLine();
		Console.WriteLine( "Dos jugadores (host en el primero, cliente en el segundo): lo que suma el host por el cliente:" );
		var pairs = new (string A, string B)[] { ("Grove Street", "Downtown LS"), ("Grove Street", "Blueberry"), ("Grove Street", "Downtown SF"), ("Grove Street", "Las Venturas Strip"), ("Downtown SF", "Las Venturas Strip") };
		foreach ( var (pa, pb) in pairs )
		{
			var a1 = perPoint[pa];
			var both = a1.Union( perPoint[pb] ).ToList();
			var extra = both.Except( a1 ).ToList();
			Console.WriteLine( $"  {pa} + {pb}: {both.Count} archivos, {Instances( both )} instancias, {Triangles( both )} triángulos; el cliente suma {extra.Count} archivos, " +
				$"{Instances( extra )} instancias, {Triangles( extra )} triángulos" );
		}

		// recorrido Grove → Downtown a 7 m/s: cuántos archivos entran y salen y cuántas instancias se crean por segundo
		Console.WriteLine();
		Console.WriteLine( "Recorrido Grove Street → Downtown LS → Santa Maria Beach (cada 10 m): archivos que entran y salen" );
		ResetActive( store );
		var route = new[] { new Vector3( 2495f, -1687f, 20f ), new Vector3( 1594f, -1290f, 20f ), new Vector3( 370f, -1800f, 20f ) };
		int loads = 0, removes = 0, created = 0, maxStep = 0;
		float travelled = 0;
		for ( int leg = 0; leg + 1 < route.Length; leg++ )
		{
			var from = route[leg];
			var to = route[leg + 1];
			float length = (to - from).Length;
			for ( float d = 0; d <= length; d += 10f )
			{
				var p = from + (to - from) * (d / length);
				store.Update( new[] { new Fork.CollisionCentre( p, 0 ) }, load, remove );
				foreach ( var s in remove ) store.MarkRemoved( s );
				int step = 0;
				foreach ( var s in load ) { store.MarkLoaded( s ); if ( !store.Slots[s].Procedural ) { loads++; step += store.Slots[s].Instances.Length; } }
				removes += remove.Count;
				created += step;
				maxStep = Math.Max( maxStep, step );
			}
			travelled += length;
		}
		Console.WriteLine( $"  {travelled:0} m: {loads} cargas (sin contar el inicio), {removes} descargas, {created} instancias creadas; la carga más grande de un paso: {maxStep} instancias" );

		// costo de Update: 1, 4 y 16 centros
		Console.WriteLine();
		foreach ( int centres in new[] { 1, 4, 16, 64 } )
		{
			var list2 = Enumerable.Range( 0, centres ).Select( k => new Fork.CollisionCentre( new Vector3( -2500f + k * 5000f / centres, -2000f + k * 4000f / centres, 20f ), 0, k > 0 ) ).ToArray();
			var t = Stopwatch.StartNew();
			const int Iterations = 2000;
			for ( int k = 0; k < Iterations; k++ ) store.Update( list2, load, remove );
			Console.WriteLine( $"Update con {centres,2} centros: {t.Elapsed.TotalMilliseconds * 1000 / Iterations:0.0} µs" );
		}

		return 0;
	}

	static void ResetActive( Fork.CollisionStore store )
	{
		foreach ( var s in store.Slots ) store.MarkRemoved( s.Index );
	}
}
