// Consola para volcar y validar los formatos de GTA SA sin abrir s&box. Usa la misma biblioteca que el mount.
// Solo lee la instalación del juego; las salidas van a extracted/.

const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

if ( args.Length == 0 )
{
	Console.WriteLine( "GtaSaTool <comando> [args]" );
	Console.WriteLine( "  info [carpeta del juego]   muestra qué archivos clave hay" );
	Console.WriteLine( "  img-list <ruta.img>        lista entradas (nombre, offset, tamaño)" );
	Console.WriteLine( "  img-extract <img> <nombre> <salida>   extrae una entrada (salida dentro de extracted/)" );
	Console.WriteLine( "  txd-export <ruta.txd | img:nombre.txd> [salida]   texturas a PNG en extracted/txd/<txd>/" );
	Console.WriteLine( "  txd-survey [carpeta del juego] [--nodecode]   recorre todos los TXD, cuenta formatos y errores" );
	Console.WriteLine( "  dff-survey [carpeta del juego]   recorre todos los DFF: errores, versiones, extensiones, sentido de triángulos" );
	Console.WriteLine( "  dff-dump <ruta.dff | img:nombre.dff>   frames, atómicos, geometrías, materiales y 2DFX" );
	Console.WriteLine( "  dff-hash <ruta.dff | img:nombre.dff> ...   MD5 por geometría (para validar contra DragonFF)" );
	Console.WriteLine( "  col-survey [carpeta del juego]   recorre todos los COL: errores, versiones, materiales, sentido de las caras" );
	Console.WriteLine( "  col-dump <ruta.col | img:nombre.col> [modelo]   modelos de un COL (con modelo: esferas, cajas y triángulos)" );
	Console.WriteLine( "  col-hash <ruta.col | img:nombre.col> ...   MD5 por bloque de cada modelo (para validar contra DragonFF)" );
	Console.WriteLine( "  map-census [carpeta del juego] [--list] [--tsv extracted/..]   gta.dat + IDE + IPL (texto y binarios): instancias, modelos sin DFF/TXD, LOD rotos" );
	Console.WriteLine( "  surf-dump [carpeta del juego]   surfinfo.dat + surfaud.dat + surface.dat" );
	Console.WriteLine( "  render-survey [carpeta del juego] [--ejemplos]   flags de render del IDE, materiales y alfa de texturas (shader del mundo)" );
	Console.WriteLine( "  timecyc-dump [carpeta del juego] [--archivo timecycp.dat] [--tsv extracted/..] [--fila clima,hora]   timecyc.dat: avisos, resumen y valores del sscanf" );
	Console.WriteLine( "  timecyc-sim [carpeta del juego] [--clima N] [--pos x,y,z] [--cada minutos]   simula un día: reloj, clima, timecyc y cielo (port de la 02g)" );
	Console.WriteLine( "  world-zone [carpeta del juego] [--radio m] [--cerca m] [--pos x,y]   escena de San Andreas (02e): spawn, instancias cercanas y suelo bajo el spawn" );
	Console.WriteLine( "  world-stream [carpeta del juego] [--hasta x,y] [--vel m/s] [--modelos-s n] [--fov g] [--farclip m] [--hora h] [--cada m]   streaming y LOD (02e paso 2): recorrido simulado desde Grove Street" );
	Console.WriteLine( "  water-dump [carpeta del juego] [--archivo water1.dat] [--pos x,y] [--hora-ms n] [--tsv extracted/..]   water.dat (02h): polígonos, niveles de agua, olas y geometría" );
	Console.WriteLine( "  fx2d-census [carpeta del juego] [--hora h] [--tsv extracted/..]   luces 2DFX (02i): tipos de destello, banderas, texturas de corona y cuáles prenden a una hora" );
	Console.WriteLine( "  enex-census [carpeta del juego] [--lista]   entradas/salidas de interiores (02j): pares, destinos, áreas con objetos y costo del layout de un interior" );
	Console.WriteLine( "  objects [carpeta del juego] [--tsv extracted/..] [--lista] [--modelo nombre] [--pos x,y --radio m]   object.dat (02o): objetos dinámicos, efectos de daño, instancias del mapa y Breakable PLG" );
	Console.WriteLine( "  plants-census [carpeta del juego] [--pos x,y,z] [--lista]   vegetación procedural (02l): plants.dat, procobj.dat, y el campo de plantas y objetos alrededor de un punto" );
	return 0;
}

switch ( args[0] )
{
	case "info":
	{
		var dir = args.Length > 1 ? args[1] : DefaultGameDir;
		foreach ( var f in new[] { "gta-sa.exe", "gta_sa.exe", "models/gta3.img", "models/gta_int.img", "models/player.img", "anim/ped.ifp", "data/gta.dat" } )
		{
			var p = Path.Combine( dir, f );
			Console.WriteLine( File.Exists( p ) ? $"{f,-22} {new FileInfo( p ).Length,14:N0} B" : $"{f,-22} (no está)" );
		}
		return 0;
	}
	case "img-list": return ImgCommands.List( args[1..] );
	case "img-extract": return ImgCommands.Extract( args[1..] );
	case "txd-export": return TxdCommands.Export( args[1..] );
	case "txd-hash": return TxdCommands.Hash( args[1..] );
	case "txd-survey": return TxdCommands.Survey( args[1..] );
	case "dff-survey": return DffCommands.Survey( args[1..] );
	case "dff-dump": return DffCommands.Dump( args[1..] );
	case "dff-hash": return DffCommands.Hash( args[1..] );
	case "col-survey": return ColCommands.Survey( args[1..] );
	case "col-dump": return ColCommands.Dump( args[1..] );
	case "col-hash": return ColCommands.Hash( args[1..] );
	case "map-census": return MapCommands.Census( args[1..] );
	case "map-hash": return MapCommands.Hash( args[1..] );
	case "surf-dump": return ColCommands.SurfDump( args[1..] );
	case "render-survey": return RenderCommands.Survey( args[1..] );
	case "timecyc-dump": return TimeCycCommands.Dump( args[1..] );
	case "timecyc-sim": return TimeCycCommands.Sim( args[1..] );
	case "water-dump": return WaterCommands.Dump( args[1..] );
	case "enex-census": return InteriorCommands.Census( args[1..] );
	case "plants-census": return PlantCommands.Census( args[1..] );
	case "objects": return ObjectCommands.Census( args[1..] );
	case "breakable-hash": return ObjectCommands.BreakableHash( args[1..] );
	case "fx2d-census": return Fx2dCommands.Census( args[1..] );
	case "world-zone": return WorldCommands.Zone( args[1..] );
	case "world-stream": return StreamCommands.Stream( args[1..] );
	default:
		Console.Error.WriteLine( $"Comando desconocido: {args[0]}" );
		return 1;
}
