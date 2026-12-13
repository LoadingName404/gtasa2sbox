using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// San Andreas como mapa de Sandbox: <c>mount://gtasa/maps/sanandreas.scene</c> (tarea 02e). Sale en la pantalla de mapas de
/// s&amp;box (Mounts → el mount de GTA SA) con el título "San Andreas" y una pantalla de carga del juego de miniatura
/// (<c>addons/menu/Code/Platform/MapsPage.razor</c> lista los <c>ResourceType.Scene</c> de cada mount habilitado). Patrón de
/// <c>nfsc2sbox</c> <c>TrackSceneLoader</c> y <c>LECCIONES_NFSC.md</c> §3.4. La escena trae:
/// <list type="bullet">
/// <item><c>SpawnPoint</c> en Grove Street frente a la casa de CJ (<see cref="SpawnChoice"/>, APROXIMACIÓN: elección de diseño).
/// Sandbox asienta al jugador en el suelo (<c>SpawnPlacement.DropToFloor</c>, hasta 26 m).</item>
/// <item><see cref="GtaTimeOfDay"/> (02g): sol, ambiente, niebla, cielo, exposición fija.</item>
/// <item><see cref="GtaWater"/> (02h): el agua de <c>water.dat</c> con las olas del juego.</item>
/// <item><see cref="GtaCoronas"/> (02i): coronas y luces 2DFX de los objetos del mapa.</item>
/// <item><see cref="GtaPlants"/> (02l): hierba, plantas y objetos procedurales (<c>plants.dat</c>, <c>procobj.dat</c>) sobre las superficies del suelo.</item>
/// <item><see cref="GtaInteriors"/> (02j): las entradas/salidas (<c>enex</c>) de los IPL como marcadores y puertas a los interiores.</item>
/// <item><see cref="GtaWorldStreamer"/>: el mundo abierto con el streaming y los LOD del juego; carga el suelo con colisión
/// alrededor del spawn antes de soltar al jugador (<c>LoadScene</c>).</item>
/// <item>Sin cámara: la trae Sandbox (ver el comentario en <see cref="BuildScene"/>).</item>
/// </list>
/// Lo que se crea aquí se guarda como <c>SceneFile</c> (propiedades serializadas); los objetos del mundo los crean los
/// componentes al cargar, en cada cliente, desde su propia instalación.
/// </summary>
public sealed class SanAndreasScene : SceneLoader<GtaSaMount>
{
	/// <summary>Ruta registrada (sin extensión): <c>mount://gtasa/maps/sanandreas.scene</c>.</summary>
	public const string ResourcePath = "maps/sanandreas";

	/// <summary>Miniatura: pantalla de carga <c>loadsc1</c> de <c>models/txd/LOADSCS.txd</c>.</summary>
	public const string ThumbnailTxd = "models/txd/LOADSCS.txd", ThumbnailTexture = "loadsc1";

	public override string Title => "San Andreas";

	/// <summary>
	/// Una textura propia, no la del recurso <c>mount://gtasa/txd/loadscs/loadsc1.vtex</c>: <c>SceneLoader</c> destruye lo que
	/// devuelve esto al apagarse (desmontar el mount en el menú), y destruir el recurso compartido dejaba al menú y a la
	/// pantalla de carga con una textura muerta (<c>ObjectDisposedException: 'Texture'</c>; el cliente se cerraba al abrir el
	/// mapa, crash 6120eb6f, 2026-12-12). Si alguien la destruye, <c>Thumbnail</c> vuelve a pedirla.
	/// </summary>
	protected override Texture GetThumbnail()
	{
		var fs = Host?.FileSystem;
		if ( fs == null || !fs.FileExists( ThumbnailTxd ) ) return null;
		try
		{
			var tex = GtaSa.Formats.Txd.TxdFile.Parse( fs.ReadAllBytes( ThumbnailTxd ).ToArray() ).Find( ThumbnailTexture );
			return tex == null ? null : TxdTextureLoader.Create( tex, $"gtasa/thumb/{ResourcePath}" );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException )
		{
			Log.Warning( $"[gtasa] miniatura de San Andreas: {e.Message}" );
			return null;
		}
	}

	protected override void BuildScene()
	{
		// El mapa se lee aquí (bloquea ~0,5 s la primera vez) para sacar el spawn de los datos (enex CARLS); sin mapa queda
		// el respaldo fijo y el streamer lo vuelve a intentar al cargar.
		var spawn = SpawnChoice.GroveStreet( GtaMap.Get() );
		var spawnSbox = GtaSpaceSbox.ToSbox( spawn.PosGta );
		var facing = GtaSpaceSbox.HeadingToSbox( spawn.Heading );
		if ( !spawn.FromData ) Log.Warning( $"[gtasa] San Andreas: no está la entrada {SpawnChoice.EntryExitName}; spawn en el punto de respaldo" );

		var root = new GameObject( true, "San Andreas" );

		var spawnGo = new GameObject( root, true, "Aparición: Grove Street" );
		spawnGo.WorldPosition = spawnSbox;
		spawnGo.WorldRotation = facing;
		spawnGo.AddComponent<SpawnPoint>();

		var time = new GameObject( root, true, "Hora y clima" ).AddComponent<GtaTimeOfDay>();
		time.Hour = 12;

		new GameObject( root, true, "Agua" ).AddComponent<GtaWater>();

		new GameObject( root, true, "Coronas y luces 2DFX" ).AddComponent<GtaCoronas>();

		new GameObject( root, true, "Interiores y entradas" ).AddComponent<GtaInteriors>();

		new GameObject( root, true, "Vegetación procedural" ).AddComponent<GtaPlants>();

		var world = new GameObject( root, true, "Mundo" ).AddComponent<GtaWorldStreamer>();
		world.SpawnGta = new Vector3( spawn.PosGta.X, spawn.PosGta.Y, spawn.PosGta.Z );

		// Sin cámara propia: Sandbox trae la suya (prioridad 1). Una cámara de la escena, aun con prioridad −100, queda como
		// Scene.Camera (visto en el editor 26.12.11) y GtaTimeOfDay y el streamer seguirían a una cámara quieta en el spawn.
	}
}
