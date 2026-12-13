namespace GtaSa.Mount;

/// <summary>
/// Mount de Grand Theft Auto: San Andreas (PC). Lee la instalación de Steam (AppID 12120) por
/// <c>InitializeContext.GetFileSystem</c>: solo lectura, rutas relativas a la carpeta del juego.
/// Los recursos se registran como <c>mount://gtasa/...</c>; se arman al pedirlos, no al montar.
/// </summary>
public sealed class GtaSaMount : BaseGameMount
{
	/// <summary>GTA San Andreas en Steam.</summary>
	const long GtaSaAppId = 12120;

	public override string Ident => "gtasa";
	public override string Title => "Grand Theft Auto: San Andreas";

	// (verificar) Con el AppID, s&box puede mostrar el arte del juego en el menú de mounts.
	public override long? SteamAppId => GtaSaAppId;

	internal BaseFileSystem FileSystem { get; private set; }

	/// <summary>El mount activo, para los componentes y cargadores del mount.</summary>
	public static GtaSaMount Current { get; private set; }

	protected override void Initialize( InitializeContext context )
	{
		// TODO (tarea 02): copias que no son de Steam por junction en un anfitrión (LECCIONES_NFSC.md §2.2).
		if ( !context.IsAppInstalled( GtaSaAppId ) )
			return;

		FileSystem = context.GetFileSystem( GtaSaAppId );
		IsInstalled = FileSystem?.FileExists( "models/gta3.img" ) ?? false;
	}

	protected override Task Mount( MountContext context )
	{
		Log.Info( $"[gtasa] Montando GTA SA. Ejecutable: {DetectExecutable()}" );

		// Shaders del mundo (02f) y del cielo (02g): NO se compilan aquí. Montar pasa en el menú y la compilación no debe
		// cruzar a la partida (MountShader): se compilan al pedirlos la escena (DffModelLoader, GtaTimeOfDay).

		// Flags de render y TXD de los IDE (02f, para los materiales). Antes de los modelos.
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var defs = IdeModelInfo.Load( context, FileSystem );
		Log.Info( $"[gtasa] {defs} modelos del IDE leídos en {sw.ElapsedMilliseconds} ms" );

		// Texturas (02a): solo el índice de nombres; se decodifican al pedirlas (mount://gtasa/txd/<txd>/<textura>.vtex).
		sw.Restart();
		var textures = TxdIndex.Register( context, FileSystem );
		Log.Info( $"[gtasa] {textures} texturas de TXD registradas en {sw.ElapsedMilliseconds} ms" );

		// Modelos (02b): solo los nombres de los DFF; se arman al pedirlos (mount://gtasa/models/<modelo>.vmdl). Van
		// después de las texturas: los materiales buscan su TXD en TxdIndex.
		sw.Restart();
		var models = DffIndex.Register( context, FileSystem );
		Log.Info( $"[gtasa] {models} modelos de DFF registrados en {sw.ElapsedMilliseconds} ms" );

		// Colisión (02c): tabla de superficies del juego (surfinfo.dat) y el índice de los COL por nombre de modelo. La
		// colisión va en el mismo Model que el render (DffModelLoader), así que se registra antes de pedir ningún modelo.
		sw.Restart();
		var surfaces = GtaSurfaces.Load( context, FileSystem );
		var cols = ColIndex.Register( context, FileSystem );
		Log.Info( $"[gtasa] {surfaces} superficies y {cols} colisiones registradas en {sw.ElapsedMilliseconds} ms" );

		// Hora y clima (02g): timecyc.dat y cajas tcyc de los IPL.
		sw.Restart();
		var boxes = GtaWeatherData.Load( context, FileSystem );
		Log.Info( $"[gtasa] timecyc.dat y {boxes} cajas tcyc leídos en {sw.ElapsedMilliseconds} ms" );

		// Agua (02h): water.dat.
		sw.Restart();
		var water = GtaWaterData.Load( context, FileSystem );
		Log.Info( $"[gtasa] water.dat: {water} polígonos de agua leídos en {sw.ElapsedMilliseconds} ms" );

		// Escena (02e): San Andreas en la pantalla de mapas de s&box (mount://gtasa/maps/sanandreas.scene). El mapa (IDE/IPL)
		// se lee al cargarla, no aquí.
		context.Add( ResourceType.Scene, SanAndreasScene.ResourcePath, new SanAndreasScene() );

		// Fase siguiente: prefabs.

		Current = this;
		IsMounted = true;
		return Task.CompletedTask;
	}

	/// <summary>Qué ejecutable hay: la versión de Steam nueva usa gta-sa.exe; la 1.0 usa gta_sa.exe.</summary>
	string DetectExecutable()
	{
		if ( FileSystem.FileExists( "gta-sa.exe" ) ) return "gta-sa.exe (Steam)";
		if ( FileSystem.FileExists( "gta_sa.exe" ) ) return "gta_sa.exe (1.0/1.01)";
		return "desconocido";
	}
}
