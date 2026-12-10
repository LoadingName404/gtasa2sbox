using System.IO.Compression;
using GtaSa.Formats.Img;
using GtaSa.Formats.Txd;

static class TxdCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";
	static readonly string[] Imgs = { "models/gta3.img", "models/gta_int.img", "models/player.img" };

	// txd-export <ruta.txd | img:nombre.txd> [carpeta de salida dentro de extracted/]
	public static int Export( string[] a )
	{
		if ( a.Length < 1 ) { Console.Error.WriteLine( "uso: txd-export <ruta.txd | img:nombre.txd> [salida]" ); return 1; }
		byte[] data;
		string txdName;
		if ( a[0].StartsWith( "img:", StringComparison.OrdinalIgnoreCase ) )
		{
			txdName = a[0][4..];
			data = null;
			foreach ( var rel in Imgs )
			{
				using var img = new ImgArchive( File.OpenRead( Path.Combine( DefaultGameDir, rel ) ) );
				if ( img.Contains( txdName ) ) { data = img.Read( txdName ); break; }
			}
			if ( data == null ) { Console.Error.WriteLine( $"{txdName} no está en ningún IMG." ); return 1; }
		}
		else
		{
			data = File.ReadAllBytes( a[0] );
			txdName = Path.GetFileName( a[0] );
		}

		var outDir = a.Length > 1 ? Path.GetFullPath( a[1] ) : Path.Combine( RepoRoot(), "extracted", "txd", Path.GetFileNameWithoutExtension( txdName ) );
		if ( !outDir.Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) && !outDir.EndsWith( $"{Path.DirectorySeparatorChar}extracted", StringComparison.OrdinalIgnoreCase ) )
		{ Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." ); return 1; }
		Directory.CreateDirectory( outDir );

		var txd = TxdFile.Parse( data );
		Console.WriteLine( $"{txdName}: {txd.Textures.Count} texturas, RW {txd.LibraryVersion:X}" );
		foreach ( var t in txd.Textures )
		{
			var path = Path.Combine( outDir, t.Name.ToLowerInvariant() + ".png" );
			Png.Write( path, t.Width, t.Height, t.DecodeBgra( 0 ) );
			Console.WriteLine( $"  {t.Name,-24} {t.Width}x{t.Height} {t.PixelFormat} mips={t.LevelCount} alfa={t.HasAlpha} {t.Platform}" );
		}
		return 0;
	}

	// txd-hash <img:nombre.txd | ruta.txd> ... : MD5 del RGBA de cada mip (para validar contra DragonFF)
	public static int Hash( string[] a )
	{
		using var md5 = System.Security.Cryptography.MD5.Create();
		ImgArchive[] imgs = Imgs.Select( r => new ImgArchive( File.OpenRead( Path.Combine( DefaultGameDir, r ) ) ) ).ToArray();
		foreach ( var arg in a )
		{
			byte[] data = null; string name = arg;
			if ( arg.StartsWith( "img:", StringComparison.OrdinalIgnoreCase ) )
			{
				name = arg[4..];
				foreach ( var img in imgs ) if ( img.Contains( name ) ) { data = img.Read( name ); break; }
			}
			else data = File.ReadAllBytes( arg );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			var txd = TxdFile.Parse( data );
			foreach ( var t in txd.Textures )
				for ( var l = 0; l < t.LevelCount; l++ )
				{
					var bgra = t.DecodeBgra( l );
					var rgba = new byte[bgra.Length];
					for ( var i = 0; i < bgra.Length; i += 4 ) { rgba[i] = bgra[i + 2]; rgba[i + 1] = bgra[i + 1]; rgba[i + 2] = bgra[i]; rgba[i + 3] = bgra[i + 3]; }
					Console.WriteLine( $"{name}\t{t.Name}\t{l}\t{t.PixelFormat}\t{Convert.ToHexString( md5.ComputeHash( rgba ) ).ToLowerInvariant()}" );
				}
		}
		return 0;
	}

	// txd-survey [carpeta del juego] [--nodecode]
	public static int Survey( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var decode = !a.Contains( "--nodecode" );
		var formats = new SortedDictionary<string, int>();
		var examples = new Dictionary<string, string>();
		var versions = new SortedDictionary<string, int>();
		int txds = 0, texs = 0, errors = 0, maxLevels = 0;
		var sw = System.Diagnostics.Stopwatch.StartNew();

		void Process( string label, byte[] data )
		{
			txds++;
			try
			{
				var txd = TxdFile.Parse( data );
				versions[$"{txd.LibraryVersion:X}"] = versions.GetValueOrDefault( $"{txd.LibraryVersion:X}" ) + 1;
				foreach ( var t in txd.Textures )
				{
					texs++;
					var key = $"{t.Platform} {t.PixelFormat}{(t.LevelCount > 1 ? " +mips" : "")}";
					formats[key] = formats.GetValueOrDefault( key ) + 1;
					examples.TryAdd( key, $"{label} / {t.Name} {t.Width}x{t.Height}" );
					maxLevels = Math.Max( maxLevels, t.LevelCount );
					if ( decode ) for ( var l = 0; l < t.LevelCount; l++ ) t.DecodeBgra( l );
				}
			}
			catch ( Exception e ) when ( e is InvalidDataException or ArgumentException or IndexOutOfRangeException )
			{
				errors++;
				Console.WriteLine( $"ERROR {label}: {e.Message}" );
			}
		}

		foreach ( var rel in Imgs )
		{
			var p = Path.Combine( dir, rel );
			if ( !File.Exists( p ) ) continue;
			using var img = new ImgArchive( File.OpenRead( p ) );
			var n = 0;
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".txd", StringComparison.OrdinalIgnoreCase ) ) { Process( $"{rel}:{e.Name}", img.Read( e.Name ) ); n++; }
			Console.WriteLine( $"{rel}: {n} TXD" );
		}
		var models = Path.Combine( dir, "models" );
		if ( Directory.Exists( models ) )
			foreach ( var f in Directory.EnumerateFiles( models, "*.txd", SearchOption.AllDirectories ) )
				Process( Path.GetRelativePath( dir, f ), File.ReadAllBytes( f ) );

		Console.WriteLine( $"\n{txds} TXD, {texs} texturas, {errors} errores, máx. mips {maxLevels}, {sw.Elapsed.TotalSeconds:F1} s (decodificar={decode})" );
		Console.WriteLine( "Versiones RW:" );
		foreach ( var kv in versions ) Console.WriteLine( $"  {kv.Key,-8} {kv.Value}" );
		Console.WriteLine( "Formatos:" );
		foreach ( var kv in formats ) Console.WriteLine( $"  {kv.Key,-28} {kv.Value,6}   ej: {examples[kv.Key]}" );
		return errors == 0 ? 0 : 2;
	}

	static string RepoRoot()
	{
		var d = new DirectoryInfo( AppContext.BaseDirectory );
		while ( d != null && !File.Exists( Path.Combine( d.FullName, "CLAUDE.md" ) ) ) d = d.Parent;
		return d?.FullName ?? Directory.GetCurrentDirectory();
	}
}

/// <summary>PNG RGBA de 8 bit mínimo (sin filtro), para inspeccionar texturas.</summary>
static class Png
{
	public static void Write( string path, int w, int h, byte[] bgra )
	{
		using var ms = new MemoryStream();
		using ( var z = new ZLibStream( ms, CompressionLevel.Fastest, true ) )
		{
			var row = new byte[w * 4 + 1];
			for ( var y = 0; y < h; y++ )
			{
				for ( var x = 0; x < w; x++ )
				{
					var s = (y * w + x) * 4;
					row[1 + x * 4] = bgra[s + 2]; row[2 + x * 4] = bgra[s + 1]; row[3 + x * 4] = bgra[s]; row[4 + x * 4] = bgra[s + 3];
				}
				z.Write( row, 0, row.Length );
			}
		}
		using var f = File.Create( path );
		f.Write( new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } );
		var ihdr = new byte[13];
		Be( ihdr, 0, w ); Be( ihdr, 4, h ); ihdr[8] = 8; ihdr[9] = 6;
		Chunk( f, "IHDR", ihdr );
		Chunk( f, "IDAT", ms.ToArray() );
		Chunk( f, "IEND", Array.Empty<byte>() );
	}

	static void Be( byte[] b, int o, int v ) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

	static void Chunk( Stream f, string type, byte[] data )
	{
		var len = new byte[4]; Be( len, 0, data.Length ); f.Write( len );
		var t = System.Text.Encoding.ASCII.GetBytes( type ); f.Write( t ); f.Write( data );
		uint crc = 0xFFFFFFFF;
		foreach ( var b in t.Concat( data ) ) { crc ^= b; for ( var k = 0; k < 8; k++ ) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1; }
		crc ^= 0xFFFFFFFF;
		var c = new byte[4]; Be( c, 0, (int)crc ); f.Write( c );
	}
}
