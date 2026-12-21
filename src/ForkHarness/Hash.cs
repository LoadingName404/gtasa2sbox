// Comandos del arnés con la misma salida que los de GtaSaTool, pero leyendo con los lectores del fork: así los validadores de
// _scripts/*_validate.py (que comparan contra DragonFF, el sscanf de la CRT y lecturas independientes) corren con --tool fork.
//
//   dff-hash, col-hash, txd-hash <img:nombre | ruta> ...      map-hash       breakable-hash --tsv f
//   timecyc-dump [carpeta] [--archivo n] --tsv f              water-dump [carpeta] --tsv f      objects [carpeta] --tsv f

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Ours = GtaSa.Formats;
using Fork = Renderware;

public static partial class Program
{
	static readonly string[] HashCommands = { "dff-hash", "col-hash", "txd-hash", "map-hash", "breakable-hash", "timecyc-dump", "water-dump", "objects", "world-stream", "timecyc-sim", "fx2d-census", "enex-census", "plants-census", "col-areas" };

	static int RunHash( string cmd, string[] a )
	{
		switch ( cmd )
		{
			case "dff-hash": return DffHash( a );
			case "col-hash": return ColHash( a );
			case "txd-hash": return TxdHash( a );
			case "map-hash": return MapHash();
			case "breakable-hash": return BreakableHash( a );
			case "timecyc-dump": return TimeCycDump( a );
			case "water-dump": return WaterDump( a );
			case "objects": return ObjectsDump( a );
			case "world-stream": return WorldStream( a );
			case "timecyc-sim": return TimeCycSim( a );
			case "fx2d-census": return Fx2dCensus( a );
			case "enex-census": return EnexCensus( a );
			case "plants-census": return PlantsCensus( a );
			case "col-areas": return ColAreas( a );
		}
		return 1;
	}

	static string Opt( string[] a, string name ) { var i = Array.IndexOf( a, name ); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

	/// <summary>La carpeta del juego: el primer argumento que no es opción ni valor de opción y existe como carpeta.</summary>
	public static string DirFromArgs( string[] a )
	{
		for ( int i = 0; i < a.Length; i++ )
		{
			if ( a[i].StartsWith( "--" ) ) { i++; continue; }
			if ( System.IO.Directory.Exists( a[i] ) ) return a[i];
		}
		return DefaultGameDir;
	}

	static string Md5Hex( byte[] b ) => b == null ? "-" : Convert.ToHexString( MD5.HashData( b ) ).ToLowerInvariant();

	static byte[] LoadAsset( string arg, out string name )
	{
		if ( arg.StartsWith( "img:", StringComparison.OrdinalIgnoreCase ) )
		{
			name = arg[4..];
			foreach ( var rel in Imgs )
			{
				var p = Path.Combine( Dir, rel );
				if ( !File.Exists( p ) ) continue;
				using var img = new Ours.Img.ImgArchive( File.OpenRead( p ) );
				if ( img.Contains( name ) ) return img.Read( name );
			}
			return null;
		}
		name = Path.GetFileName( arg );
		return File.Exists( arg ) ? File.ReadAllBytes( arg ) : null;
	}

	static void RequireExtracted( string tsv )
	{
		if ( tsv != null && !Path.GetFullPath( tsv ).Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
			throw new InvalidOperationException( "La salida debe estar dentro de una carpeta extracted/." );
	}

	// ---------------------------------------------------------------- dff-hash

	static byte[] V3Bytes( IEnumerable<Vector3> v )
	{
		if ( v == null ) return null;
		var l = new List<byte>();
		foreach ( var x in v ) { l.AddRange( BitConverter.GetBytes( x.x ) ); l.AddRange( BitConverter.GetBytes( x.y ) ); l.AddRange( BitConverter.GetBytes( x.z ) ); }
		return l.ToArray();
	}

	static byte[] ColBytes( IEnumerable<Color32> c )
	{
		if ( c == null ) return null;
		var l = new List<byte>();
		foreach ( var x in c ) { l.Add( x.r ); l.Add( x.g ); l.Add( x.b ); l.Add( x.a ); }
		return l.ToArray();
	}

	static byte[] TriBytes( IEnumerable<(int, int, int, int)> ts )
	{
		var l = new List<byte>();
		foreach ( var (x, y, z, m) in ts ) foreach ( var v in new[] { x, y, z, m } ) l.AddRange( BitConverter.GetBytes( v ) );
		return l.ToArray();
	}

	/// <summary>Sin degenerados, rotado para que empiece por el menor índice y ordenado, como <c>DffCommands.Normalized</c>.</summary>
	static List<(int, int, int, int)> NormalizedTris( IEnumerable<(int A, int B, int C, int M)> ts )
	{
		var list = new List<(int, int, int, int)>();
		foreach ( var t in ts )
		{
			if ( t.A == t.B || t.B == t.C || t.A == t.C ) continue;
			int a = t.A, b = t.B, c = t.C;
			if ( b < a && b < c ) (a, b, c) = (b, c, a);
			else if ( c < a && c < b ) (a, b, c) = (c, a, b);
			list.Add( (a, b, c, t.M) );
		}
		list.Sort();
		return list;
	}

	/// <summary>Los triángulos del Bin Mesh, desarmando las tiras como librw (el fork no guarda los del Struct).</summary>
	static List<(int, int, int, int)> RenderTris( Fork.Geometry g )
	{
		var list = new List<(int, int, int, int)>();
		var splits = g.Splits;
		if ( splits is null ) return list;
		foreach ( var s in splits.MaterialSplits )
		{
			var ix = s.FaceIndices;
			if ( ix.Length < 3 ) continue;
			if ( splits.TriangleStrip )
			{
				for ( int j = 0; j < ix.Length - 2; j++ )
					list.Add( (ix[j], ix[j + 1 + (j % 2)], ix[j + 2 - (j % 2)], s.MaterialIndex) );
			}
			else
				for ( int j = 0; j + 2 < ix.Length; j += 3 ) list.Add( (ix[j], ix[j + 1], ix[j + 2], s.MaterialIndex) );
		}
		return list;
	}

	static int DffHash( string[] a )
	{
		foreach ( var arg in a )
		{
			var data = LoadAsset( arg, out var name );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			Fork.DffFile dff;
			try { dff = new Fork.DffFile( new MemoryStream( data, false ) ); }
			catch ( Exception e ) { Console.WriteLine( $"{name}\tERROR\t{e.Message}" ); continue; }

			var geoms = dff.GeometryList.Geometries;
			var atomics = dff.Clump.Children.OfType<Fork.Atomic>().ToList();
			var frames = string.Join( "|", dff.FrameList.Frames.Select( f => f.Name ?? "" ) );
			var fxs = geoms.Where( g => g is not null ).SelectMany( g => g.Effects2D ).ToList();
			var fxPos = new List<byte>();
			foreach ( var e in fxs ) fxPos.AddRange( V3Bytes( [e.Position] ) );
			Console.WriteLine( $"{name}\tFILE\t{dff.FrameList.Frames.Length}\t{geoms.Length}\t{atomics.Count}\t{frames}\t{fxs.Count}\t{Md5Hex( fxPos.ToArray() )}\t{string.Join( ",", atomics.Select( x => $"{x.FrameIndex}/{x.GeometryIndex}" ) )}" );
			for ( int i = 0; i < geoms.Length; i++ )
			{
				var g = geoms[i];
				var mats = string.Join( "|", g.Materials.Materials.Select( m => $"{m.Texture?.Name ?? ""}:{m.Color.r},{m.Color.g},{m.Color.b},{m.Color.a}" ) );
				// el fork no guarda los triángulos del Struct (arma los suyos del Bin Mesh): esa columna va vacía y los validadores la omiten con --tool fork
				Console.WriteLine( string.Join( "\t", name, "GEOM", i, g.NumVertices, g.NumTriangles, g.Materials.Materials.Length, Md5Hex( V3Bytes( g.Vertices ) ), Md5Hex( V3Bytes( g.Normals ) ),
					Md5Hex( ColBytes( g.VertexColors ) ), Md5Hex( g.TexCoords1 is null ? null : g.TexCoords1.SelectMany( v => BitConverter.GetBytes( v.x ).Concat( BitConverter.GetBytes( v.y ) ) ).ToArray() ),
					Md5Hex( ColBytes( g.NightColors ) ), "-", Md5Hex( TriBytes( NormalizedTris( RenderTris( g ).Select( t => (t.Item1, t.Item2, t.Item3, t.Item4) ) ) ) ), mats ) );
			}
		}
		return 0;
	}

	// ---------------------------------------------------------------- col-hash

	static int ColHash( string[] a )
	{
		static byte[] Surf( Fork.ColModel.Surface s ) => new[] { s.Material, s.Flag, s.Brightness, s.Light };
		static byte[] Faces( IEnumerable<Fork.ColModel.Face> fs ) { var l = new List<byte>(); foreach ( var t in fs ) foreach ( var v in new[] { t.A, t.B, t.C, (int)t.Surface.Material, (int)t.Surface.Light } ) l.AddRange( BitConverter.GetBytes( v ) ); return l.ToArray(); }

		foreach ( var arg in a )
		{
			var data = LoadAsset( arg, out var name );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			List<Fork.ColModel> list;
			try { list = Fork.ColFile.Read( new MemoryStream( data, false ) ); }
			catch ( Exception e ) { Console.WriteLine( $"{name}\tERROR\t{e.Message}" ); continue; }
			Console.WriteLine( $"{name}\tFILE\t{list.Count}" );
			for ( int i = 0; i < list.Count; i++ )
			{
				var m = list[i];
				var sph = new List<byte>();
				foreach ( var s in m.Spheres ) { sph.AddRange( V3Bytes( [s.Center] ) ); sph.AddRange( BitConverter.GetBytes( s.Radius ) ); sph.AddRange( Surf( s.Surface ) ); }
				var box = new List<byte>();
				foreach ( var b in m.Boxes ) { box.AddRange( V3Bytes( [b.Min, b.Max] ) ); box.AddRange( Surf( b.Surface ) ); }
				Console.WriteLine( string.Join( "\t", name, "MODEL", i, m.ModelName, m.Version, m.Spheres.Length, m.Boxes.Length, m.MeshVertices.Length, m.MeshFaces.Length, m.FaceGroups.Length,
					m.ShadowVertices.Length, m.ShadowFaces.Length, m.Flags, Md5Hex( sph.ToArray() ), Md5Hex( box.ToArray() ), Md5Hex( V3Bytes( m.MeshVertices ) ), Md5Hex( Faces( m.MeshFaces ) ),
					Md5Hex( V3Bytes( m.ShadowVertices ) ), Md5Hex( Faces( m.ShadowFaces ) ) ) );
			}
		}
		return 0;
	}

	// ---------------------------------------------------------------- txd-hash

	/// <summary>
	/// El fork entrega los mips tal como están en el TXD (el motor los decodifica). Aquí se comprueba que sean idénticos a los de
	/// nuestro lector y se imprime el MD5 del RGBA que nuestro decodificador saca de ellos: el que valida <c>txd_validate.py</c>
	/// contra DragonFF. Si el fork entregara otros bytes, el MD5 sale como "DISTINTO" y el validador lo marca.
	/// </summary>
	static int TxdHash( string[] a )
	{
		foreach ( var arg in a )
		{
			var data = LoadAsset( arg, out var name );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			var ours = Ours.Txd.TxdFile.Parse( data );
			var fork = new Fork.TxdFile( name, () => new MemoryStream( data, false ) );
			foreach ( var t in ours.Textures )
			{
				var b = fork.Textures.FirstOrDefault( x => x.Name.Equals( t.Name, StringComparison.OrdinalIgnoreCase ) );
				byte[][] mips = b is not null && Fork.TxdFile.GetFormat( b ) != Sandbox.ImageFormat.None ? fork.ReadMips( b ) : null;
				for ( int l = 0; l < t.LevelCount; l++ )
				{
					var bgra = t.DecodeBgra( l );
					var rgba = new byte[bgra.Length];
					for ( int i = 0; i < bgra.Length; i += 4 ) { rgba[i] = bgra[i + 2]; rgba[i + 1] = bgra[i + 1]; rgba[i + 2] = bgra[i]; rgba[i + 3] = bgra[i + 3]; }
					var mine = t.IsPaletted ? ExpandPalette( t.Levels[l], t.Palette, t.PixelFormat == Ours.Txd.TxdPixelFormat.Pal4 ) : t.Levels[l];
					bool same = mips is not null && l < mips.Length && mine.AsSpan().SequenceEqual( mips[l] );
					Console.WriteLine( $"{name}\t{t.Name}\t{l}\t{t.PixelFormat}\t{(same ? Md5Hex( rgba ) : "DISTINTO")}" );
				}
			}
		}
		return 0;
	}

	// ---------------------------------------------------------------- map-hash

	static int MapHash()
	{
		var fork = new ForkMap();
		var w = Console.Out;
		foreach ( var e in fork.Errors ) Console.Error.WriteLine( e );
		foreach ( var (path, defs, txdp, fx) in fork.Ides )
		{
			foreach ( var (sec, kind) in new[] { ("objs", Fork.ItemKind.Object), ("tobj", Fork.ItemKind.TimedObject), ("anim", Fork.ItemKind.AnimatedObject) } )
			{
				var o = defs.Where( x => x.Kind == kind ).ToList();
				w.WriteLine( $"{path}\t{sec}\t{o.Count}\t{Md5Hex( Encoding.ASCII.GetBytes( string.Join( "\n", o.Select( x => $"{x.Id}|{x.Model}|{x.Txd}" ) ) ) )}" );
			}
			w.WriteLine( $"{path}\ttxdp\t{txdp}\t-" );
			w.WriteLine( $"{path}\t2dfx\t{fx}\t-" );
		}
		foreach ( var ipl in fork.Map.Ipls )
		{
			var key = (ipl.Name.ToLowerInvariant(), ipl.IsStream);
			var name = fork.IplNames[key];
			using var ms = new MemoryStream();
			using ( var bw = new BinaryWriter( ms ) )
				for ( int k = 0; k < ipl.Count; k++ )
				{
					var i = fork.Map.Instances[ipl.Start + k];
					bw.Write( i.Id ); bw.Write( (uint)i.Interior );
					bw.Write( i.Position.x ); bw.Write( i.Position.y ); bw.Write( i.Position.z );
					bw.Write( i.Rotation.x ); bw.Write( i.Rotation.y ); bw.Write( i.Rotation.z ); bw.Write( -i.Rotation.w );
					bw.Write( i.Lod );
				}
			w.WriteLine( $"{name}\tinst\t{ipl.Count}\t{Md5Hex( ms.ToArray() )}" );
			var bytes = fork.IplBytes[key];
			var s = Fork.MapSections.Read( new MemoryStream( bytes, false ) );
			bool binary = bytes.Length >= 4 && bytes[0] == 'b' && bytes[1] == 'n' && bytes[2] == 'r' && bytes[3] == 'y';
			if ( binary ) { w.WriteLine( $"{name}\tcars\t{s.CarGenerators.Count}\t-" ); continue; }
			w.WriteLine( $"{name}\tzone\t{s.Zones.Count}\t-" );
			w.WriteLine( $"{name}\tcull\t{s.CullZones.Count}\t-" );
			w.WriteLine( $"{name}\tocc\t{s.Occlusions.Count}\t-" );
			w.WriteLine( $"{name}\tgrge\t{s.Garages.Count + s.SkippedLines}\t-" );
			w.WriteLine( $"{name}\tenex\t{s.EntryExits.Count}\t-" );
			w.WriteLine( $"{name}\tpick\t{s.Pickups.Count}\t-" );
			w.WriteLine( $"{name}\tjump\t{s.StuntJumps.Count}\t-" );
			w.WriteLine( $"{name}\tcars\t{s.CarGenerators.Count}\t-" );
			w.WriteLine( $"{name}\ttcyc\t{s.TimeCycleBoxes.Count}\t-" );
			w.WriteLine( $"{name}\tauzo\t{s.AudioZones.Count}\t-" );
		}
		return 0;
	}

	// ---------------------------------------------------------------- breakable-hash

	static int BreakableHash( string[] a )
	{
		var tsv = Opt( a, "--tsv" );
		if ( tsv == null ) { Console.Error.WriteLine( "falta --tsv" ); return 1; }
		var sb = new StringBuilder();
		sb.AppendLine( "dff\tgeom\trule\tnv\tnt\tnm\tpos\tuv\tcol\ttris\ttex\tmask\tmatcol" );
		int dffs = 0, geoms = 0, errors = 0;
		var names = new SortedDictionary<string, (Ours.Img.ImgArchive Img, string Name)>( StringComparer.OrdinalIgnoreCase );
		var open = new List<Ours.Img.ImgArchive>();
		foreach ( var rel in new[] { "models/gta3.img", "models/gta_int.img" } )
		{
			var img = new Ours.Img.ImgArchive( File.OpenRead( Path.Combine( Dir, rel ) ) );
			open.Add( img );
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) && !names.ContainsKey( e.Name ) ) names[e.Name] = (img, e.Name);
		}
		foreach ( var (name, (img, _)) in names.OrderBy( n => n.Key, StringComparer.OrdinalIgnoreCase ) )
		{
			Fork.DffFile dff;
			try { dff = new Fork.DffFile( new MemoryStream( img.Read( name ), false ) ); }
			catch ( Exception ) { continue; }
			dffs++;
			var geometries = dff.GeometryList.Geometries;
			for ( int gi = 0; gi < geometries.Length; gi++ )
			{
				var b = geometries[gi]?.Breakable;
				if ( b == null ) continue;
				geoms++;
				var pos = new MemoryStream(); var uv = new MemoryStream(); var col = new MemoryStream(); var tris = new MemoryStream(); var mc = new MemoryStream();
				var w1 = new BinaryWriter( pos ); var w2 = new BinaryWriter( uv ); var w4 = new BinaryWriter( tris ); var w5 = new BinaryWriter( mc );
				foreach ( var p in b.Positions ) { w1.Write( p.x ); w1.Write( p.y ); w1.Write( p.z ); }
				foreach ( var t in b.TexCoords ) { w2.Write( t.x ); w2.Write( t.y ); }
				foreach ( var c in b.Colors ) { col.WriteByte( c.r ); col.WriteByte( c.g ); col.WriteByte( c.b ); col.WriteByte( c.a ); }
				foreach ( var t in b.Triangles ) { w4.Write( t.A ); w4.Write( t.B ); w4.Write( t.C ); w4.Write( t.Material ); }
				foreach ( var m in b.Materials ) { w5.Write( m.R ); w5.Write( m.G ); w5.Write( m.B ); }
				w1.Flush(); w2.Flush(); w4.Flush(); w5.Flush();
				sb.Append( name ).Append( '\t' ).Append( gi ).Append( '\t' ).Append( b.PositionRule ).Append( '\t' ).Append( b.Positions.Length ).Append( '\t' )
					.Append( b.Triangles.Length ).Append( '\t' ).Append( b.Materials.Length ).Append( '\t' )
					.Append( Md5Hex( pos.ToArray() ) ).Append( '\t' ).Append( Md5Hex( uv.ToArray() ) ).Append( '\t' ).Append( Md5Hex( col.ToArray() ) ).Append( '\t' )
					.Append( Md5Hex( tris.ToArray() ) ).Append( '\t' ).Append( string.Join( "|", b.Materials.Select( m => m.Texture ) ) ).Append( '\t' )
					.Append( string.Join( "|", b.Materials.Select( m => m.Mask ) ) ).Append( '\t' ).Append( Md5Hex( mc.ToArray() ) ).AppendLine();
			}
		}
		foreach ( var i in open ) i.Dispose();
		RequireExtracted( tsv );
		var full = Path.GetFullPath( tsv );
		System.IO.Directory.CreateDirectory( Path.GetDirectoryName( full ) );
		File.WriteAllText( full, sb.ToString() );
		Console.WriteLine( $"{dffs} DFF, {geoms} geometrías con Breakable PLG, {errors} errores; tsv: {full}" );
		return errors == 0 ? 0 : 1;
	}

	// ---------------------------------------------------------------- timecyc-dump

	static int TimeCycDump( string[] a )
	{
		var name = Opt( a, "--archivo" ) ?? "timecyc.dat";
		var tsv = Opt( a, "--tsv" );
		RequireExtracted( tsv );
		var path = Path.Combine( Dir, "data", name );
		var tc = Fork.TimeCycle.Read( new MemoryStream( File.ReadAllBytes( path ) ), Fork.GameVersion.SanAndreas );
		Console.WriteLine( $"{path}: {tc.Weathers.Count} climas × {tc.Slots} horas (lector del fork)" );
		foreach ( var w in tc.Warnings ) Console.WriteLine( $"  aviso: {w}" );
		if ( tsv != null )
		{
			System.IO.Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) ) );
			using var o = new StreamWriter( tsv );
			for ( int w = 0; w < tc.Weathers.Count; w++ )
				for ( int h = 0; h < tc.Slots; h++ )
				{
					var e = tc.GetRow( w, h );
					var vals = tc.GetScanned( w, h ).Select( v => v.ToString( "R", CI ) );
					o.WriteLine( $"{w}\t{h}\t{e.Line}\t{e.FieldsRead}\t{string.Join( "\t", vals )}" );
				}
			Console.WriteLine( $"  TSV: {tsv}" );
		}
		return 0;
	}

	// ---------------------------------------------------------------- water-dump

	/// <summary>
	/// Lee water.dat con el fork y arma con eso su <c>WaterLevel</c> (el port de <c>CWaterLevel</c> de la 03f): los vértices, flujo,
	/// olas, flags y líneas del volcado son los que dejan el lector y el port del fork.
	/// </summary>
	static int WaterDump( string[] a )
	{
		var name = Opt( a, "--archivo" ) ?? "water.dat";
		var tsv = Opt( a, "--tsv" );
		RequireExtracted( tsv );
		var path = Path.Combine( Dir, "data", name );
		var fork = Fork.WaterData.ReadWaterDat( new MemoryStream( File.ReadAllBytes( path ) ) );
		Console.WriteLine( $"{path}: {fork.Details.Count} polígonos ({fork.Details.Count( d => d.IsQuad )} cuadriláteros, {fork.Details.Count( d => !d.IsQuad )} triángulos) (lector del fork)" );
		var water = Fork.WaterLevel.Create( fork );
		Console.WriteLine( $"WaterLevel (fork): {water.Vertices.Count} vértices únicos, {water.Quads.Count} cuadriláteros, {water.Triangles.Count} triángulos" );
		long total = 0, wet = 0;
		for ( var y = -2990; y < 3000; y += 20 )
			for ( var x = -2990; x < 3000; x += 20 )
			{
				total++;
				if ( water.GetWaterLevelNoWaves( x, y, 0f, out _, out _, out _ ) ) wet++;
			}
		Console.WriteLine( $"  puntos con agua (a z = 0, cada 20 m): {wet}/{total} ({100.0 * wet / total:0.0} %)" );

		if ( tsv != null )
		{
			System.IO.Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) ) );
			using var o = new StreamWriter( tsv );
			o.WriteLine( "# vértices: idx x y z big small flowX flowY" );
			for ( var i = 0; i < water.Vertices.Count; i++ )
			{
				var v = water.Vertices[i];
				o.WriteLine( string.Join( "\t", "V", i, v.X, v.Y, v.Z.ToString( "0.#####", CI ), v.BigWaves.ToString( "0.#####", CI ), v.SmallWaves.ToString( "0.#####", CI ), v.FlowX, v.FlowY ) );
			}
			foreach ( var q in water.Quads ) o.WriteLine( string.Join( "\t", "Q", q.Line, string.Join( ",", q.V ), q.Invisible ? 1 : 0, q.LimitedDepth ? 1 : 0 ) );
			foreach ( var t in water.Triangles ) o.WriteLine( string.Join( "\t", "T", t.Line, string.Join( ",", t.V ), t.Invisible ? 1 : 0, t.LimitedDepth ? 1 : 0 ) );
			Console.WriteLine( $"  volcado en {tsv}" );
		}
		return 0;
	}

	// ---------------------------------------------------------------- objects

	static int ObjectsDump( string[] a )
	{
		var tsv = Opt( a, "--tsv" );
		RequireExtracted( tsv );
		var map = new ForkMap();
		var names = new HashSet<string>( map.AllDefinitions.Select( d => d.Model ), StringComparer.OrdinalIgnoreCase );
		using var s = File.OpenRead( Path.Combine( Dir, "data/object.dat" ) );
		var od = Fork.ObjectData.Read( s, Fork.GameVersion.SanAndreas, names.Contains );
		Console.WriteLine( $"object.dat: {od.Lines.Count} líneas de datos (corte con '*' en la línea {od.StoppedAtLine}), {od.Lines.Count( l => l.ModelFound )} con modelo; {od.Infos.Count} entradas (máx. {Fork.ObjectData.MaxInfos}); {od.ModelIndex.Count} modelos dinámicos (lector del fork)" );
		if ( tsv == null ) return 0;
		var full = Path.GetFullPath( tsv );
		System.IO.Directory.CreateDirectory( Path.GetDirectoryName( full ) );
		var sb = new StringBuilder();
		sb.AppendLine( "line\tmodel\tn\tmass\tturn\tair\telast\tsubmerged\tuproot\tdammult\teffect\tspecial\tcam\texplode\tfx\tfxx\tfxy\tfxz\tfxname\tsmash\tbvx\tbvy\tbvz\tbvr\tgun\tsparks\tfound\tindex" );
		string F( float v ) => v.ToString( "R", CI );
		foreach ( var l in od.Lines )
		{
			var i = l.Info;
			sb.Append( l.Line ).Append( '\t' ).Append( l.Model ).Append( '\t' ).Append( l.FieldsRead ).Append( '\t' )
				.Append( string.Join( "\t", new[] { F( i.Mass ), F( i.TurnMass ), F( i.AirResistance ), F( i.Elasticity ), F( l.PercentSubmerged ), F( i.UprootLimit ), F( i.ColDamageMultiplier ) } ) ).Append( '\t' )
				.Append( (int)i.DamageEffect ).Append( '\t' ).Append( (int)i.SpecialResponse ).Append( '\t' ).Append( i.CameraAvoid ).Append( '\t' ).Append( i.CausesExplosion ? 1 : 0 ).Append( '\t' )
				.Append( (int)i.FxType ).Append( '\t' ).Append( F( i.FxOffset.x ) ).Append( '\t' ).Append( F( i.FxOffset.y ) ).Append( '\t' ).Append( F( i.FxOffset.z ) ).Append( '\t' )
				.Append( i.FxName ?? "" ).Append( '\t' ).Append( F( i.SmashMultiplier ) ).Append( '\t' )
				.Append( F( i.BreakVelocity.x ) ).Append( '\t' ).Append( F( i.BreakVelocity.y ) ).Append( '\t' ).Append( F( i.BreakVelocity.z ) ).Append( '\t' ).Append( F( i.BreakVelocityRand ) ).Append( '\t' )
				.Append( (uint)i.GunBreakMode ).Append( '\t' ).Append( i.SparksOnImpact ).Append( '\t' ).Append( l.ModelFound ? 1 : 0 ).Append( '\t' ).Append( l.Index ).AppendLine();
		}
		File.WriteAllText( full, sb.ToString() );
		Console.WriteLine( $"tsv: {full}" );
		return 0;
	}
}
