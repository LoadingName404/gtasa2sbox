using GtaSa.Formats.Col;
using GtaSa.Formats.Img;

namespace GtaSa.Mount;

/// <summary>
/// Índice de colisiones: nombre de modelo (minúsculas, igual al del DFF) → dónde está su COL. Al montar solo se leen los
/// encabezados de 32 B de cada modelo de cada <c>.col</c> (sin tocar el contenido); el COL se lee al armar el modelo
/// (<see cref="Read"/>). Fuentes: los <c>.col</c> de <c>gta3.img</c> y <c>gta_int.img</c> y los de <c>models/**</c>
/// (<c>vehicles.col</c>, <c>weapons.col</c>…). <c>models/coll/peds.col</c> no es colisión (el juego solo lo abre para validar
/// la versión) y se salta. Los nombres no se repiten en la instalación de Steam (<c>col-survey</c>); si pasara, gana el primero.
/// El juego busca la colisión de un objeto por el nombre del modelo dentro del COL de su zona (<c>CFileLoader::LoadCollisionFile</c>);
/// sin zonas (02e) basta el nombre.
/// </summary>
static class ColIndex
{
	static string[] ImgFiles => new[] { "models/gta3.img", "models/gta_int.img" };

	/// <summary>
	/// Dónde está el COL de un modelo: archivo de la instalación, posición del encabezado y tamaño total, y sus cajas
	/// envolventes (las lee el escaneo junto con el encabezado; las usa el mundo de la 02e: sectores y distancia de dibujo).
	/// </summary>
	public readonly struct Location
	{
		public readonly string File;
		public readonly long Offset, Size;
		public readonly ColBounds? Bounds;
		public Location( string file, long offset, long size, ColBounds? bounds ) { File = file; Offset = offset; Size = size; Bounds = bounds; }
	}

	// No readonly: el hotload conserva los readonly viejos (LECCIONES_NFSC.md §5.4).
	static Dictionary<string, Location> _byName = new();

	public static int Count => _byName.Count;

	public static bool TryGet( string model, out Location loc ) => _byName.TryGetValue( model.ToLowerInvariant(), out loc );

	/// <summary>Cajas envolventes del COL de un modelo (02e), o null si no tiene COL.</summary>
	public static ColBounds? Bounds( string model ) => TryGet( model, out var loc ) ? loc.Bounds : null;

	public static int Register( MountContext context, BaseFileSystem fs )
	{
		_byName = new Dictionary<string, Location>();

		foreach ( var imgPath in ImgFiles )
		{
			if ( !fs.FileExists( imgPath ) ) continue;
			try
			{
				using var stream = fs.OpenRead( imgPath );
				using var img = new ImgArchive( stream, leaveOpen: true );
				foreach ( var e in img.Entries )
					if ( e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) )
						ScanFile( stream, imgPath, e.Offset, e.Size, e.Name, context );
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				context.AddError( $"{imgPath}: {e.Message}" );
			}
		}

		if ( fs.DirectoryExists( "models" ) )
		{
			foreach ( var rel in fs.FindFile( "models", "*.col", true ) )
			{
				var path = "models/" + rel.Replace( '\\', '/' ).TrimStart( '/' );
				if ( System.IO.Path.GetFileName( path ).Equals( "peds.col", StringComparison.OrdinalIgnoreCase ) ) continue;
				try
				{
					using var stream = fs.OpenRead( path );
					ScanFile( stream, path, 0, stream.Length, path, context );
				}
				catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
				{
					context.AddError( $"{path}: {e.Message}" );
				}
			}
		}
		return _byName.Count;
	}

	/// <summary>
	/// Recorre los modelos de un archivo COL leyendo solo sus encabezados y cajas envolventes (72 B: 02e) y se detiene en el
	/// relleno final.
	/// </summary>
	static void ScanFile( Stream stream, string file, long start, long length, string label, MountContext context )
	{
		var header = new byte[ColFile.HeaderAndBoundsSize];
		long pos = 0;
		while ( pos + 32 <= length )
		{
			stream.Seek( start + pos, SeekOrigin.Begin );
			var want = (int)Math.Min( header.Length, length - pos );
			Array.Clear( header );
			var got = 0;
			while ( got < want )
			{
				var n = stream.Read( header, got, want - got );
				if ( n <= 0 ) throw new InvalidDataException( $"{file} truncado." );
				got += n;
			}
			var h = ColFile.ReadHeader( header, 0 );
			if ( h == null ) break;
			if ( pos + h.Value.Size > length )
			{
				context.AddError( $"{label}: el modelo '{h.Value.Name}' no cabe en el archivo." );
				break;
			}
			// Nombre ya registrado: gana el primero.
			var bounds = h.Value.Size >= ColFile.HeaderAndBoundsSize ? ColFile.ReadBounds( header, 0 ) : null;
			_byName.TryAdd( h.Value.Name.ToLowerInvariant(), new Location( file, start + pos, h.Value.Size, bounds ) );
			pos += h.Value.Size;
		}
	}

	/// <summary>Lee y decodifica el COL de un modelo. Null si no hay COL para ese nombre o si está dañado (queda en el log).</summary>
	public static ColModel Read( BaseFileSystem fs, string model )
	{
		if ( !TryGet( model, out var loc ) ) return null;
		try
		{
			var data = DffModelLoader.ReadBytes( fs, loc.File, loc.Offset, loc.Size );
			// El trozo leído es un solo modelo: su encabezado está en 0.
			var h = ColFile.ReadHeader( data, 0 ) ?? throw new InvalidDataException( "encabezado COL inválido" );
			return ColFile.ParseModel( data, h );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			Log.Warning( $"[gtasa] colisión de {model}: {e.Message}" );
			return null;
		}
	}
}
