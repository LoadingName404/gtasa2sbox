using System.Diagnostics;
using System.Globalization;
using GtaSa.Formats.Col;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

/// <summary>
/// Tarea 02e, paso 2: el streaming del mundo sin editor. Carga el mundo como el juego (<see cref="WorldLayout"/>) y simula un
/// recorrido con <see cref="WorldScanner"/>, un cargador de un modelo a la vez y la memoria de <see cref="StreamingMemory"/>.
/// </summary>
static class StreamCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>
	/// world-stream [carpeta] [--hasta x,y] [--vel m/s] [--modelos-s n] [--fov grados] [--farclip m] [--hora h] [--cada m] [--menu d]
	/// [--crear n] [--sin-regla]. <c>--crear</c>: objetos creados por cuadro (como el presupuesto del mount; sin él, al cargar);
	/// <c>--sin-regla</c>: el recorrido no sabe qué objetos existen (como antes de la 02k), para ver el hueco LOD → detalle.
	/// </summary>
	public static int Stream( string[] a )
	{
		string dir = DefaultGameDir;
		var to = new RwV3( 1594f, -1290f, 0f ); // Downtown Los Santos (info.zon LDT4/LDT5)
		float speed = 7f, modelsPerSecond = 30f, fov = 70f, farClip = 800f, every = 100f, fps = 60f, menu = WorldVisibility.DefaultMenuDrawDistance;
		var hour = 12;
		var createPerFrame = int.MaxValue;
		var useReadyRule = true;
		for ( var i = 0; i < a.Length; i++ )
		{
			switch ( a[i] )
			{
				case "--hasta": { var p = Floats( a[++i] ); to = new RwV3( p[0], p[1], 0f ); break; }
				case "--vel": speed = F( a[++i] ); break;
				case "--modelos-s": modelsPerSecond = F( a[++i] ); break;
				case "--fov": fov = F( a[++i] ); break;
				case "--farclip": farClip = F( a[++i] ); break;
				case "--hora": hour = int.Parse( a[++i] ); break;
				case "--menu": menu = F( a[++i] ); break;
				case "--crear": createPerFrame = int.Parse( a[++i] ); break;
				case "--sin-regla": useReadyRule = false; break;
				case "--cada": every = F( a[++i] ); break;
				default: if ( !a[i].StartsWith( "--" ) ) dir = a[i]; break;
			}
		}

		var sw = Stopwatch.StartNew();
		using var files = new DiskGameFiles( dir );
		var map = MapData.Load( files );
		Console.WriteLine( $"MapData: {map.Instances.Count} instancias en {sw.ElapsedMilliseconds} ms" );

		sw.Restart();
		var imgs = new[] { "models/gta3.img", "models/gta_int.img" }
			.Select( r => Path.Combine( dir, r ) ).Where( File.Exists ).Select( p => new ImgArchive( File.OpenRead( p ) ) ).ToList();
		var bounds = ReadBounds( imgs );
		Console.WriteLine( $"cajas de COL: {bounds.Count} modelos en {sw.ElapsedMilliseconds} ms" );

		sw.Restart();
		var w = new WorldLayout( map, WorldRules.AreaNormalWorld, m => bounds.TryGetValue( m, out var b ) ? b : null );
		var included = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] );
		Console.WriteLine( $"mundo cargado en {sw.ElapsedMilliseconds} ms: {included} instancias del área 0/13, {w.BigBuildings} edificios grandes (listas de LOD), " +
			$"{Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.Invisible[i] )} invisibles, {w.WithoutBounds} sin COL" );
		Console.WriteLine( $"  LinkLods: {w.UnlinkedTextChildren} hijos de IPL de texto desenganchados (su LOD tenía varios), {w.ModelsTo400} modelos a distancia 400, {w.ColFromChild} modelos LOD con la colisión de su hijo" );
		var lodOf = Enumerable.Range( 0, w.Count ).Where( i => w.Included[i] && w.Lod[i] >= 0 ).ToList();
		var multi = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.LodChildren[i] > 1 );
		Console.WriteLine( $"  instancias con LOD: {lodOf.Count}; LOD con varios hijos: {multi}; máx. hijos: {Enumerable.Range( 0, w.Count ).Max( i => w.LodChildren[i] )}" );
		var bigNotLod = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.BigBuilding[i] && w.LodChildren[i] == 0 );
		Console.WriteLine( $"  edificios grandes sin hijos: {bigNotLod}" );

		// Tamaños del juego para la memoria de streaming.
		long Size( string name ) { foreach ( var img in imgs ) if ( img.TryGetEntry( name, out var e ) ) return e.Size; return 0; }
		var dffSize = new Dictionary<int, long>();
		var txdSize = new Dictionary<string, long>( StringComparer.OrdinalIgnoreCase );
		foreach ( var def in map.Objects.Values )
		{
			dffSize[def.Id] = Size( def.Model + ".dff" );
			if ( !txdSize.ContainsKey( def.Txd ) ) txdSize[def.Txd] = Size( def.Txd + ".txd" );
		}

		var mult = WorldVisibility.LodDistMultiplier( fov, menu );
		var spawn = SpawnChoice.GroveStreet( map );
		var from = spawn.PosGta;
		var z = from.Z + 1.6f;

		var scanner = new WorldScanner( w );
		var mem = new StreamingMemory();
		var inUse = new HashSet<int>();
		// Objetos del mount (instancias con objeto creado): se crean con presupuesto después del recorrido, como Apply.
		var objects = new HashSet<int>();
		Func<int, bool> ready = createPerFrame == int.MaxValue ? null : objects.Contains;
		var scanReady = useReadyRule ? ready : null;
		Console.WriteLine( $"recorrido: {from} → ({to.X}, {to.Y}) a {speed} m/s, {modelsPerSecond} modelos/s, FOV {fov}, menú {menu} (×{mult:0.00}), far clip {farClip} m, {hour} h" +
			(ready == null ? "" : $", {createPerFrame} objetos por cuadro, regla LOD ↔ objeto listo {(useReadyRule ? "sí" : "no")}") );
		var toCreate = new List<int>();
		void ApplyObjects( RwV3 cam )
		{
			var want = new HashSet<int>( scanner.Instantiate );
			objects.RemoveWhere( i => !want.Contains( i ) );
			toCreate.Clear();
			foreach ( var i in scanner.Instantiate ) if ( !objects.Contains( i ) ) toCreate.Add( i );
			toCreate.Sort( ( x, y ) => (w.Position[x] - cam).Length.CompareTo( (w.Position[y] - cam).Length ) );
			for ( var c = 0; c < toCreate.Count && c < createPerFrame; c++ ) objects.Add( toCreate[c] );
		}
		ScanCamera Cam( RwV3 p, RwV3 fwd ) => new ScanCamera
		{
			Position = p, Forward = fwd, FarClip = farClip, LodDistMultiplier = mult,
			LowLodDistScale = WorldVisibility.LowLodDistScale( p.Z, 1f ), Hour = hour, NearGround = true,
		};
		var loads = 0;
		void Load( int id )
		{
			loads++;
			var def = map.Objects[id];
			var need = dffSize[id] + (txdSize.TryGetValue( def.Txd, out var t ) ? t : 0);
			mem.MakeSpaceFor( need, inUse.Contains );
			mem.Add( id, dffSize[id], def.Txd, t );
		}

		// LoadScene en el spawn: lo que se carga antes de soltar al jugador.
		var dir2 = new RwV3( to.X - from.X, to.Y - from.Y, 0f );
		var len = dir2.Length;
		var fwd = dir2 * (1f / len);
		sw.Restart();
		scanner.LoadSceneRequests( Cam( new RwV3( from.X, from.Y, z ), fwd ), mem.IsLoaded );
		var sceneModels = scanner.Requests.Count;
		foreach ( var id in scanner.Requests.Keys.ToList() ) Load( id );
		Console.WriteLine( $"LoadScene en el spawn: {sceneModels} modelos ({mem.Used / 1048576.0:0.0} MB del juego), calculado en {sw.ElapsedMilliseconds} ms" );
		// Como el mount: en la pantalla de carga se crean todos los objetos (sin presupuesto) y se recorre dos veces.
		if ( ready != null )
		{
			var c0 = Cam( new RwV3( from.X, from.Y, z ), fwd );
			scanner.Scan( c0, mem.IsLoaded, scanReady );
			foreach ( var i in scanner.Instantiate ) objects.Add( i );
		}

		var steps = (int)MathF.Ceiling( len / speed * fps );
		var loadCredit = 0f;
		float nextReport = 0f;
		double scanMs = 0, scanMax = 0;
		int totalHoles = 0, frames = 0, maxHoles = 0, maxPending = 0;
		var rendered = new HashSet<int>();
		Console.WriteLine( "  dist(m)   x        y        dibujo  LOD   visitadas  pedidos  cargados  MB    huecos  faltan<100m" );
		for ( var f = 0; f <= steps; f++ )
		{
			var tdist = MathF.Min( len, f * speed / fps );
			var p = new RwV3( from.X + fwd.X * tdist, from.Y + fwd.Y * tdist, z );
			var cam = Cam( p, fwd );
			var t0 = Stopwatch.GetTimestamp();
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			var ms = Stopwatch.GetElapsedTime( t0 ).TotalMilliseconds;
			var (holes, missing) = scanner.CountHoles( ready ); // lo que se ve este cuadro: antes de crear los objetos nuevos
			if ( ready != null ) ApplyObjects( p );
			scanMs += ms; scanMax = Math.Max( scanMax, ms ); frames++;

			inUse.Clear();
			foreach ( var i in scanner.Instantiate ) inUse.Add( map.Instances[i].Def.Id );
			rendered.Clear();
			foreach ( var i in scanner.Render ) rendered.Add( i );

			// Cargador: un modelo a la vez, el de menor prioridad primero; los ya cargados solo se tocan (pasan al frente).
			var pending = new List<(int Id, float Pri)>();
			foreach ( var (id, pri) in scanner.Requests )
				if ( mem.IsLoaded( id ) ) mem.Touch( id ); else pending.Add( (id, pri) );
			pending.Sort( ( x, y ) => x.Pri.CompareTo( y.Pri ) );
			maxPending = Math.Max( maxPending, pending.Count );
			loadCredit += modelsPerSecond / fps;
			var k = 0;
			while ( loadCredit >= 1f && k < pending.Count ) { Load( pending[k++].Id ); loadCredit -= 1f; }
			if ( k >= pending.Count ) loadCredit = MathF.Min( loadCredit, 1f );

			totalHoles += holes; maxHoles = Math.Max( maxHoles, holes );
			if ( tdist >= nextReport || f == steps )
			{
				Console.WriteLine( $"  {tdist,7:0}  {p.X,7:0.0}  {p.Y,7:0.0}  {scanner.Render.Count,6}  {scanner.LodsDrawn,4}  {scanner.Visited,9}  {pending.Count,7}  {mem.Count,8}  {mem.Used / 1048576.0,4:0.0}  {holes,6}  {missing,6}" );
				nextReport += every;
			}
		}
		// Quieto al final unos segundos: todo lo pedido debería terminar de cargar.
		var loadsBefore = loads;
		for ( var f = 0; f < fps * 10; f++ )
		{
			var cam = Cam( new RwV3( to.X, to.Y, z ), fwd );
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			if ( ready != null ) ApplyObjects( cam.Position );
			inUse.Clear();
			foreach ( var i in scanner.Instantiate ) inUse.Add( map.Instances[i].Def.Id );
			loadCredit += modelsPerSecond / fps;
			foreach ( var (id, _) in scanner.Requests.OrderBy( r => r.Value ) )
			{
				if ( mem.IsLoaded( id ) ) continue;
				if ( loadCredit < 1f ) break;
				Load( id ); loadCredit -= 1f;
			}
		}
		{
			var cam = Cam( new RwV3( to.X, to.Y, z ), fwd );
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			rendered.Clear();
			foreach ( var i in scanner.Render ) rendered.Add( i );
			var (holes, missing) = scanner.CountHoles( ready );
			var pend = scanner.Requests.Keys.Count( id => !mem.IsLoaded( id ) );
			Console.WriteLine( $"  quieto 10 s al final: dibujo {scanner.Render.Count}, LOD {scanner.LodsDrawn}, pedidos sin cargar {pend}, cargados {mem.Count}, {mem.Used / 1048576.0:0.0} MB, huecos {holes}, faltan {missing}; cargas en esos 10 s: {loads - loadsBefore}" );
		}
		Console.WriteLine( $"cargas en total: {loads} ({map.Objects.Count} modelos en el IDE)" );
		Console.WriteLine( $"escaneo: {scanMs / frames:0.000} ms de media, {scanMax:0.000} ms máx. en {frames} cuadros; pedidos pendientes máx. {maxPending}; " +
			$"huecos: {totalHoles} instancia-cuadro (máx. {maxHoles} en un cuadro)" );
		foreach ( var img in imgs ) img.Dispose();
		return 0;
	}

	/// <summary>Cajas de COL por nombre de modelo (el primero gana, como <c>ColIndex</c> del mount).</summary>
	static Dictionary<string, ColBounds> ReadBounds( List<ImgArchive> imgs )
	{
		var result = new Dictionary<string, ColBounds>( StringComparer.OrdinalIgnoreCase );
		foreach ( var img in imgs )
			foreach ( var e in img.Entries )
			{
				if ( !e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) ) continue;
				var data = img.Read( e );
				foreach ( var h in ColFile.ScanHeaders( data ) )
				{
					var b = ColFile.ReadBounds( data, (int)h.Offset );
					if ( b != null ) result.TryAdd( h.Name, b.Value );
				}
			}
		return result;
	}

	static float F( string s ) => float.Parse( s, CultureInfo.InvariantCulture );
	static float[] Floats( string s ) => s.Split( ',' ).Select( F ).ToArray();
}
