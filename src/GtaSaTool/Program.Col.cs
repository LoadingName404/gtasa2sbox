using System.Security.Cryptography;
using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;

static class ColCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";
	static readonly string[] Imgs = { "models/gta3.img", "models/gta_int.img", "models/player.img", "models/cutscene.img" };

	/// <summary>Todos los archivos COL de la instalación: los de los IMG y los sueltos de <c>models/</c>.</summary>
	static IEnumerable<(string Label, Func<byte[]> Read)> AllCols( string dir )
	{
		foreach ( var rel in Imgs )
		{
			var p = Path.Combine( dir, rel );
			if ( !File.Exists( p ) ) continue;
			var img = new ImgArchive( File.OpenRead( p ) );
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".col", StringComparison.OrdinalIgnoreCase ) )
				{
					var entry = e;
					yield return ($"{rel}:{e.Name}", () => img.Read( entry ));
				}
			img.Dispose();
		}
		var models = Path.Combine( dir, "models" );
		if ( Directory.Exists( models ) )
			foreach ( var f in Directory.EnumerateFiles( models, "*.col", SearchOption.AllDirectories ) )
			{
				// peds.col no es colisión: el juego solo lo abre para validar la versión (Game.cpp ValidateVersion, texto
				// codificado desde el byte 100); sus "modelos" son señuelos. Ver docs/formatos.md → COL.
				if ( Path.GetFileName( f ).Equals( "peds.col", StringComparison.OrdinalIgnoreCase ) ) continue;
				yield return (Path.GetRelativePath( dir, f ), () => File.ReadAllBytes( f ));
			}
	}

	static byte[] Load( string arg, out string name )
	{
		if ( arg.StartsWith( "img:", StringComparison.OrdinalIgnoreCase ) )
		{
			name = arg[4..];
			foreach ( var rel in Imgs )
			{
				using var img = new ImgArchive( File.OpenRead( Path.Combine( DefaultGameDir, rel ) ) );
				if ( img.Contains( name ) ) return img.Read( name );
			}
			return null;
		}
		name = Path.GetFileName( arg );
		return File.Exists( arg ) ? File.ReadAllBytes( arg ) : null;
	}

	// col-survey [carpeta del juego]
	public static int Survey( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var versions = new SortedDictionary<string, int>();
		var stats = new SortedDictionary<string, int>();
		var examples = new Dictionary<string, string>();
		var materials = new SortedDictionary<int, long>();
		var names = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		int files = 0, errors = 0, models = 0, dupNames = 0, maxVerts = 0, maxTris = 0;
		long spheres = 0, boxes = 0, verts = 0, tris = 0, shadowTris = 0, lines = 0;
		long zUpFormula = 0, zDownFormula = 0, outwardFormula = 0, inwardFormula = 0;

		void Stat( string k, string example = null )
		{
			stats[k] = stats.GetValueOrDefault( k ) + 1;
			if ( example != null ) examples.TryAdd( k, example );
		}

		foreach ( var (label, read) in AllCols( dir ) )
		{
			files++;
			List<ColModel> list;
			try { list = ColFile.Parse( read() ); }
			catch ( Exception e ) when ( e is InvalidDataException or ArgumentException or IndexOutOfRangeException )
			{
				errors++;
				Console.WriteLine( $"ERROR {label}: {e.Message}" );
				continue;
			}
			if ( list.Count == 0 ) Stat( "archivos sin modelos", label );
			foreach ( var m in list )
			{
				models++;
				versions[m.Version.ToString()] = versions.GetValueOrDefault( m.Version.ToString() ) + 1;
				if ( names.TryGetValue( m.Name, out var other ) ) { dupNames++; Stat( "nombre repetido", $"{m.Name}: {other} y {label}" ); }
				else names[m.Name] = label;
				if ( m.IsEmpty ) Stat( "modelo vacío", label );
				if ( m.FaceGroups.Length > 0 ) Stat( "con grupos de caras", label );
				if ( m.ShadowTriangles.Length > 0 ) Stat( "con malla de sombra", label );
				if ( m.LineCount > 0 ) Stat( "con líneas", label );
				if ( m.Spheres.Length > 0 && m.Boxes.Length == 0 && m.Triangles.Length == 0 ) Stat( "solo esferas", label );
				if ( m.Triangles.Length > 0 && m.Version != ColVersion.Coll )
				{
					var hasFlag8 = (m.Flags & 8) != 0;
					if ( hasFlag8 != (m.FaceGroups.Length > 0) ) Stat( "flag 8 inconsistente con los grupos", label );
					foreach ( var g in m.FaceGroups )
						if ( g.First > g.Last || g.Last >= m.Triangles.Length ) { Stat( "grupo de caras fuera de rango", label ); break; }
				}
				if ( (m.Flags & 1) != 0 ) Stat( "flag 1 (conos)", label );
				spheres += m.Spheres.Length; boxes += m.Boxes.Length; verts += m.Vertices.Length; tris += m.Triangles.Length;
				shadowTris += m.ShadowTriangles.Length; lines += m.LineCount;
				maxVerts = Math.Max( maxVerts, m.Vertices.Length ); maxTris = Math.Max( maxTris, m.Triangles.Length );

				foreach ( var s in m.Spheres ) Bump( materials, s.Surface.Material );
				foreach ( var b in m.Boxes ) Bump( materials, b.Surface.Material );
				foreach ( var t in m.Triangles ) Bump( materials, t.Material );

				// Sentido: normal del juego (C − A) × (B − A) (CColTrianglePlane) contra la vertical y contra "hacia afuera".
				var center = new RwV3( (m.BoundsMin.X + m.BoundsMax.X) / 2, (m.BoundsMin.Y + m.BoundsMax.Y) / 2, (m.BoundsMin.Z + m.BoundsMax.Z) / 2 );
				foreach ( var t in m.Triangles )
				{
					var va = m.Vertices[t.A]; var vb = m.Vertices[t.B]; var vc = m.Vertices[t.C];
					var n = RwV3.Cross( vc - va, vb - va );
					var len = n.Length;
					if ( len < 1e-9f ) { Stat( "triángulo degenerado" ); continue; }
					var nz = n.Z / len;
					if ( nz > 0.9f ) zUpFormula++; else if ( nz < -0.9f ) zDownFormula++;
					var centroid = new RwV3( (va.X + vb.X + vc.X) / 3, (va.Y + vb.Y + vc.Y) / 3, (va.Z + vb.Z + vc.Z) / 3 );
					if ( RwV3.Dot( n, centroid - center ) > 0 ) outwardFormula++; else inwardFormula++;
				}
			}
		}

		Console.WriteLine( $"\n{files} archivos COL, {models} modelos, {errors} errores, {dupNames} nombres repetidos, {sw.Elapsed.TotalSeconds:F1} s" );
		Console.WriteLine( $"{spheres:N0} esferas, {boxes:N0} cajas, {lines:N0} líneas, {verts:N0} vértices (máx. {maxVerts}), {tris:N0} triángulos (máx. {maxTris}), {shadowTris:N0} triángulos de sombra" );
		Console.WriteLine( "Versiones:" );
		foreach ( var kv in versions ) Console.WriteLine( $"  {kv.Key,-6} {kv.Value}" );
		Console.WriteLine( $"Normal del juego (C−A)×(B−A): casi horizontales hacia arriba {zUpFormula:N0}, hacia abajo {zDownFormula:N0}; hacia afuera del centro {outwardFormula:N0}, hacia adentro {inwardFormula:N0}" );
		Console.WriteLine( "Estadísticas:" );
		foreach ( var kv in stats ) Console.WriteLine( $"  {kv.Key,-44} {kv.Value,7}{(examples.TryGetValue( kv.Key, out var ex ) ? "   ej: " + ex : "")}" );
		var unknown = materials.Where( kv => kv.Key >= SurfaceTable.Count ).ToList();
		Console.WriteLine( $"Materiales usados: {materials.Count} distintos, {unknown.Count} fuera de 0..{SurfaceTable.Count - 1}" );
		foreach ( var kv in unknown ) Console.WriteLine( $"  material {kv.Key}: {kv.Value}" );
		return errors == 0 ? 0 : 2;
	}

	static void Bump( SortedDictionary<int, long> d, int k ) => d[k] = d.GetValueOrDefault( k ) + 1;

	// col-dump <img:nombre.col | ruta.col> [modelo]
	public static int Dump( string[] a )
	{
		if ( a.Length < 1 ) { Console.Error.WriteLine( "uso: col-dump <img:nombre.col | ruta.col> [modelo]" ); return 1; }
		var data = Load( a[0], out var name );
		if ( data == null ) { Console.Error.WriteLine( $"{a[0]}: no encontrado" ); return 1; }
		var models = ColFile.Parse( data );
		Console.WriteLine( $"{name}: {models.Count} modelos" );
		foreach ( var m in models )
		{
			if ( a.Length > 1 && !m.Name.Equals( a[1], StringComparison.OrdinalIgnoreCase ) ) continue;
			Console.WriteLine( $"  {m.Name} id {m.ModelId} {m.Version} flags {m.Flags}: {m.Spheres.Length} esferas, {m.Boxes.Length} cajas, {m.LineCount} líneas, {m.Vertices.Length} vért., {m.Triangles.Length} tri., {m.FaceGroups.Length} grupos, sombra {m.ShadowTriangles.Length} tri. caja {m.BoundsMin}–{m.BoundsMax} esfera {m.BoundsSphere.Center} r {m.BoundsSphere.Radius:0.###}" );
			if ( a.Length > 1 )
			{
				foreach ( var s in m.Spheres ) Console.WriteLine( $"    esfera {s.Center} r {s.Radius:0.###} mat {s.Surface.Material} flag {s.Surface.Flag}" );
				foreach ( var b in m.Boxes ) Console.WriteLine( $"    caja {b.Min}–{b.Max} mat {b.Surface.Material} flag {b.Surface.Flag}" );
				foreach ( var t in m.Triangles.Take( 20 ) ) Console.WriteLine( $"    tri {t.A},{t.B},{t.C} mat {t.Material} luz {t.Light}" );
			}
		}
		return 0;
	}

	// col-hash <img:nombre.col | ruta.col> ... : una línea por modelo con MD5 de cada bloque (para validar contra DragonFF)
	public static int Hash( string[] a )
	{
		using var md5 = MD5.Create();
		string H( byte[] b ) => b == null ? "-" : Convert.ToHexString( md5.ComputeHash( b ) ).ToLowerInvariant();
		static byte[] V3s( IEnumerable<RwV3> v ) { var l = new List<byte>(); foreach ( var x in v ) { l.AddRange( BitConverter.GetBytes( x.X ) ); l.AddRange( BitConverter.GetBytes( x.Y ) ); l.AddRange( BitConverter.GetBytes( x.Z ) ); } return l.ToArray(); }
		static byte[] Tris( IEnumerable<ColTriangle> ts ) { var l = new List<byte>(); foreach ( var t in ts ) foreach ( var v in new[] { t.A, t.B, t.C, t.Material, t.Light } ) l.AddRange( BitConverter.GetBytes( v ) ); return l.ToArray(); }
		static byte[] Surf( ColSurface s ) => new[] { s.Material, s.Flag, s.Brightness, s.Light };

		foreach ( var arg in a )
		{
			var data = Load( arg, out var name );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			List<ColModel> list;
			try { list = ColFile.Parse( data ); }
			catch ( InvalidDataException e ) { Console.WriteLine( $"{name}\tERROR\t{e.Message}" ); continue; }
			Console.WriteLine( $"{name}\tFILE\t{list.Count}" );
			for ( var i = 0; i < list.Count; i++ )
			{
				var m = list[i];
				var sph = new List<byte>();
				foreach ( var s in m.Spheres ) { sph.AddRange( V3s( new[] { s.Center } ) ); sph.AddRange( BitConverter.GetBytes( s.Radius ) ); sph.AddRange( Surf( s.Surface ) ); }
				var box = new List<byte>();
				foreach ( var b in m.Boxes ) { box.AddRange( V3s( new[] { b.Min, b.Max } ) ); box.AddRange( Surf( b.Surface ) ); }
				Console.WriteLine( string.Join( "\t", name, "MODEL", i, m.Name, (int)m.Version, m.Spheres.Length, m.Boxes.Length, m.Vertices.Length, m.Triangles.Length, m.FaceGroups.Length,
					m.ShadowVertices.Length, m.ShadowTriangles.Length, m.Flags, H( sph.ToArray() ), H( box.ToArray() ), H( V3s( m.Vertices ) ), H( Tris( m.Triangles ) ),
					H( V3s( m.ShadowVertices ) ), H( Tris( m.ShadowTriangles ) ) ) );
			}
		}
		return 0;
	}

	// surf-dump [carpeta del juego]
	public static int SurfDump( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var t = SurfaceTable.Parse( File.ReadAllBytes( Path.Combine( dir, "data/surfinfo.dat" ) ), File.ReadAllBytes( Path.Combine( dir, "data/surfaud.dat" ) ), File.ReadAllBytes( Path.Combine( dir, "data/surface.dat" ) ) );
		var fileOrder = new List<string>();
		foreach ( var line in File.ReadLines( Path.Combine( dir, "data/surfinfo.dat" ) ) )
		{
			var l = line.Trim();
			if ( l.Length == 0 || l[0] == '#' ) continue;
			fileOrder.Add( l.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries )[0] );
		}
		var sameOrder = fileOrder.SequenceEqual( SurfaceTable.Names );
		Console.WriteLine( $"surfinfo.dat: {fileOrder.Count} filas; nombres desconocidos: {t.UnknownNames.Count}; el orden del archivo {(sameOrder ? "coincide" : "NO coincide")} con eSurfaceType" );
		var withData = t.Surfaces.Count( s => s.TyreGrip != 0 || s.Adhesion != AdhesionGroup.Rubber || s.Footsteps || s.Water );
		Console.WriteLine( $"{withData} superficies con datos" );
		Console.WriteLine( "Adhesión:" );
		for ( var i = 0; i < 6; i++ ) Console.WriteLine( "  " + string.Join( " ", Enumerable.Range( 0, 6 ).Select( j => t.AdhesiveLimits[i, j].ToString( "0.0" ).PadLeft( 4 ) ) ) );
		foreach ( var s in t.Surfaces.Take( 12 ) )
			Console.WriteLine( $"  {s.Id,3} {s.Name,-22} {s.Adhesion,-6} grip {s.TyreGrip} wet {s.WetGrip} skid {s.Skidmark} fric {s.FrictionEffect} agua {s.Water} cristal {s.Glass} bala {s.Bullet} audio hormigón {s.AudioConcrete}" );
		return t.UnknownNames.Count == 0 && sameOrder ? 0 : 2;
	}
}
