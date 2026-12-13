using GtaSa.Formats.Img;
using GtaSa.Formats.Txd;

namespace GtaSa.Mount;

/// <summary>
/// Índice de texturas de los TXD de la instalación: <c>txd/&lt;txd&gt;/&lt;textura&gt;</c> (todo en minúsculas, el TXD sin
/// extensión). Lee solo cabeceras (nombre, tamaño, formato); los píxeles se leen al pedir la textura
/// (<see cref="TxdTextureLoader"/>). Fuentes: <c>gta3.img</c>, <c>gta_int.img</c>, <c>player.img</c> y los
/// <c>models/**/*.txd</c> sueltos. Si un TXD se repite gana el primero.
/// </summary>
static class TxdIndex
{
	static readonly string[] ImgFiles = { "models/gta3.img", "models/gta_int.img", "models/player.img" };

	// API mínima para los modelos (02b): qué texturas hay en cada TXD y si tienen alfa. Se rellena en Register (los
	// campos no son readonly: el hotload conserva los readonly viejos, LECCIONES_NFSC.md §5.4).
	static Dictionary<string, bool> _alpha = new();
	static Dictionary<string, string> _firstTxd = new();
	// API mínima para la 02k (leer un TXD entero en un hilo de trabajo, TxdTextureLoader.PrepareAhead): dónde está cada TXD.
	static Dictionary<string, (string File, long Offset, long Size)> _location = new();

	/// <summary>Dónde está el TXD (nombre sin extensión, minúsculas): archivo de la instalación, posición y tamaño.</summary>
	public static bool TryGetLocation( string txd, out (string File, long Offset, long Size) location ) =>
		_location.TryGetValue( txd.ToLowerInvariant(), out location );

	/// <summary>¿Está la textura en ese TXD? (nombres sin extensión, sin distinguir mayúsculas). Devuelve si tiene alfa.</summary>
	public static bool TryGet( string txd, string texture, out bool hasAlpha ) =>
		_alpha.TryGetValue( $"{txd}/{texture}".ToLowerInvariant(), out hasAlpha );

	/// <summary>El primer TXD registrado que tiene esa textura (en el orden del índice), o null.</summary>
	public static string FirstTxdWith( string texture ) => _firstTxd.GetValueOrDefault( texture.ToLowerInvariant() );

	public static int Register( MountContext context, BaseFileSystem fs )
	{
		_alpha = new Dictionary<string, bool>();
		_firstTxd = new Dictionary<string, string>();
		_location = new Dictionary<string, (string, long, long)>();
		var txds = new HashSet<string>();
		var count = 0;

		foreach ( var imgPath in ImgFiles )
		{
			if ( !fs.FileExists( imgPath ) ) continue;
			try
			{
				using var stream = fs.OpenRead( imgPath );
				using var img = new ImgArchive( stream, leaveOpen: true );
				foreach ( var e in img.Entries )
				{
					if ( !e.Name.EndsWith( ".txd", StringComparison.OrdinalIgnoreCase ) ) continue;
					count += RegisterTxd( context, stream, e.Name, imgPath, e.Offset, e.Size, txds );
				}
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				context.AddError( $"{imgPath}: {e.Message}" );
			}
		}

		if ( fs.DirectoryExists( "models" ) )
		{
			foreach ( var rel in fs.FindFile( "models", "*.txd", true ) )
			{
				var path = "models/" + rel.Replace( '\\', '/' ).TrimStart( '/' );
				try
				{
					using var stream = fs.OpenRead( path );
					count += RegisterTxd( context, stream, System.IO.Path.GetFileName( path ), path, 0, stream.Length, txds );
				}
				catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
				{
					context.AddError( $"{path}: {e.Message}" );
				}
			}
		}

		return count;
	}

	static int RegisterTxd( MountContext context, Stream stream, string fileName, string file, long offset, long size, HashSet<string> txds )
	{
		var txdName = System.IO.Path.GetFileNameWithoutExtension( fileName ).ToLowerInvariant();
		if ( !txds.Add( txdName ) ) return 0;

		List<TxdTextureInfo> infos;
		try { infos = TxdFile.ReadIndex( stream, offset, size ); }
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			context.AddError( $"{file}:{fileName}: {e.Message}" );
			return 0;
		}

		var names = new HashSet<string>();
		var n = 0;
		_location[txdName] = (file, offset, size);
		foreach ( var info in infos )
		{
			var tex = info.Name.ToLowerInvariant();
			if ( !names.Add( tex ) ) continue;
			context.Add( ResourceType.Texture, $"txd/{txdName}/{tex}", new TxdTextureLoader( file, offset, size, fileName, info.Name ) );
			_alpha[$"{txdName}/{tex}"] = info.HasAlpha;
			_firstTxd.TryAdd( tex, txdName );
			n++;
		}
		return n;
	}
}
