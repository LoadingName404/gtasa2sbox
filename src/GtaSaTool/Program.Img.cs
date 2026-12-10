using GtaSa.Formats.Img;

static class ImgCommands
{
	public static int List( string[] a )
	{
		if ( a.Length < 1 ) { Console.Error.WriteLine( "uso: img-list <ruta.img>" ); return 1; }
		using var img = new ImgArchive( File.OpenRead( a[0] ) );
		foreach ( var e in img.Entries ) Console.WriteLine( $"{e.Name}\t{e.Offset}\t{e.Size}" );
		Console.Error.WriteLine( $"{img.Count} entradas" );
		return 0;
	}

	public static int Extract( string[] a )
	{
		if ( a.Length < 3 ) { Console.Error.WriteLine( "uso: img-extract <ruta.img> <nombre> <salida>" ); return 1; }
		var outPath = Path.GetFullPath( a[2] );
		if ( !outPath.Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
		{
			Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." );
			return 1;
		}
		using var img = new ImgArchive( File.OpenRead( a[0] ) );
		var data = img.Read( a[1] );
		Directory.CreateDirectory( Path.GetDirectoryName( outPath )! );
		File.WriteAllBytes( outPath, data );
		Console.WriteLine( $"{a[1]}: {data.Length} B -> {outPath}" );
		return 0;
	}
}
