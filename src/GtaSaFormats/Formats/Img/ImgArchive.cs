using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Img;

/// <summary>Entrada del directorio de un IMG. Offset y tamaño en bytes (el archivo los guarda en sectores de 2048 B).</summary>
public readonly struct ImgEntry
{
	public string Name { get; }
	public long Offset { get; }
	public long Size { get; }

	public ImgEntry( string name, long offset, long size )
	{
		Name = name;
		Offset = offset;
		Size = size;
	}
}

/// <summary>
/// Lector de archivos IMG versión 2 (<c>VER2</c>) de GTA San Andreas: cabecera de 8 B ("VER2" + nº de entradas) y
/// entradas de 32 B (offset u32 en sectores, tamaño u16 en sectores, tamaño-en-archivo u16 (siempre 0 al leer, se usa
/// solo si el primero es 0), nombre de 24 B con basura tras el primer NUL). Sectores de 2048 B.
/// Solo lee el directorio al abrir; los datos se leen por entrada sin cargar el archivo entero.
/// El <see cref="Stream"/> debe ser legible y con búsqueda (<c>CanSeek</c>); la clase no lo cierra salvo con <see cref="Dispose"/>.
/// </summary>
public sealed class ImgArchive : IDisposable
{
	public const int SectorSize = 2048;
	const int EntrySize = 32;
	const int NameSize = 24;

	readonly Stream _stream;
	readonly bool _leaveOpen;
	readonly List<ImgEntry> _entries;
	readonly Dictionary<string, int> _byName;

	/// <summary>Entradas en el orden del directorio (incluye duplicados, si los hubiera).</summary>
	public IReadOnlyList<ImgEntry> Entries => _entries;

	public int Count => _entries.Count;

	public ImgArchive( Stream stream, bool leaveOpen = false )
	{
		if ( stream == null ) throw new ArgumentNullException( nameof( stream ) );
		if ( !stream.CanRead || !stream.CanSeek ) throw new ArgumentException( "El stream debe ser legible y con búsqueda.", nameof( stream ) );
		_stream = stream;
		_leaveOpen = leaveOpen;

		var header = new byte[8];
		stream.Seek( 0, SeekOrigin.Begin );
		ReadExactly( header, 0, 8, "cabecera" );
		if ( header[0] != 'V' || header[1] != 'E' || header[2] != 'R' || header[3] != '2' )
			throw new InvalidDataException( "IMG no es VER2 (¿versión 1 con .dir o archivo distinto?)." );

		var count = BitConverter.ToUInt32( header, 4 );
		if ( count > (stream.Length - 8) / EntrySize )
			throw new InvalidDataException( $"IMG con {count} entradas no cabe en {stream.Length} bytes." );

		var dir = new byte[count * EntrySize];
		ReadExactly( dir, 0, dir.Length, "directorio" );

		_entries = new List<ImgEntry>( (int)count );
		_byName = new Dictionary<string, int>( (int)count, StringComparer.OrdinalIgnoreCase );
		for ( var i = 0; i < count; i++ )
		{
			var o = i * EntrySize;
			long offset = (long)BitConverter.ToUInt32( dir, o ) * SectorSize;
			long sectors = BitConverter.ToUInt16( dir, o + 4 );
			if ( sectors == 0 ) sectors = BitConverter.ToUInt16( dir, o + 6 );
			var size = sectors * SectorSize;

			var len = 0;
			while ( len < NameSize && dir[o + 8 + len] != 0 ) len++;
			var name = Encoding.ASCII.GetString( dir, o + 8, len );

			if ( offset + size > stream.Length )
				throw new InvalidDataException( $"Entrada '{name}' ({offset}+{size}) fuera del archivo ({stream.Length} B)." );

			_entries.Add( new ImgEntry( name, offset, size ) );
			_byName.TryAdd( name, i ); // con nombres repetidos gana la primera
		}
	}

	public bool Contains( string name ) => _byName.ContainsKey( name );

	public bool TryGetEntry( string name, out ImgEntry entry )
	{
		if ( _byName.TryGetValue( name, out var i ) ) { entry = _entries[i]; return true; }
		entry = default;
		return false;
	}

	/// <summary>Lee una entrada completa. Lanza <see cref="FileNotFoundException"/> si no existe.</summary>
	public byte[] Read( string name )
	{
		if ( !TryGetEntry( name, out var e ) ) throw new FileNotFoundException( $"'{name}' no está en el IMG." );
		return Read( e );
	}

	public byte[] Read( ImgEntry entry )
	{
		var data = new byte[entry.Size];
		_stream.Seek( entry.Offset, SeekOrigin.Begin );
		ReadExactly( data, 0, data.Length, entry.Name );
		return data;
	}

	void ReadExactly( byte[] buf, int start, int count, string what )
	{
		while ( count > 0 )
		{
			var n = _stream.Read( buf, start, count );
			if ( n <= 0 ) throw new InvalidDataException( $"IMG truncado leyendo {what}." );
			start += n;
			count -= n;
		}
	}

	public void Dispose()
	{
		if ( !_leaveOpen ) _stream.Dispose();
	}
}
