using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Fork = Renderware;

/// <summary>
/// Tarea 03d: <c>world-stream</c> de <c>GtaSaTool</c> (02e/02k) con el port del fork (<c>RenderWare/Code/GTA/Game/Streaming/</c>,
/// enlazado desde el clon) sobre los datos que lee el fork (<see cref="ForkMap"/>). La salida tiene el mismo formato que la de
/// <c>GtaSaTool world-stream</c>, para compararlas línea a línea (salvo los tiempos en ms).
/// </summary>
public static partial class Program
{
	/// <summary>
	/// world-stream [carpeta] [--hasta x,y] [--vel m/s] [--modelos-s n] [--fov grados] [--farclip m] [--hora h] [--cada m] [--menu d]
	/// [--crear n] [--sin-regla]: mismas opciones que <c>GtaSaTool world-stream</c>. Tarea 04a: [--fps n] cuadros por segundo
	/// simulados (60) y [--sin-fundido] (cambio instantáneo, como antes); al final mide el fundido (ver <see cref="FadeStats"/>).
	/// </summary>
	static int WorldStream( string[] a )
	{
		var to = new Vector3( 1594f, -1290f, 0f ); // Downtown Los Santos (info.zon LDT4/LDT5)
		float speed = 7f, modelsPerSecond = 30f, fov = 70f, farClip = 800f, every = 100f, fps = 60f, menu = Fork.WorldVisibility.DefaultMenuDrawDistance;
		var hour = 12;
		var createPerFrame = int.MaxValue;
		var useReadyRule = true;
		var fade = true;
		for ( var i = 0; i < a.Length; i++ )
		{
			switch ( a[i] )
			{
				case "--hasta": { var p = a[++i].Split( ',' ).Select( Fl ).ToArray(); to = new Vector3( p[0], p[1], 0f ); break; }
				case "--vel": speed = Fl( a[++i] ); break;
				case "--modelos-s": modelsPerSecond = Fl( a[++i] ); break;
				case "--fov": fov = Fl( a[++i] ); break;
				case "--farclip": farClip = Fl( a[++i] ); break;
				case "--hora": hour = int.Parse( a[++i] ); break;
				case "--menu": menu = Fl( a[++i] ); break;
				case "--crear": createPerFrame = int.Parse( a[++i] ); break;
				case "--sin-regla": useReadyRule = false; break;
				case "--sin-fundido": fade = false; break;
				case "--fps": fps = Fl( a[++i] ); break;
				case "--cada": every = Fl( a[++i] ); break;
			}
		}

		var sw = Stopwatch.StartNew();
		var fm = new ForkMap();
		var map = new Fork.WorldMap( fm.Map, fm.Definitions.GetValueOrDefault );
		Console.WriteLine( $"MapData: {map.Count} instancias en {sw.ElapsedMilliseconds} ms" );

		// Las entradas/salidas de los IPL de texto, en el orden del .dat (el spawn sale de la de CARLS).
		var entryExits = new List<Fork.EntryExitPlacement>();
		foreach ( var ipl in fm.Map.Ipls.Where( p => !p.IsStream ) )
			if ( fm.IplBytes.TryGetValue( (ipl.Name.ToLowerInvariant(), false), out var bytes ) )
				entryExits.AddRange( Fork.MapSections.Read( new MemoryStream( bytes, false ) ).EntryExits );

		sw.Restart();
		var imgs = new[] { "models/gta3.img", "models/gta_int.img" }.Where( r => File.Exists( Path.Combine( Dir, r ) ) ).Select( r => new Fork.ImgArchive( Fs, r ) ).ToList();
		var bounds = ReadForkBounds( imgs );
		Console.WriteLine( $"cajas de COL: {bounds.Count} modelos en {sw.ElapsedMilliseconds} ms" );

		sw.Restart();
		var w = new Fork.WorldLayout( map, Fork.WorldRules.AreaNormalWorld, m => bounds.TryGetValue( m, out var b ) ? b : null, new Fork.SanAndreasLodRules() );
		var included = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] );
		Console.WriteLine( $"mundo cargado en {sw.ElapsedMilliseconds} ms: {included} instancias del área 0/13, {w.BigBuildings} edificios grandes (listas de LOD), " +
			$"{Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.Invisible[i] )} invisibles, {w.WithoutBounds} sin COL" );
		Console.WriteLine( $"  LinkLods: {w.UnlinkedTextChildren} hijos de IPL de texto desenganchados (su LOD tenía varios), {w.ModelsWithNewDrawDistance} modelos a distancia 400, {w.CollisionFromChild} modelos LOD con la colisión de su hijo" );
		var lodOf = Enumerable.Range( 0, w.Count ).Where( i => w.Included[i] && w.Lod[i] >= 0 ).ToList();
		var multi = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.LodChildren[i] > 1 );
		Console.WriteLine( $"  instancias con LOD: {lodOf.Count}; LOD con varios hijos: {multi}; máx. hijos: {Enumerable.Range( 0, w.Count ).Max( i => w.LodChildren[i] )}" );
		var bigNotLod = Enumerable.Range( 0, w.Count ).Count( i => w.Included[i] && w.BigBuilding[i] && w.LodChildren[i] == 0 );
		Console.WriteLine( $"  edificios grandes sin hijos: {bigNotLod}" );

		// Tamaños del juego para la memoria de streaming.
		var entrySize = new Dictionary<string, long>( StringComparer.OrdinalIgnoreCase );
		foreach ( var img in imgs )
			foreach ( var e in img.Entries )
				entrySize.TryAdd( e.Name, e.Size );
		var dffSize = new Dictionary<int, long>();
		var txdSize = new Dictionary<string, long>( StringComparer.OrdinalIgnoreCase );
		foreach ( var def in fm.Definitions.Values )
		{
			dffSize[def.Id] = entrySize.GetValueOrDefault( def.Model + ".dff" );
			if ( !txdSize.ContainsKey( def.Txd ) ) txdSize[def.Txd] = entrySize.GetValueOrDefault( def.Txd + ".txd" );
		}

		var mult = Fork.WorldVisibility.LodDistMultiplier( fov, menu );
		var spawn = Fork.SpawnChoice.GroveStreet( entryExits );
		var from = spawn.Position;
		var z = from.z + 1.6f;

		var scanner = new Fork.WorldScanner( w ) { Fade = fade };
		var fadeStats = new FadeStats( w, map, fps );
		var mem = new Fork.StreamingMemory();
		var inUse = new HashSet<int>();
		var objects = new HashSet<int>();
		Func<int, bool> ready = createPerFrame == int.MaxValue ? null : objects.Contains;
		var scanReady = useReadyRule ? ready : null;
		Console.WriteLine( $"recorrido: {V( from )} → ({to.x}, {to.y}) a {speed} m/s, {modelsPerSecond} modelos/s, FOV {fov}, menú {menu} (×{mult:0.00}), far clip {farClip} m, {hour} h" +
			(ready == null ? "" : $", {createPerFrame} objetos por cuadro, regla LOD ↔ objeto listo {(useReadyRule ? "sí" : "no")}") +
			$", fundido {(fade ? "sí" : "no")}, {fps} cuadros/s" );
		var toCreate = new List<int>();
		void ApplyObjects( Vector3 cam )
		{
			var want = new HashSet<int>( scanner.Instantiate );
			objects.RemoveWhere( i => !want.Contains( i ) );
			toCreate.Clear();
			foreach ( var i in scanner.Instantiate ) if ( !objects.Contains( i ) ) toCreate.Add( i );
			toCreate.Sort( ( x, y ) => (w.Position[x] - cam).Length.CompareTo( (w.Position[y] - cam).Length ) );
			for ( var c = 0; c < toCreate.Count && c < createPerFrame; c++ ) objects.Add( toCreate[c] );
		}
		Fork.ScanCamera Cam( Vector3 p, Vector3 fwd ) => new Fork.ScanCamera
		{
			Position = p, Forward = fwd, FarClip = farClip, LodDistMultiplier = mult,
			LowLodDistScale = Fork.WorldVisibility.LowLodDistScale( p.z, 1f ), Hour = hour, NearGround = true,
		};
		var loads = 0;
		void Load( int id, bool loadingScene = false )
		{
			loads++;
			var def = fm.Definitions[id];
			scanner.Alphas.ModelLoaded( def, loadingScene ); // CStreaming::ConvertBufferToObject
			var need = dffSize[id] + (txdSize.TryGetValue( def.Txd, out var t ) ? t : 0);
			mem.MakeSpaceFor( need, inUse.Contains );
			mem.Add( id, dffSize[id], def.Txd, t );
		}

		// LoadScene en el spawn: lo que se carga antes de soltar al jugador.
		var dir2 = new Vector3( to.x - from.x, to.y - from.y, 0f );
		var len = dir2.Length;
		var fwd = dir2 * (1f / len);
		sw.Restart();
		scanner.LoadSceneRequests( Cam( new Vector3( from.x, from.y, z ), fwd ), mem.IsLoaded );
		var sceneModels = scanner.Requests.Count;
		foreach ( var id in scanner.Requests.Keys.ToList() ) Load( id, loadingScene: true );
		Console.WriteLine( $"LoadScene en el spawn: {sceneModels} modelos ({mem.Used / 1048576.0:0.0} MB del juego), calculado en {sw.ElapsedMilliseconds} ms" );
		if ( ready != null )
		{
			var c0 = Cam( new Vector3( from.x, from.y, z ), fwd );
			scanner.Scan( c0, mem.IsLoaded, scanReady );
			scanner.PreRender( 0f );
			foreach ( var i in scanner.Instantiate ) objects.Add( i );
		}

		var steps = (int)MathF.Ceiling( len / speed * fps );
		var loadCredit = 0f;
		float nextReport = 0f;
		double scanMs = 0, scanMax = 0;
		int totalHoles = 0, frames = 0, maxHoles = 0, maxPending = 0;
		Console.WriteLine( "  dist(m)   x        y        dibujo  LOD   visitadas  pedidos  cargados  MB    huecos  faltan<100m" );
		for ( var f = 0; f <= steps; f++ )
		{
			var tdist = MathF.Min( len, f * speed / fps );
			var p = new Vector3( from.x + fwd.x * tdist, from.y + fwd.y * tdist, z );
			var cam = Cam( p, fwd );
			var t0 = Stopwatch.GetTimestamp();
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			scanner.PreRender( 1f / fps );
			var ms = Stopwatch.GetElapsedTime( t0 ).TotalMilliseconds;
			fadeStats.Frame( scanner, ready );
			var (holes, missing) = scanner.CountHoles( ready );
			if ( ready != null ) ApplyObjects( p );
			scanMs += ms; scanMax = Math.Max( scanMax, ms ); frames++;

			inUse.Clear();
			foreach ( var i in scanner.Instantiate ) inUse.Add( map.Definitions[i].Id );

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
				Console.WriteLine( $"  {tdist,7:0}  {p.x,7:0.0}  {p.y,7:0.0}  {scanner.Render.Count,6}  {scanner.LodsDrawn,4}  {scanner.Visited,9}  {pending.Count,7}  {mem.Count,8}  {mem.Used / 1048576.0,4:0.0}  {holes,6}  {missing,6}" );
				nextReport += every;
			}
		}
		var loadsBefore = loads;
		for ( var f = 0; f < fps * 10; f++ )
		{
			var cam = Cam( new Vector3( to.x, to.y, z ), fwd );
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			scanner.PreRender( 1f / fps );
			if ( ready != null ) ApplyObjects( cam.Position );
			inUse.Clear();
			foreach ( var i in scanner.Instantiate ) inUse.Add( map.Definitions[i].Id );
			loadCredit += modelsPerSecond / fps;
			foreach ( var (id, _) in scanner.Requests.OrderBy( r => r.Value ) )
			{
				if ( mem.IsLoaded( id ) ) continue;
				if ( loadCredit < 1f ) break;
				Load( id ); loadCredit -= 1f;
			}
		}
		{
			var cam = Cam( new Vector3( to.x, to.y, z ), fwd );
			scanner.Scan( cam, mem.IsLoaded, scanReady );
			scanner.PreRender( 1f / fps );
			var (holes, missing) = scanner.CountHoles( ready );
			var pend = scanner.Requests.Keys.Count( id => !mem.IsLoaded( id ) );
			Console.WriteLine( $"  quieto 10 s al final: dibujo {scanner.Render.Count}, LOD {scanner.LodsDrawn}, pedidos sin cargar {pend}, cargados {mem.Count}, {mem.Used / 1048576.0:0.0} MB, huecos {holes}, faltan {missing}; cargas en esos 10 s: {loads - loadsBefore}" );
		}
		Console.WriteLine( $"cargas en total: {loads} ({fm.Definitions.Values.Count( d => d.IsMapObject )} modelos en el IDE)" );
		Console.WriteLine( $"escaneo: {scanMs / frames:0.000} ms de media, {scanMax:0.000} ms máx. en {frames} cuadros; pedidos pendientes máx. {maxPending}; " +
			$"huecos: {totalHoles} instancia-cuadro (máx. {maxHoles} en un cuadro)" );
		fadeStats.Print();
		foreach ( var img in imgs ) img.Dispose();
		return 0;
	}

	/// <summary>
	/// Tarea 04a: mide el fundido del recorrido, cuadro a cuadro, con el alfa de <c>WorldScanner.DrawAlpha</c>.
	/// <list type="bullet">
	/// <item><b>Entradas:</b> cuántos cuadros tarda una instancia con LOD en llegar a 255 desde que se dibuja por primera vez por
	/// debajo (debería ser 16 pasos a 30 Hz = 0,53 s: 32 cuadros a 60, 16 a 30).</item>
	/// <item><b>Semihuecos:</b> instancia-cuadro de un detalle dibujado con alfa &lt; 255 mientras su LOD no se dibuja (se vería el
	/// cielo a través). El juego los tiene solo si el LOD no está cargado; aquí la regla sin huecos debería dejarlos en 0.</item>
	/// <item><b>Alfa del LOD:</b> el LOD de un detalle que se está fundiendo, ¿opaco? (el juego lo dibuja a 255 debajo).</item>
	/// </list>
	/// </summary>
	sealed class FadeStats( Fork.WorldLayout w, Fork.WorldMap map, float fps )
	{
		readonly Dictionary<int, int> fadingSince = new();   // instancia → primer cuadro dibujada con alfa < 255
		readonly HashSet<int> drawn = new();
		readonly List<int> fadeInFrames = new();
		int frame, semiHoles, maxFading, lodsNotOpaque;
		long fadingSum;

		public void Frame( Fork.WorldScanner scanner, Func<int, bool> isVisible )
		{
			frame++;
			drawn.Clear();
			foreach ( var i in scanner.Render )
				if ( isVisible is null || isVisible( i ) ) drawn.Add( i );

			fadingSum += scanner.Fading;
			maxFading = Math.Max( maxFading, scanner.Fading );
			foreach ( var i in drawn )
			{
				int alpha = scanner.DrawAlpha( i );
				int lod = w.Lod[i];
				if ( alpha < 255 && lod >= 0 )
				{
					if ( !drawn.Contains( lod ) ) semiHoles++;
					else if ( scanner.DrawAlpha( lod ) < 255 ) lodsNotOpaque++;
				}

				// entrada: desde el primer cuadro con el modelo en 0 o 16 hasta el primero en 255
				if ( lod < 0 ) continue;
				int modelAlpha = scanner.Alphas.Get( map.Definitions[i].Id );
				if ( fadingSince.TryGetValue( i, out var since ) )
				{
					if ( modelAlpha >= 255 ) { fadeInFrames.Add( frame - since ); fadingSince.Remove( i ); }
				}
				else if ( modelAlpha <= 16 ) fadingSince[i] = frame;
			}
		}

		public void Print()
		{
			fadeInFrames.Sort();
			string q( double f ) => fadeInFrames.Count == 0 ? "-" : $"{fadeInFrames[(int)(f * (fadeInFrames.Count - 1))]}";
			Console.WriteLine( $"fundido: {fadingSum / (double)Math.Max( frame, 1 ):0.0} instancias fundiéndose por cuadro de media (máx. {maxFading}); " +
				$"entradas medidas {fadeInFrames.Count}: cuadros hasta 255 mín. {q( 0 )} / mediana {q( 0.5 )} / máx. {q( 1 )} a {fps} cuadros/s " +
				$"(juego: 16 pasos = {16f / 30f * fps:0} cuadros); semihuecos {semiHoles} instancia-cuadro; LOD no opaco bajo un detalle que se funde: {lodsNotOpaque}" );
		}
	}

	/// <summary>Como imprime <c>RwV3</c> la herramienta nuestra: <c>(x, y, z)</c> con el formato por defecto de float.</summary>
	static string V( Vector3 v ) => $"({v.x}, {v.y}, {v.z})";

	static float Fl( string s ) => float.Parse( s, CultureInfo.InvariantCulture );

	/// <summary>Cajas de COL por nombre de modelo con el lector del fork (el primero gana), de los .col de los IMG.</summary>
	static Dictionary<string, Fork.ModelBounds> ReadForkBounds( List<Fork.ImgArchive> imgs )
	{
		var result = new Dictionary<string, Fork.ModelBounds>( StringComparer.OrdinalIgnoreCase );
		foreach ( var img in imgs )
			foreach ( var e in img.Entries )
			{
				if ( !e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) || e.Size == 0 ) continue;
				using var ms = new MemoryStream();
				using ( var s = img.Open( e ) ) s.CopyTo( ms );
				ms.Position = 0;
				foreach ( var h in Fork.ColFile.ScanHeaders( ms ) )
				{
					var b = Fork.ColFile.ReadBounds( ms, h.Offset );
					if ( b != null ) result.TryAdd( h.Name, b.Value );
				}
			}
		return result;
	}
}
