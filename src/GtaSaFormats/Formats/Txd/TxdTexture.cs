using System;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Txd;

/// <summary>Formato de los píxeles tal como están guardados en el TXD (antes de convertir).</summary>
public enum TxdPixelFormat
{
	Dxt1, Dxt2, Dxt3, Dxt4, Dxt5,
	/// <summary>32 bit, B G R A en memoria.</summary>
	Bgra8888,
	/// <summary>32 bit, B G R X (sin alfa; el byte X se ignora).</summary>
	Bgrx8888,
	R5G6B5, A1R5G5B5, X1R5G5B5, A4R4G4B4,
	L8, A8L8,
	/// <summary>8 bit con paleta de 256 entradas RGBA.</summary>
	Pal8,
	/// <summary>4 bit con paleta de 16 entradas RGBA (la paleta ocupa 32 entradas en el archivo).</summary>
	Pal4,
}

/// <summary>Dispositivo para el que se guardó la textura (campo de plataforma de la textura nativa).</summary>
public enum TxdPlatform : uint { D3D8 = 8, D3D9 = 9 }

/// <summary>
/// Una textura nativa de PC (D3D8 o D3D9) de un TXD. <see cref="Levels"/> guarda los mips tal cual están en el archivo
/// (el 0 es el más grande); <see cref="DecodeBgra"/> los convierte a BGRA8888.
/// </summary>
public sealed class TxdTexture
{
	public string Name { get; private set; }
	public string MaskName { get; private set; }
	public TxdPlatform Platform { get; private set; }
	public uint FilterAddressing { get; private set; }
	public int Width { get; private set; }
	public int Height { get; private set; }
	/// <summary>Bits por píxel del raster (4, 8, 16, 32).</summary>
	public int Depth { get; private set; }
	/// <summary>Campo <c>format</c> crudo de RW (tipo de píxel en 0x0F00, flags en el resto).</summary>
	public uint RasterFormat { get; private set; }
	/// <summary>En D3D9 el D3DFORMAT, en D3D8 el flag de alfa.</summary>
	public uint D3dFormat { get; private set; }
	public bool HasAlpha { get; private set; }
	public TxdPixelFormat PixelFormat { get; private set; }
	public int LevelCount { get; private set; }
	/// <summary>Paleta RGBA (4 B por entrada) o null.</summary>
	public byte[] Palette { get; private set; }
	/// <summary>Datos de cada mip tal cual en el archivo. Sin padding de filas.</summary>
	public byte[][] Levels { get => _levels; private set => _levels = value; }
	byte[][] _levels;

	public bool IsCompressed => PixelFormat >= TxdPixelFormat.Dxt1 && PixelFormat <= TxdPixelFormat.Dxt5;
	public bool IsPaletted => PixelFormat == TxdPixelFormat.Pal8 || PixelFormat == TxdPixelFormat.Pal4;

	public int LevelWidth( int level ) => Math.Max( Width >> level, 1 );
	public int LevelHeight( int level ) => Math.Max( Height >> level, 1 );

	/// <summary>Tamaño de la parte fija que va antes de la paleta y los mips (cabecera de textura + de raster).</summary>
	internal const int HeaderBytes = 4 + 4 + 32 + 32 + 16;

	/// <summary>Lee solo la cabecera (sin paleta ni píxeles). <paramref name="data"/> empieza en el contenido del Struct.</summary>
	internal static TxdTexture ParseHeader( byte[] data, int pos, int end )
	{
		if ( end - pos < HeaderBytes ) throw new InvalidDataException( "Textura nativa más corta que su cabecera." );
		var t = new TxdTexture();
		var platform = BitConverter.ToUInt32( data, pos );
		if ( platform != 8 && platform != 9 )
			throw new InvalidDataException( $"Plataforma de textura {platform} no soportada (solo D3D8/D3D9)." );
		t.Platform = (TxdPlatform)platform;
		t.FilterAddressing = BitConverter.ToUInt32( data, pos + 4 );
		t.Name = CString( data, pos + 8, 32 );
		t.MaskName = CString( data, pos + 40, 32 );

		var r = pos + 72;
		t.RasterFormat = BitConverter.ToUInt32( data, r );
		t.D3dFormat = BitConverter.ToUInt32( data, r + 4 );
		t.Width = BitConverter.ToUInt16( data, r + 8 );
		t.Height = BitConverter.ToUInt16( data, r + 10 );
		t.Depth = data[r + 12];
		t.LevelCount = data[r + 13];
		var extra = data[r + 15]; // D3D9: flags (1 alfa, 2 cubo, 4 automips, 8 comprimida); D3D8: tipo de compresión DXT

		if ( t.Width == 0 || t.Height == 0 || t.LevelCount == 0 )
			throw new InvalidDataException( $"Textura '{t.Name}' con tamaño o niveles en 0." );

		var pal8 = (t.RasterFormat & 0x2000) != 0;
		var pal4 = (t.RasterFormat & 0x4000) != 0;
		var typeBits = (t.RasterFormat >> 8) & 0xF;

		if ( t.Platform == TxdPlatform.D3D9 )
		{
			t.HasAlpha = (extra & 1) != 0;
			if ( (extra & 2) != 0 ) throw new InvalidDataException( $"Textura '{t.Name}': cubemaps no soportados." );
			if ( (extra & 8) != 0 ) t.PixelFormat = DxtFromD3d( t.D3dFormat, t.Name );
			else if ( pal8 ) t.PixelFormat = TxdPixelFormat.Pal8;
			else if ( pal4 ) t.PixelFormat = TxdPixelFormat.Pal4;
			else switch ( t.D3dFormat )
			{
				case 21: t.PixelFormat = TxdPixelFormat.Bgra8888; break;
				case 22: t.PixelFormat = TxdPixelFormat.Bgrx8888; break;
				case 23: t.PixelFormat = TxdPixelFormat.R5G6B5; break;
				case 24: t.PixelFormat = TxdPixelFormat.X1R5G5B5; break;
				case 25: t.PixelFormat = TxdPixelFormat.A1R5G5B5; break;
				case 26: t.PixelFormat = TxdPixelFormat.A4R4G4B4; break;
				case 50: t.PixelFormat = TxdPixelFormat.L8; break;
				case 51: t.PixelFormat = TxdPixelFormat.A8L8; break;
				default: t.PixelFormat = FromRasterType( typeBits, t.Name ); break;
			}
		}
		else
		{
			t.HasAlpha = t.D3dFormat != 0;
			if ( extra >= 1 && extra <= 5 ) t.PixelFormat = (TxdPixelFormat)((int)TxdPixelFormat.Dxt1 + extra - 1);
			else if ( extra != 0 ) throw new InvalidDataException( $"Textura '{t.Name}': compresión D3D8 {extra} desconocida." );
			else if ( pal8 ) t.PixelFormat = TxdPixelFormat.Pal8;
			else if ( pal4 ) t.PixelFormat = TxdPixelFormat.Pal4;
			else t.PixelFormat = FromRasterType( typeBits, t.Name );
		}
		return t;
	}

	/// <summary>Cabecera + paleta + mips. <paramref name="pos"/> y <paramref name="end"/> acotan el contenido del Struct.</summary>
	internal static TxdTexture Parse( byte[] data, int pos, int end )
	{
		var t = ParseHeader( data, pos, end );
		var p = pos + HeaderBytes;

		if ( t.PixelFormat == TxdPixelFormat.Pal8 || t.PixelFormat == TxdPixelFormat.Pal4 )
		{
			var entries = t.PixelFormat == TxdPixelFormat.Pal8 ? 256 : 32;
			if ( end - p < entries * 4 ) throw new InvalidDataException( $"Textura '{t.Name}': paleta truncada." );
			t.Palette = new byte[entries * 4];
			Array.Copy( data, p, t.Palette, 0, t.Palette.Length );
			p += t.Palette.Length;
		}

		t.Levels = new byte[t.LevelCount][];
		for ( var i = 0; i < t.LevelCount; i++ )
		{
			if ( end - p < 4 ) throw new InvalidDataException( $"Textura '{t.Name}': mip {i} sin tamaño." );
			var size = BitConverter.ToUInt32( data, p );
			p += 4;
			if ( size > (uint)(end - p) ) throw new InvalidDataException( $"Textura '{t.Name}': mip {i} ({size} B) no cabe." );
			if ( size == 0 && i > 0 )
			{
				// Los mips más chicos que un bloque DXT (1×1, 2×2) vienen con tamaño 0: se descartan junto a los siguientes.
				Array.Resize( ref t._levels, i );
				t.LevelCount = i;
				break;
			}
			var expected = ExpectedLevelSize( t.PixelFormat, t.LevelWidth( i ), t.LevelHeight( i ) );
			if ( size < expected ) throw new InvalidDataException( $"Textura '{t.Name}': mip {i} trae {size} B y necesita {expected}." );
			t.Levels[i] = new byte[size];
			Array.Copy( data, p, t.Levels[i], 0, (int)size );
			p += (int)size;
		}
		return t;
	}

	/// <summary>Bytes que ocupa el mip <paramref name="level"/> en su formato original (DXT por bloques de 4×4).</summary>
	public int LevelByteSize( int level ) => (int)ExpectedLevelSize( PixelFormat, LevelWidth( level ), LevelHeight( level ) );

	static uint ExpectedLevelSize( TxdPixelFormat f, int w, int h )
	{
		switch ( f )
		{
			case TxdPixelFormat.Dxt1: return (uint)(((w + 3) / 4) * ((h + 3) / 4) * 8);
			case TxdPixelFormat.Dxt2: case TxdPixelFormat.Dxt3: case TxdPixelFormat.Dxt4: case TxdPixelFormat.Dxt5:
				return (uint)(((w + 3) / 4) * ((h + 3) / 4) * 16);
			case TxdPixelFormat.Bgra8888: case TxdPixelFormat.Bgrx8888: return (uint)(w * h * 4);
			case TxdPixelFormat.R5G6B5: case TxdPixelFormat.A1R5G5B5: case TxdPixelFormat.X1R5G5B5:
			case TxdPixelFormat.A4R4G4B4: case TxdPixelFormat.A8L8: return (uint)(w * h * 2);
			case TxdPixelFormat.L8: case TxdPixelFormat.Pal8: return (uint)(w * h);
			case TxdPixelFormat.Pal4: return (uint)((w * h + 1) / 2);
		}
		return 0;
	}

	static TxdPixelFormat DxtFromD3d( uint d3dFormat, string name )
	{
		switch ( d3dFormat )
		{
			case 0x31545844: return TxdPixelFormat.Dxt1; // "DXT1"
			case 0x32545844: return TxdPixelFormat.Dxt2;
			case 0x33545844: return TxdPixelFormat.Dxt3;
			case 0x34545844: return TxdPixelFormat.Dxt4;
			case 0x35545844: return TxdPixelFormat.Dxt5;
		}
		throw new InvalidDataException( $"Textura '{name}': formato comprimido D3D {d3dFormat:X} desconocido." );
	}

	static TxdPixelFormat FromRasterType( uint type, string name )
	{
		switch ( type )
		{
			case 1: return TxdPixelFormat.A1R5G5B5;
			case 2: return TxdPixelFormat.R5G6B5;
			case 3: return TxdPixelFormat.A4R4G4B4;
			case 4: return TxdPixelFormat.L8;
			case 5: return TxdPixelFormat.Bgra8888;
			case 6: return TxdPixelFormat.Bgrx8888;
			case 10: return TxdPixelFormat.X1R5G5B5;
		}
		throw new InvalidDataException( $"Textura '{name}': tipo de raster {type} sin soporte." );
	}

	static string CString( byte[] d, int pos, int max )
	{
		var n = 0;
		while ( n < max && d[pos + n] != 0 ) n++;
		return Encoding.ASCII.GetString( d, pos, n );
	}

	/// <summary>Convierte el mip <paramref name="level"/> a BGRA8888 (4 B por píxel, B G R A). Sin alfa → A = 255.</summary>
	public byte[] DecodeBgra( int level = 0 )
	{
		if ( Levels == null ) throw new InvalidOperationException( "Textura sin datos (solo cabecera)." );
		if ( level < 0 || level >= LevelCount ) throw new ArgumentOutOfRangeException( nameof( level ) );
		var w = LevelWidth( level );
		var h = LevelHeight( level );
		var src = Levels[level];
		var dst = new byte[w * h * 4];
		var n = w * h;

		switch ( PixelFormat )
		{
			case TxdPixelFormat.Dxt1: Dxt.DecodeBc1( src, w, h, dst ); break;
			case TxdPixelFormat.Dxt2: case TxdPixelFormat.Dxt3: Dxt.DecodeBc2( src, w, h, dst, PixelFormat == TxdPixelFormat.Dxt2 ); break;
			case TxdPixelFormat.Dxt4: case TxdPixelFormat.Dxt5: Dxt.DecodeBc3( src, w, h, dst, PixelFormat == TxdPixelFormat.Dxt4 ); break;
			case TxdPixelFormat.Bgra8888:
				Array.Copy( src, dst, n * 4 );
				break;
			case TxdPixelFormat.Bgrx8888:
				for ( var i = 0; i < n; i++ ) { dst[i * 4] = src[i * 4]; dst[i * 4 + 1] = src[i * 4 + 1]; dst[i * 4 + 2] = src[i * 4 + 2]; dst[i * 4 + 3] = 255; }
				break;
			case TxdPixelFormat.R5G6B5:
				for ( var i = 0; i < n; i++ )
				{
					int c = src[i * 2] | (src[i * 2 + 1] << 8);
					dst[i * 4 + 2] = (byte)(((c >> 11) & 0x1F) * 255 / 31);
					dst[i * 4 + 1] = (byte)(((c >> 5) & 0x3F) * 255 / 63);
					dst[i * 4] = (byte)((c & 0x1F) * 255 / 31);
					dst[i * 4 + 3] = 255;
				}
				break;
			case TxdPixelFormat.A1R5G5B5:
			case TxdPixelFormat.X1R5G5B5:
				for ( var i = 0; i < n; i++ )
				{
					int c = src[i * 2] | (src[i * 2 + 1] << 8);
					dst[i * 4 + 2] = (byte)(((c >> 10) & 0x1F) * 255 / 31);
					dst[i * 4 + 1] = (byte)(((c >> 5) & 0x1F) * 255 / 31);
					dst[i * 4] = (byte)((c & 0x1F) * 255 / 31);
					dst[i * 4 + 3] = PixelFormat == TxdPixelFormat.A1R5G5B5 ? (byte)(((c >> 15) & 1) * 255) : (byte)255;
				}
				break;
			case TxdPixelFormat.A4R4G4B4:
				for ( var i = 0; i < n; i++ )
				{
					int c = src[i * 2] | (src[i * 2 + 1] << 8);
					dst[i * 4 + 3] = (byte)(((c >> 12) & 0xF) * 17);
					dst[i * 4 + 2] = (byte)(((c >> 8) & 0xF) * 17);
					dst[i * 4 + 1] = (byte)(((c >> 4) & 0xF) * 17);
					dst[i * 4] = (byte)((c & 0xF) * 17);
				}
				break;
			case TxdPixelFormat.L8:
				for ( var i = 0; i < n; i++ ) { var l = src[i]; dst[i * 4] = l; dst[i * 4 + 1] = l; dst[i * 4 + 2] = l; dst[i * 4 + 3] = 255; }
				break;
			case TxdPixelFormat.A8L8:
				for ( var i = 0; i < n; i++ ) { var l = src[i * 2]; dst[i * 4] = l; dst[i * 4 + 1] = l; dst[i * 4 + 2] = l; dst[i * 4 + 3] = src[i * 2 + 1]; }
				break;
			case TxdPixelFormat.Pal8:
				for ( var i = 0; i < n; i++ ) PalEntry( dst, i, src[i] );
				break;
			case TxdPixelFormat.Pal4:
				// Dos píxeles por byte, el de la parte alta primero (como DragonFF).
				for ( var i = 0; i < n; i++ )
				{
					var b = src[i >> 1];
					PalEntry( dst, i, (i & 1) == 0 ? (b >> 4) & 0xF : b & 0xF );
				}
				break;
			default: throw new InvalidDataException( $"Formato {PixelFormat} sin decodificador." );
		}
		return dst;
	}

	// La paleta está en orden R G B A; la salida es B G R A. Sin alfa en la textura, A = 255.
	void PalEntry( byte[] dst, int i, int index )
	{
		var o = index * 4;
		dst[i * 4] = Palette[o + 2];
		dst[i * 4 + 1] = Palette[o + 1];
		dst[i * 4 + 2] = Palette[o];
		dst[i * 4 + 3] = HasAlpha ? Palette[o + 3] : (byte)255;
	}
}
