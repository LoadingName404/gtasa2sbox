using GtaSa.Formats.Img;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;
using MapInstance = GtaSa.Formats.Map.MapInstance;

namespace GtaSa.Mount;

/// <summary>
/// <see cref="IGameFiles"/> del mount (tarea 02e): archivos sueltos de la instalación por el <c>BaseFileSystem</c> de solo
/// lectura y las entradas de <c>gta3.img</c> / <c>gta_int.img</c> por su directorio (leído una vez; el contenido se lee por
/// offset al pedirlo).
/// </summary>
sealed class MountGameFiles : IGameFiles
{
	static string[] ImgFiles => new[] { "models/gta3.img", "models/gta_int.img" };

	readonly BaseFileSystem _fs;
	readonly List<string> _names = new();
	readonly Dictionary<string, (string File, long Offset, long Size)> _entries = new( StringComparer.OrdinalIgnoreCase );

	public MountGameFiles( BaseFileSystem fs )
	{
		_fs = fs;
		foreach ( var imgPath in ImgFiles )
		{
			if ( !fs.FileExists( imgPath ) ) continue;
			using var stream = fs.OpenRead( imgPath );
			using var img = new ImgArchive( stream, leaveOpen: true );
			foreach ( var e in img.Entries )
			{
				// Como el juego: el primer IMG que tiene el nombre gana.
				if ( _entries.TryAdd( e.Name, (imgPath, e.Offset, e.Size) ) ) _names.Add( e.Name );
			}
		}
	}

	public byte[] ReadFile( string path ) => _fs.FileExists( path ) ? _fs.ReadAllBytes( path ).ToArray() : null;

	public IEnumerable<string> ImgEntryNames => _names;

	public byte[] ReadImgEntry( string name ) =>
		_entries.TryGetValue( name, out var e ) ? DffModelLoader.ReadBytes( _fs, e.File, e.Offset, e.Size ) : null;

	/// <summary>Tamaño de una entrada del IMG (0 si no está): lo que cuenta la memoria de streaming del juego.</summary>
	public long EntrySize( string name ) => _entries.TryGetValue( name, out var e ) ? e.Size : 0;
}

/// <summary>
/// El mapa del juego para el mount (tarea 02e): <see cref="MapData"/> (<c>gta.dat</c> + IDE + IPL de texto y binarios), leído
/// una vez y solo cuando alguien lo pide (la escena de San Andreas), no al montar: el menú de mapas no lo necesita. ~0,5 s.
/// Se vuelve a leer si el mount se montó de nuevo con otro sistema de archivos (hotload). APIs para la escena y, más
/// adelante, el streamer y las subtareas del mapa (02h–02l).
/// </summary>
public static class GtaMap
{
	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static object _gate = new();
	static MapData _map;
	static BaseFileSystem _mapFs;
	static MountGameFiles _files;

	/// <summary>El mapa si ya se leyó, o null.</summary>
	public static MapData Current => _map;

	/// <summary>Lee el mapa (bloquea; la primera vez ~0,5 s). Null si el mount no está montado o los datos fallan (queda en el log).</summary>
	public static MapData Get()
	{
		var fs = GtaSaMount.Current?.FileSystem;
		if ( fs == null ) return null;
		lock ( _gate )
		{
			if ( _map != null && _mapFs == fs ) return _map;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			try
			{
				var files = new MountGameFiles( fs );
				var map = MapData.Load( files );
				foreach ( var f in map.MissingFiles ) Log.Warning( $"[gtasa] mapa: falta {f}" );
				Log.Info( $"[gtasa] mapa leído: {map.Objects.Count} definiciones, {map.Ipls.Count} IPL, {map.Instances.Count} instancias en {sw.ElapsedMilliseconds} ms" );
				_map = map;
				_mapFs = fs;
				_files = files;
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				Log.Warning( $"[gtasa] no se pudo leer el mapa: {e.Message}" );
				_map = null;
			}
			return _map;
		}
	}

	/// <summary><see cref="Get"/> en un hilo de trabajo.</summary>
	public static async Task<MapData> LoadAsync()
	{
		if ( _map != null && _mapFs == GtaSaMount.Current?.FileSystem ) return _map;
		await GameTask.WorkerThread();
		return Get();
	}

	/// <summary>Tamaño en el IMG de <c>nombre.dff</c> o <c>nombre.txd</c> (0 si no está o el mapa no se leyó).</summary>
	public static long ImgEntrySize( string name ) => _files?.EntrySize( name ) ?? 0;

	/// <summary>02o: un archivo suelto de la instalación (<c>data/object.dat</c>…), o null si no está o el mapa no se leyó.</summary>
	public static byte[] ReadFile( string path ) => _files?.ReadFile( path );

	/// <summary>02o: una entrada de <c>gta3.img</c>/<c>gta_int.img</c> (<c>nombre.dff</c>…), o null si no está o el mapa no se leyó.</summary>
	public static byte[] ReadImgEntry( string name ) => _files?.ReadImgEntry( name );

	/// <summary>Recurso del modelo de una definición del IDE (<see cref="DffIndex"/>).</summary>
	public static string ModelPath( string model ) => $"mount://gtasa/models/{model.ToLowerInvariant()}.vmdl";

	/// <summary>
	/// Transformación de s&amp;box de una instancia: posición en pulgadas y la rotación que le da el juego
	/// (<see cref="WorldRules.EntityRotation"/>). Cada instancia va en su posición con el modelo centrado en su origen, así la
	/// precisión no depende de lo lejos que esté del centro del mapa (~3 km).
	/// </summary>
	public static Transform InstanceTransform( MapInstance mi ) =>
		new( GtaSpaceSbox.ToSbox( mi.Inst.Pos ), GtaSpaceSbox.ToSbox( WorldRules.EntityRotation( mi.Inst ) ) );
}
