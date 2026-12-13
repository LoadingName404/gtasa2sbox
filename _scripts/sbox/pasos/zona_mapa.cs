// Tarea 02e: San Andreas en la pantalla de mapas, con el mundo del streamer (paso 2).
// 1) Lo que lee la pantalla de mapas (addons/menu/Code/Platform/MapsPage.razor): la escena entre los
//    GetAll( ResourceType.Scene ) del mount, sin DeveloperOnly, con título (ITitleProvider) y miniatura (IThumbnailProvider).
// 2) Carga la escena en una Scene aparte (no toca la del usuario) esperando sus tareas de carga (OnLoad del streamer:
//    LoadScene del juego) y comprueba: SpawnPoint, GtaTimeOfDay, objetos y LOD creados y suelo con colisión bajo el spawn
//    (traza como la de SpawnPlacement.DropToFloor de Sandbox), con la superficie del juego.
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sb = new System.Text.StringBuilder();
var fallos = 0;
void Check( bool ok, string msg ) { if ( !ok ) fallos++; sb.AppendLine( (ok ? "OK    " : "FALLO ") + msg ); }
const float M = 39.3701f;
const string path = "mount://gtasa/maps/sanandreas.scene";

var mount = Sandbox.Mounting.Directory.Get( "gtasa" );
var scenes = mount.GetAll( Sandbox.Mounting.ResourceType.Scene ).ToList();
var loader = scenes.FirstOrDefault( s => s.Path == path );
Check( loader != null, $"escena listada: {string.Join( ", ", scenes.Select( s => s.Path ) )}" );
if ( loader == null ) return "FALLO: " + sb;
Check( !loader.Flags.Contains( Sandbox.Mounting.ResourceFlags.DeveloperOnly ), "sin DeveloperOnly (la pantalla de mapas la muestra)" );
var title = (loader as Sandbox.Mounting.ITitleProvider)?.Title;
Check( title == "San Andreas", $"título: {title}" );
var thumb = (loader as Sandbox.Mounting.IThumbnailProvider)?.Thumbnail;
Check( thumb != null && thumb.IsValid() && thumb.Width > 0, $"miniatura: {(thumb == null ? "null" : $"{thumb.Width}x{thumb.Height}")}" );

var sw = System.Diagnostics.Stopwatch.StartNew();
var scene = new Scene();
try
{
	var loaded = await scene.LoadAsync( path, default );
	Check( loaded, $"carga de la escena ({sw.ElapsedMilliseconds} ms con LoadScene)" );
	using var push = scene.Push();

	var spawn = scene.GetAllComponents<SpawnPoint>().FirstOrDefault();
	Check( spawn != null, spawn == null ? "SpawnPoint" : $"SpawnPoint en {spawn.WorldPosition / M} m, yaw {spawn.WorldRotation.Yaw():0}" );
	Check( scene.GetAllComponents<GtaSa.Mount.GtaTimeOfDay>().Any(), "GtaTimeOfDay" );
	var world = scene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().FirstOrDefault();
	// world-stream (GtaSaTool, sin editor, far clip 800 m, FOV 70): LoadScene pide 518 modelos y dibuja 780 (595 LOD).
	Check( world != null && world.SceneLoaded && world.Objects > 0 && world.Drawn > 0 && world.LodsDrawn > 0,
		world == null ? "streamer" : $"streamer: LoadScene listo={world.SceneLoaded}, {world.ModelsLoaded} modelos ({world.MemoryMegabytes:0.0} MB del juego), " +
			$"{world.Objects} objetos, {world.Drawn} dibujados ({world.LodsDrawn} LOD), {world.Layout?.BigBuildings} edificios grandes, {world.Layout?.WithoutBounds} sin COL" );

	if ( spawn != null )
	{
		// DropToFloor: caja del jugador desde 4 pulgadas arriba hasta 1024 abajo.
		var hull = new BBox( new Vector3( -16, -16, 0 ), new Vector3( 16, 16, 72 ) );
		var from = spawn.WorldPosition + Vector3.Up * 4;
		var tr = scene.Trace.Box( hull, from, spawn.WorldPosition + Vector3.Down * 1024 ).Run();
		var ray = scene.Trace.Ray( from, spawn.WorldPosition + Vector3.Down * 1024 ).Run();
		var hit = ray.Hit ? GtaSa.Mount.CollisionSurfaces.FromTrace( ray ) : null;
		// world-zone (GtaSaTool, COL sin editor): suelo a 12,52 m, Lae2_roads89, material 4.
		Check( tr.Hit && MathF.Abs( tr.EndPosition.z / M - 12.52f ) < 0.3f,
			tr.Hit ? $"suelo bajo el spawn (caja del jugador): z = {tr.EndPosition.z / M:0.00} m, {tr.GameObject?.Name}; rayo: {ray.HitPosition.z / M:0.000} m, superficie {hit?.Name ?? "?"} ({hit?.Material})" : "suelo bajo el spawn: NADA (caería)" );
	}

	// Rotaciones: los objetos "solo rumbo" tienen el eje Z vertical; los de cuaternión completo, los del juego.
	var gos = scene.GetAllObjects( true ).Where( g => g.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ) != null && g.Tags.Has( "world" ) ).ToList();
	Check( gos.Count == world?.Objects, $"{gos.Count} GameObject con ModelRenderer y etiqueta world ({gos.Count( g => g.Components.Get<ModelRenderer>() != null )} con el renderer prendido)" );
}
finally
{
	scene.Destroy();
}
return (fallos == 0 ? "OK" : "FALLO") + $": {fallos} fallos\n" + sb;
