using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GtaSa.Formats.Data;

/// <summary>Una línea útil de un archivo de texto del juego (IDE, IPL, DAT): sus campos y su número de línea.</summary>
public readonly struct TextLine
{
	public readonly int Number;
	public readonly string Raw;
	public readonly string[] Fields;

	public TextLine( int number, string raw, string[] fields ) { Number = number; Raw = raw; Fields = fields; }

	public int Count => Fields.Length;
	public string this[int i] => Fields[i];

	public int Int( int i )
	{
		if ( i >= Fields.Length ) throw Bad( i, "falta el campo" );
		return TextLines.ParseInt( Fields[i] ) ?? throw Bad( i, "no es un entero" );
	}

	public float Float( int i )
	{
		if ( i >= Fields.Length ) throw Bad( i, "falta el campo" );
		return TextLines.ParseFloat( Fields[i] ) ?? throw Bad( i, "no es un número" );
	}

	public bool TryFloat( int i, out float v )
	{
		v = 0;
		if ( i >= Fields.Length ) return false;
		var r = TextLines.ParseFloat( Fields[i] );
		if ( r == null ) return false;
		v = r.Value;
		return true;
	}

	public bool TryInt( int i, out int v )
	{
		v = 0;
		if ( i >= Fields.Length ) return false;
		var r = TextLines.ParseInt( Fields[i] );
		if ( r == null ) return false;
		v = r.Value;
		return true;
	}

	/// <summary>Campo de texto sin comillas (los nombres de <c>enex</c> van entre comillas).</summary>
	public string Str( int i )
	{
		if ( i >= Fields.Length ) throw Bad( i, "falta el campo" );
		return Fields[i].Trim( '"' );
	}

	public Exception Bad( int i, string why ) => new InvalidDataException( $"línea {Number}: campo {i} ({why}): {Raw}" );
}

/// <summary>
/// Lectura de los archivos de texto del juego como lo hace <c>CFileLoader::LoadLine</c>: comas y tabuladores valen como
/// espacio, se ignoran las líneas vacías y las que empiezan por <c>#</c>.
/// </summary>
public static class TextLines
{
	public static IEnumerable<TextLine> Read( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var text = Encoding.Latin1.GetString( data );
		var number = 0;
		var start = 0;
		while ( start <= text.Length )
		{
			var end = text.IndexOf( '\n', start );
			if ( end < 0 ) end = text.Length;
			number++;
			var raw = text.Substring( start, end - start ).Trim( '\r', ' ', '\t', '\0', '\u001a' );
			start = end + 1;
			if ( raw.Length == 0 || raw[0] == '#' ) continue;
			var fields = raw.Split( new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries );
			if ( fields.Length == 0 ) continue;
			yield return new TextLine( number, raw, fields );
		}
	}

	public static int? ParseInt( string s ) =>
		int.TryParse( s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v ) ? v : null;

	public static float? ParseFloat( string s ) =>
		float.TryParse( s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v ) ? v : null;
}
