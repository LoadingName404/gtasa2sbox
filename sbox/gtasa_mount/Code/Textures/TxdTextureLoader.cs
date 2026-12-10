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
public sealed class TxdTextureLoader( string file, long offset, long length, string txdName, string textureName ) : ResourceLoader<GtaSaMount>
{
	protected override object Load()
	{
		byte[] data;
		using ( var stream = Host.FileSystem.OpenRead( file ) )
		{
			data = new byte[length];
			stream.Seek( offset, SeekOrigin.Begin );
			var got = 0;
			while ( got < data.Length )
			{
				var n = stream.Read( data, got, data.Length - got );
				if ( n <= 0 ) throw new InvalidDataException( $"{file} truncado leyendo {txdName}." );
				got += n;
			}
		}

		var tex = TxdFile.Parse( data ).Find( textureName );
		if ( tex == null )
		{
			Log.Warning( $"[gtasa] {txdName}: no tiene la textura '{textureName}'" );
			return null;
		}
		return Create( tex, Path );
	}

	/// <summary>
	/// Textura de s&amp;box desde una textura de TXD. DXT1/3/5 se suben comprimidos; el resto (888, 8888, 565, 1555,
	/// 4444, L8, paletizados, DXT2/4) se convierten a BGRA8888 mip a mip.
	/// </summary>
	public static Texture Create( TxdTexture tex, string name )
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

		return Texture.Create( tex.Width, tex.Height, format )
			.WithName( name )
			.WithData( SmallestMipFirst( levels ) )
			.WithMips( mips )
			.WithStaticUsage()
			.Finish();
	}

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
