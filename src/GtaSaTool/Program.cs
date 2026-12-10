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
	default:
		Console.Error.WriteLine( $"Comando desconocido: {args[0]}" );
		return 1;
}
