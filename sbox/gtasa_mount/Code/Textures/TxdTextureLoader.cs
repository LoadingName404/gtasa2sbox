using System.Collections.Concurrent;
using GtaSa.Formats.Txd;

namespace GtaSa.Mount;

/// <summary>
/// Cargador de una textura de un TXD: <c>mount://gtasa/txd/&lt;txd&gt;/&lt;textura&gt;.vtex</c>. Al montar solo se registra el
/// nombre (<see cref="TxdIndex"/>); aquí, al pedirla, se lee el TXD de su archivo, se busca la textura y se sube.
/// </summary>
/// <param name="file">Ruta relativa a la instalación del archivo que contiene el TXD (un IMG o un .txd suelto).</param>
/// <param name="offset">Posición del TXD dentro del archivo (0 si es suelto).</param>
/// <param name="length">Tamaño del TXD en bytes.</param>
/// <param name="txdName">Nombre del TXD (para los mensajes).</param>
/// <param name="textureName">Nombre de la textura dentro del TXD.</param>
/// <remarks>
/// Tarea 02k: <see cref="Texture.Load"/> llega aquí en el hilo principal. Para no leer, parsear y decodificar el TXD ahí (picos de
/// hasta 30 ms al cruzar el mapa), quien sabe qué texturas va a pedir las prepara antes en un hilo de trabajo
/// (<see cref="PrepareAhead"/>, el cargador de modelos) y aquí solo se sube lo preparado.
/// </remarks>
public sealed class TxdTextureLoader( string file, long offset, long length, string txdName, string textureName ) : ResourceLoader<GtaSaMount>
{
	/// <summary>Píxeles listos para subir (mips del más chico al más grande).</summary>
	sealed record Prepared( int Width, int Height, ImageFormat Format, int Mips, byte[] Data );

	// Clave "txd/textura" en minúsculas. No readonly: el hotload conserva los readonly viejos (LECCIONES_NFSC.md §5.4).
	static ConcurrentDictionary<string, Prepared> _prepared = new();
	static ConcurrentDictionary<string, byte> _created = new();
	/// <summary>Tope de texturas preparadas sin subir (si nadie las pide, p. ej. por la caché de materiales, no se acumulan).</summary>
	const int MaxPrepared = 256;

	static string Key( string txd, string texture ) => $"{System.IO.Path.GetFileNameWithoutExtension( txd )}/{texture}".ToLowerInvariant();

	protected override object Load()
	{
		var key = Key( txdName, textureName );
		if ( _prepared.TryRemove( key, out var ready ) )
		{
			_created[key] = 0;
			return Finish( ready, Path );
		}

		var tex = TxdFile.Parse( ReadBytes( Host.FileSystem, file, offset, length, txdName ) ).Find( textureName );
		if ( tex == null )
		{
			Log.Warning( $"[gtasa] {txdName}: no tiene la textura '{textureName}'" );
			return null;
		}
		_created[key] = 0;
		return Create( tex, Path );
	}

	static byte[] ReadBytes( BaseFileSystem fs, string file, long offset, long length, string txdName )
	{
		var data = new byte[length];
		using var stream = fs.OpenRead( file );
		stream.Seek( offset, SeekOrigin.Begin );
		var got = 0;
		while ( got < data.Length )
		{
			var n = stream.Read( data, got, data.Length - got );
			if ( n <= 0 ) throw new InvalidDataException( $"{file} truncado leyendo {txdName}." );
			got += n;
		}
		return data;
	}

	/// <summary>
	/// 02k, en un hilo de trabajo: lee cada TXD una vez y decodifica las texturas pedidas (pares TXD sin extensión, textura) que
	/// todavía no se subieron, para que el <see cref="Load"/> del hilo principal solo las suba. TXD null o desconocido: se saltea.
	/// </summary>
	public static void PrepareAhead( BaseFileSystem fs, IEnumerable<(string Txd, string Texture)> wanted )
	{
		if ( _prepared.Count >= MaxPrepared ) _prepared.Clear();
		foreach ( var group in wanted.Where( w => !string.IsNullOrEmpty( w.Txd ) && !string.IsNullOrEmpty( w.Texture ) ).GroupBy( w => w.Txd.ToLowerInvariant() ) )
		{
			var todo = group.Select( w => w.Texture ).Distinct( StringComparer.OrdinalIgnoreCase )
				.Where( t => !_created.ContainsKey( Key( group.Key, t ) ) && !_prepared.ContainsKey( Key( group.Key, t ) ) ).ToList();
			if ( todo.Count == 0 || !TxdIndex.TryGetLocation( group.Key, out var loc ) ) continue;
			var txd = TxdFile.Parse( ReadBytes( fs, loc.File, loc.Offset, loc.Size, group.Key ) );
			foreach ( var t in todo )
			{
				var tex = txd.Find( t );
				if ( tex != null ) _prepared.TryAdd( Key( group.Key, t ), Prepare( tex ) );
			}
		}
	}

	/// <summary>
	/// Textura de s&amp;box desde una textura de TXD. DXT1/3/5 se suben comprimidos; el resto (888, 8888, 565, 1555,
	/// 4444, L8, paletizados, DXT2/4) se convierten a BGRA8888 mip a mip.
	/// </summary>
	public static Texture Create( TxdTexture tex, string name ) => Finish( Prepare( tex ), name );

	/// <summary>La conversión de <see cref="Create"/> sin crear la textura (cualquier hilo).</summary>
	static Prepared Prepare( TxdTexture tex )
	{
		ImageFormat format;
		switch ( tex.PixelFormat )
		{
			case TxdPixelFormat.Dxt1: format = ImageFormat.DXT1; break;
			case TxdPixelFormat.Dxt3: format = ImageFormat.DXT3; break;
			case TxdPixelFormat.Dxt5: format = ImageFormat.DXT5; break;
			default: format = ImageFormat.BGRA8888; break;
		}

		var mips = tex.LevelCount;
		var levels = new byte[mips][];
		for ( var i = 0; i < mips; i++ )
		{
			if ( format == ImageFormat.BGRA8888 ) levels[i] = tex.DecodeBgra( i );
			else
			{
				var size = tex.LevelByteSize( i );
				levels[i] = tex.Levels[i].Length == size ? tex.Levels[i] : tex.Levels[i].Take( size ).ToArray();
			}
		}

		return new Prepared( tex.Width, tex.Height, format, mips, SmallestMipFirst( levels ) );
	}

	static Texture Finish( Prepared p, string name ) =>
		Texture.Create( p.Width, p.Height, p.Format )
			.WithName( name )
			.WithData( p.Data )
			.WithMips( p.Mips )
			.WithStaticUsage()
			.Finish();

	/// <summary>
	/// <c>WithMips( n &gt; 1 )</c> espera los mips del más chico al más grande; el TXD los trae del más grande al más
	/// chico (<c>LECCIONES_NFSC.md</c> §3.1).
	/// </summary>
	static byte[] SmallestMipFirst( byte[][] levels )
	{
		if ( levels.Length == 1 ) return levels[0];
		var total = 0;
		foreach ( var l in levels ) total += l.Length;
		var output = new byte[total];
		var dst = 0;
		for ( var i = levels.Length - 1; i >= 0; i-- )
		{
			Array.Copy( levels[i], 0, output, dst, levels[i].Length );
			dst += levels[i].Length;
		}
		return output;
	}
}
