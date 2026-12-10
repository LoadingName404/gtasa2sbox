using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Rw;

namespace GtaSa.Formats.Txd;

/// <summary>Resumen de una textura de un TXD, leído sin tocar los píxeles (para indexar al montar).</summary>
public readonly struct TxdTextureInfo
{
	public string Name { get; }
	public int Width { get; }
	public int Height { get; }
	public int Levels { get; }
	public TxdPixelFormat Format { get; }
	public bool HasAlpha { get; }

	public TxdTextureInfo( TxdTexture t )
	{
		Name = t.Name; Width = t.Width; Height = t.Height; Levels = t.LevelCount; Format = t.PixelFormat; HasAlpha = t.HasAlpha;
	}
}

/// <summary>
/// Texture Dictionary de RenderWare (chunk 0x16): <c>Struct(u16 nº texturas, u16 dispositivo)</c>, N × Texture Native
/// (0x15) y Extension. Las texturas nativas de PC son D3D8 o D3D9 (ver <see cref="TxdTexture"/>).
/// </summary>
public sealed class TxdFile
{
	/// <summary>Versión RW del chunk raíz (ver <see cref="RwChunkHeader.LibraryVersion"/>).</summary>
	public uint LibraryVersion { get; private set; }
	public IReadOnlyList<TxdTexture> Textures => _textures;
	readonly List<TxdTexture> _textures = new List<TxdTexture>();

	/// <summary>Busca por nombre, sin distinguir mayúsculas. Null si no está.</summary>
	public TxdTexture Find( string name )
	{
		foreach ( var t in _textures )
			if ( string.Equals( t.Name, name, StringComparison.OrdinalIgnoreCase ) ) return t;
		return null;
	}

	/// <summary>Lee un TXD completo (todas las texturas con sus píxeles).</summary>
	public static TxdFile Parse( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var f = new TxdFile();
		Walk( data, f, full: true, null );
		return f;
	}

	/// <summary>
	/// Lee solo las cabeceras de las texturas de un TXD que está dentro de un stream (p. ej. una entrada de un IMG):
	/// una lectura de ~110 B por textura y salto al siguiente chunk, sin cargar los píxeles.
	/// </summary>
	public static List<TxdTextureInfo> ReadIndex( Stream stream, long start, long length )
	{
		var result = new List<TxdTextureInfo>();
		var head = new byte[RwChunkHeader.Size];
		ReadAt( stream, start, head, head.Length );
		var root = RwChunkHeader.Parse( head, 0 );
		if ( root.Type != RwChunkId.TextureDictionary ) throw new InvalidDataException( $"El chunk raíz es 0x{root.Type:X}, no un Texture Dictionary (0x16)." );
		var end = Math.Min( start + RwChunkHeader.Size + root.DataSize, start + length );

		var pos = start + RwChunkHeader.Size;
		var buf = new byte[RwChunkHeader.Size * 2 + TxdTexture.HeaderBytes];
		while ( pos + RwChunkHeader.Size <= end )
		{
			ReadAt( stream, pos, head, head.Length );
			var ch = RwChunkHeader.Parse( head, 0 );
			var next = pos + RwChunkHeader.Size + ch.DataSize;
			if ( next > end ) throw new InvalidDataException( "Chunk de textura más largo que el diccionario." );
			if ( ch.Type == RwChunkId.TextureNative )
			{
				var need = (int)Math.Min( buf.Length, next - pos );
				ReadAt( stream, pos, buf, need );
				var s = RwChunkHeader.Parse( buf, RwChunkHeader.Size );
				if ( s.Type != RwChunkId.Struct ) throw new InvalidDataException( "Textura nativa sin Struct." );
				result.Add( new TxdTextureInfo( TxdTexture.ParseHeader( buf, RwChunkHeader.Size * 2, need ) ) );
			}
			pos = next;
		}
		return result;
	}

	static void ReadAt( Stream s, long pos, byte[] buf, int count )
	{
		s.Seek( pos, SeekOrigin.Begin );
		var got = 0;
		while ( got < count )
		{
			var n = s.Read( buf, got, count - got );
			if ( n <= 0 ) throw new InvalidDataException( "TXD truncado." );
			got += n;
		}
	}

	static void Walk( byte[] data, TxdFile f, bool full, object unused )
	{
		var root = RwChunkHeader.Parse( data, 0 );
		if ( root.Type != RwChunkId.TextureDictionary ) throw new InvalidDataException( $"El chunk raíz es 0x{root.Type:X}, no un Texture Dictionary (0x16)." );
		f.LibraryVersion = root.LibraryVersion;
		long end = Math.Min( (long)RwChunkHeader.Size + root.DataSize, data.Length );

		long pos = RwChunkHeader.Size;
		int declared = -1;
		while ( pos + RwChunkHeader.Size <= end )
		{
			var ch = RwChunkHeader.Parse( data, pos );
			long body = pos + RwChunkHeader.Size;
			long next = body + ch.DataSize;
			if ( next > end ) throw new InvalidDataException( "Chunk más largo que el diccionario." );
			if ( ch.Type == RwChunkId.Struct && declared < 0 && ch.DataSize >= 2 )
				declared = BitConverter.ToUInt16( data, (int)body );
			else if ( ch.Type == RwChunkId.TextureNative )
			{
				var s = RwChunkHeader.Parse( data, body );
				if ( s.Type != RwChunkId.Struct ) throw new InvalidDataException( "Textura nativa sin Struct." );
				var sBody = (int)(body + RwChunkHeader.Size);
				var sEnd = (int)Math.Min( sBody + s.DataSize, next );
				f._textures.Add( TxdTexture.Parse( data, sBody, sEnd ) );
			}
			pos = next;
		}
		if ( declared >= 0 && declared != f._textures.Count )
			throw new InvalidDataException( $"El TXD declara {declared} texturas y trae {f._textures.Count}." );
	}
}
