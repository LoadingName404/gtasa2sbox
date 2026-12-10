using System;
using System.Collections.Generic;
using System.IO;

namespace GtaSa.Formats.Data;

/// <summary>Directiva de <c>gta.dat</c> / <c>default.dat</c> (<c>CFileLoader::LoadLevel</c>).</summary>
public enum DatKind { Img, Ide, Ipl, ColFile, ModelFile, TexDiction, HierFile, CdImage, Splash, Exit, Other }

/// <summary>Línea de <c>gta.dat</c>: tipo, ruta tal cual (con barras invertidas) y, en <c>COLFILE</c>, el área.</summary>
public sealed class DatEntry
{
	public DatKind Kind;
	/// <summary>Ruta relativa a la carpeta del juego, con <c>/</c> y sin cambiar mayúsculas.</summary>
	public string Path;
	/// <summary>Solo <c>COLFILE</c>: número de área (0 = exterior).</summary>
	public int Area;
	public string Directive;
	public int Line;
}

/// <summary>
/// <c>data/gta.dat</c> y <c>data/default.dat</c>: lista ordenada de lo que carga el juego. Es la fuente de qué IDE e IPL
/// existen: el mount no tiene listas propias. El juego carga <c>default.dat</c> y luego <c>gta.dat</c>
/// (<c>CGame::Init2</c>); <see cref="Combine"/> los une en ese orden.
/// </summary>
public sealed class GtaDat
{
	public List<DatEntry> Entries = new List<DatEntry>();

	public IEnumerable<string> Paths( DatKind kind )
	{
		foreach ( var e in Entries )
			if ( e.Kind == kind ) yield return e.Path;
	}

	public static GtaDat Parse( byte[] data )
	{
		var dat = new GtaDat();
		foreach ( var l in TextLines.Read( data ) )
		{
			var directive = l[0].ToUpperInvariant();
			var e = new DatEntry { Directive = directive, Line = l.Number };
			switch ( directive )
			{
				case "IMG": e.Kind = DatKind.Img; break;
				case "IDE": e.Kind = DatKind.Ide; break;
				case "IPL": e.Kind = DatKind.Ipl; break;
				case "COLFILE": e.Kind = DatKind.ColFile; break;
				case "MODELFILE": e.Kind = DatKind.ModelFile; break;
				case "TEXDICTION": e.Kind = DatKind.TexDiction; break;
				case "HIERFILE": e.Kind = DatKind.HierFile; break;
				case "CDIMAGE": e.Kind = DatKind.CdImage; break;
				case "SPLASH": e.Kind = DatKind.Splash; break;
				case "EXIT": e.Kind = DatKind.Exit; break;
				default: e.Kind = DatKind.Other; break;
			}
			if ( e.Kind == DatKind.Exit ) { dat.Entries.Add( e ); break; }
			if ( e.Kind == DatKind.ColFile )
			{
				if ( l.Count < 3 ) throw l.Bad( 2, "COLFILE sin ruta" );
				e.Area = l.Int( 1 );
				e.Path = Normalize( l[2] );
			}
			else if ( l.Count > 1 )
				e.Path = Normalize( l[1] );
			dat.Entries.Add( e );
		}
		return dat;
	}

	public static GtaDat Combine( params GtaDat[] dats )
	{
		var r = new GtaDat();
		foreach ( var d in dats )
			if ( d != null ) r.Entries.AddRange( d.Entries );
		return r;
	}

	/// <summary>Barras invertidas a normales y quita la barra inicial.</summary>
	public static string Normalize( string path ) => path.Replace( '\\', '/' ).TrimStart( '/' );
}
