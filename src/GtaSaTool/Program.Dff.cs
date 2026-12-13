using System.Security.Cryptography;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;

static partial class DffCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";
	static readonly string[] Imgs = { "models/gta3.img", "models/gta_int.img", "models/player.img", "models/cutscene.img" };

	/// <summary>Todos los DFF de la instalación: los de los IMG y los sueltos de <c>models/</c>.</summary>
	internal static IEnumerable<(string Label, Func<byte[]> Read)> AllDffs( string dir )
	{
		foreach ( var rel in Imgs )
		{
			var p = Path.Combine( dir, rel );
			if ( !File.Exists( p ) ) continue;
			var img = new ImgArchive( File.OpenRead( p ) );
			foreach ( var e in img.Entries )
				if ( e.Name.EndsWith( ".dff", StringComparison.OrdinalIgnoreCase ) )
				{
					var entry = e;
					yield return ($"{rel}:{e.Name}", () => img.Read( entry ));
				}
			img.Dispose();
		}
		var models = Path.Combine( dir, "models" );
		if ( Directory.Exists( models ) )
			foreach ( var f in Directory.EnumerateFiles( models, "*.dff", SearchOption.AllDirectories ) )
				yield return (Path.GetRelativePath( dir, f ), () => File.ReadAllBytes( f ));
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

	// dff-survey [carpeta del juego]
	public static int Survey( string[] a )
	{
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) ) ?? DefaultGameDir;
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var versions = new SortedDictionary<string, int>();
		var chunks = new SortedDictionary<string, int>();
		var chunkFiles = new SortedDictionary<string, int>();
		var stats = new SortedDictionary<string, int>();
		var fx2d = new SortedDictionary<string, int>();
		var matfx = new SortedDictionary<string, int>();
		var pipelines = new SortedDictionary<string, int>();
		var atomicsHist = new SortedDictionary<int, int>();
		var examples = new Dictionary<string, string>();
		int files = 0, errors = 0, geoms = 0, maxVerts = 0;
		long tris = 0, verts = 0, windAgree = 0, windDisagree = 0, windZero = 0;

		void Stat( string k, string example = null )
		{
			stats[k] = stats.GetValueOrDefault( k ) + 1;
			if ( example != null ) examples.TryAdd( k, example );
		}

		foreach ( var (label, read) in AllDffs( dir ) )
		{
			files++;
			DffFile dff;
			try { dff = DffFile.Parse( read() ); }
			catch ( Exception e ) when ( e is InvalidDataException or ArgumentException or IndexOutOfRangeException )
			{
				errors++;
				Console.WriteLine( $"ERROR {label}: {e.Message}" );
				continue;
			}

			versions[$"{dff.LibraryVersion:X}"] = versions.GetValueOrDefault( $"{dff.LibraryVersion:X}" ) + 1;
			foreach ( var kv in dff.ChunkCounts )
			{
				chunks[kv.Key] = chunks.GetValueOrDefault( kv.Key ) + kv.Value;
				chunkFiles[kv.Key] = chunkFiles.GetValueOrDefault( kv.Key ) + 1;
				examples.TryAdd( "chunk " + kv.Key, label );
			}
			atomicsHist[dff.Atomics.Count] = atomicsHist.GetValueOrDefault( dff.Atomics.Count ) + 1;
			if ( dff.LightCount > 0 ) Stat( "archivos con luces RW", label );
			if ( dff.CameraCount > 0 ) Stat( "archivos con cámaras RW", label );
			if ( dff.CollisionData != null ) Stat( "archivos con colisión incrustada", label );
			if ( dff.HasUvAnimDictionary ) Stat( "archivos con diccionario UV anim", label );
			if ( dff.ExtraTopLevelChunks > 0 ) Stat( "archivos con chunks tras el Clump", label );

			// Regla del juego para objetos (un modelo por DFF): atómico normal y dañado.
			var normal = dff.ObjectAtomic( false );
			var damaged = dff.ObjectAtomic( true );
			if ( normal == null ) Stat( "archivos sin atómico normal (solo _dam)", label );
			if ( damaged != null ) Stat( "archivos con atómico _dam", label );
			var normals = dff.Atomics.Count( x => !DffFile.NameAndDamage( dff.Frames[x.FrameIndex].Name ).Damaged );
			if ( normals > 1 ) Stat( "archivos con >1 atómico normal (gana el último)", label );
			if ( normal != null )
			{
				var fr = dff.Frames[normal.FrameIndex];
				var identity = fr.Position.Length < 1e-4f && MathF.Abs( fr.Right.X - 1 ) < 1e-4f && MathF.Abs( fr.Up.Y - 1 ) < 1e-4f && MathF.Abs( fr.At.Z - 1 ) < 1e-4f;
				if ( !identity ) Stat( "atómico de objeto con frame no identidad (el juego lo ignora)", $"{label} frame '{fr.Name}' pos {fr.Position}" );
				if ( fr.Parent >= 0 && dff.Frames[fr.Parent].Parent >= 0 ) Stat( "atómico de objeto con frame anidado", label );
			}
			foreach ( var at in dff.Atomics )
				if ( at.PipelineId is uint pid ) pipelines[$"0x{pid:X8}"] = pipelines.GetValueOrDefault( $"0x{pid:X8}" ) + 1;
				else pipelines["(sin pipeline)"] = pipelines.GetValueOrDefault( "(sin pipeline)" ) + 1;

			foreach ( var g in dff.Geometries )
			{
				geoms++;
				verts += g.VertexCount;
				maxVerts = Math.Max( maxVerts, g.VertexCount );
				if ( g.Normals != null ) Stat( "geom con normales" );
				if ( g.Prelit != null ) Stat( "geom con prelight" );
				if ( g.NightColors != null ) Stat( "geom con prelight nocturno" );
				if ( g.Prelit == null && g.NightColors != null ) Stat( "geom con noche y sin prelight de día", label );
				Stat( $"geom con {g.TexCoordSetCount} juegos UV", label );
				if ( g.ModulateMaterialColor ) Stat( "geom con MODULATEMATERIALCOLOR" );
				if ( g.IsNative ) Stat( "geom nativa", label );
				if ( g.MorphTargetCount > 1 ) Stat( "geom con >1 morph target", label );
				if ( g.HasSkin ) Stat( "geom con skin" );
				if ( g.HasBreakable ) Stat( "geom rompible (Breakable)", label );
				if ( g.InstancedMaterials > 0 ) Stat( "geom con materiales reutilizados", label );
				if ( g.BinMesh == null ) Stat( "geom sin Bin Mesh", label );
				else Stat( g.BinMesh.IsTriStrip ? "Bin Mesh en tiras" : "Bin Mesh en lista", label );
				if ( g.Triangles.Length == 0 && g.TriangleCount > 0 ) Stat( "geom sin triángulos en el Struct", label );

				var render = g.RenderTriangles();
				tris += render.Count;
				// ¿Los triángulos del Bin Mesh son los del Struct? (mismo conjunto, ignorando rotación y degenerados)
				if ( g.BinMesh != null && g.Triangles.Length > 0 )
				{
					var a1 = Normalized( g.Triangles ); var b1 = Normalized( render );
					if ( a1.SequenceEqual( b1 ) ) Stat( "Bin Mesh = Struct (mismos triángulos)" );
					else Stat( "Bin Mesh ≠ Struct", $"{label}: struct {a1.Count}, binmesh {b1.Count}" );
				}
				// Sentido de los triángulos contra las normales de los vértices: cruz(p1 - p0, p2 - p0) · (n0 + n1 + n2).
				if ( g.Normals != null )
					foreach ( var t in render )
					{
						var p = g.Positions; var n = g.Normals;
						var face = RwV3.Cross( p[t.V1] - p[t.V0], p[t.V2] - p[t.V0] );
						var d = RwV3.Dot( face, n[t.V0] + n[t.V1] + n[t.V2] );
						if ( d > 1e-9f ) windAgree++; else if ( d < -1e-9f ) windDisagree++; else windZero++;
					}

				foreach ( var m in g.Materials.Distinct() )
				{
					if ( m.Texture == null ) Stat( "material sin textura" );
					else if ( !string.IsNullOrEmpty( m.Texture.Mask ) ) Stat( "material con máscara", $"{label}: {m.Texture.Name}/{m.Texture.Mask}" );
					if ( m.Color.A < 255 ) Stat( "material con alfa de color < 255", label );
					if ( m.MatFxType != 0 ) matfx[$"tipo {m.MatFxType} [{string.Join( ",", m.MatFxEffects.Select( x => x.Type ) )}]"] = matfx.GetValueOrDefault( $"tipo {m.MatFxType} [{string.Join( ",", m.MatFxEffects.Select( x => x.Type ) )}]" ) + 1;
					if ( m.Reflection != null ) Stat( "material con reflexión SA" );
					if ( m.SpecularMap != null ) Stat( "material con especular SA" );
					if ( m.UvAnimations.Count > 0 ) Stat( "material con UV anim", $"{label}: {string.Join( ",", m.UvAnimations )}" );
				}
				foreach ( var e in g.Effects2d )
				{
					var decoded = e.Light != null || e.ParticleName != null || e.EnEx != null || e.RoadSign != null || e.PedAttractor != null
						|| e.Escalator != null || e.Type == Dff2dEffectType.CoverPoint && e.Data.Length == 12 || e.Type == Dff2dEffectType.TriggerPoint && e.Data.Length == 4;
					var k = $"{e.Type} {e.Data.Length} B{(decoded ? "" : " (sin decodificar)")}";
					fx2d[k] = fx2d.GetValueOrDefault( k ) + 1;
					examples.TryAdd( "2dfx " + k, label );
				}
			}
		}

		Console.WriteLine( $"\n{files} DFF, {errors} errores, {geoms} geometrías, {verts:N0} vértices (máx. {maxVerts} en una), {tris:N0} triángulos, {sw.Elapsed.TotalSeconds:F1} s" );
		Console.WriteLine( "Versiones RW:" );
		foreach ( var kv in versions ) Console.WriteLine( $"  {kv.Key,-8} {kv.Value}" );
		Console.WriteLine( "Atómicos por archivo:" );
		foreach ( var kv in atomicsHist ) Console.WriteLine( $"  {kv.Key,3}: {kv.Value}" );
		Console.WriteLine( $"Sentido de triángulos vs normales: {windAgree:N0} coinciden (antihorario visto desde la normal), {windDisagree:N0} al revés, {windZero:N0} nulos" );
		Console.WriteLine( "Extensiones (contexto:chunk → chunks / archivos, ej.):" );
		foreach ( var kv in chunks ) Console.WriteLine( $"  {kv.Key,-32} {kv.Value,7} / {chunkFiles[kv.Key],6}   ej: {examples.GetValueOrDefault( "chunk " + kv.Key )}" );
		Console.WriteLine( "Estadísticas:" );
		foreach ( var kv in stats ) Console.WriteLine( $"  {kv.Key,-58} {kv.Value,7}{(examples.TryGetValue( kv.Key, out var ex ) ? "   ej: " + ex : "")}" );
		Console.WriteLine( "Pipelines de atómico:" );
		foreach ( var kv in pipelines ) Console.WriteLine( $"  {kv.Key,-16} {kv.Value}" );
		Console.WriteLine( "MatFX (tipo [efectos]):" );
		foreach ( var kv in matfx ) Console.WriteLine( $"  {kv.Key,-16} {kv.Value}" );
		Console.WriteLine( "2DFX:" );
		foreach ( var kv in fx2d ) Console.WriteLine( $"  {kv.Key,-36} {kv.Value,6}   ej: {examples.GetValueOrDefault( "2dfx " + kv.Key )}" );
		return errors == 0 ? 0 : 2;
	}

	/// <summary>Triángulos sin degenerados, rotados para empezar por el índice menor (conserva el sentido), con material.</summary>
	static List<(int, int, int, int)> Normalized( IEnumerable<DffTriangle> ts )
	{
		var list = new List<(int, int, int, int)>();
		foreach ( var t in ts )
		{
			if ( t.IsDegenerate ) continue;
			int a = t.V0, b = t.V1, c = t.V2;
			if ( b < a && b < c ) (a, b, c) = (b, c, a);
			else if ( c < a && c < b ) (a, b, c) = (c, a, b);
			list.Add( (a, b, c, t.Material) );
		}
		list.Sort();
		return list;
	}

	// dff-dump <img:nombre.dff | ruta.dff>
	public static int Dump( string[] a )
	{
		if ( a.Length < 1 ) { Console.Error.WriteLine( "uso: dff-dump <img:nombre.dff | ruta.dff>" ); return 1; }
		var data = Load( a[0], out var name );
		if ( data == null ) { Console.Error.WriteLine( $"{a[0]}: no encontrado" ); return 1; }
		var dff = DffFile.Parse( data );
		Console.WriteLine( $"{name}: RW {dff.LibraryVersion:X}, {dff.Frames.Count} frames, {dff.Geometries.Count} geometrías, {dff.Atomics.Count} atómicos, {dff.LightCount} luces{(dff.CollisionData != null ? $", colisión {dff.CollisionData.Length} B" : "")}" );
		for ( var i = 0; i < dff.Frames.Count; i++ )
		{
			var f = dff.Frames[i];
			Console.WriteLine( $"  frame {i} '{f.Name}' padre {f.Parent} pos {f.Position} right {f.Right} up {f.Up} at {f.At}{(f.HAnimId >= 0 ? $" hanim {f.HAnimId}" : "")}" );
		}
		var chosen = dff.ObjectAtomic();
		for ( var i = 0; i < dff.Atomics.Count; i++ )
		{
			var at = dff.Atomics[i];
			Console.WriteLine( $"  atómico {i}: frame {at.FrameIndex} '{dff.Frames[at.FrameIndex].Name}' geom {at.GeometryIndex} flags {at.Flags}{(at.PipelineId is uint p ? $" pipeline 0x{p:X8}" : "")}{(at == chosen ? "  ← el del modelo de objeto" : "")}" );
		}
		for ( var i = 0; i < dff.Geometries.Count; i++ )
		{
			var g = dff.Geometries[i];
			Console.WriteLine( $"  geom {i}: flags {g.Flags} vért {g.VertexCount} tri {g.TriangleCount} (render {g.RenderTriangles().Count}) uv {g.TexCoordSetCount} normales {g.Normals != null} prelight {g.Prelit != null} noche {g.NightColors != null} binmesh {(g.BinMesh == null ? "-" : g.BinMesh.IsTriStrip ? "tiras" : "lista")} esfera {g.BoundingSphere.Center} r {g.BoundingSphere.Radius:0.###}" );
			if ( g.VertexCount > 0 )
			{
				var min = g.Positions.Aggregate( ( x, y ) => new RwV3( MathF.Min( x.X, y.X ), MathF.Min( x.Y, y.Y ), MathF.Min( x.Z, y.Z ) ) );
				var max = g.Positions.Aggregate( ( x, y ) => new RwV3( MathF.Max( x.X, y.X ), MathF.Max( x.Y, y.Y ), MathF.Max( x.Z, y.Z ) ) );
				Console.WriteLine( $"    caja {min} – {max}" );
			}
			for ( var m = 0; m < g.Materials.Count; m++ )
			{
				var mt = g.Materials[m];
				Console.WriteLine( $"    mat {m}: color {mt.Color} tex '{mt.Texture?.Name}'{(string.IsNullOrEmpty( mt.Texture?.Mask ) ? "" : $" máscara '{mt.Texture.Mask}'")} filtro {mt.Texture?.Filter} dir {mt.Texture?.AddressU}/{mt.Texture?.AddressV} amb/spec/dif {mt.Ambient:0.##}/{mt.Specular:0.##}/{mt.Diffuse:0.##}"
					+ (mt.MatFxType != 0 ? $" matfx {mt.MatFxType}" : "") + (mt.Reflection != null ? $" refl {mt.Reflection.Intensity:0.##}" : "") + (mt.SpecularMap != null ? $" spec {mt.SpecularMap.Level:0.##} '{mt.SpecularMap.Texture}'" : "") );
			}
			foreach ( var e in g.Effects2d )
				Console.WriteLine( $"    2dfx {e.Type} en {e.Position} ({e.Data.Length} B){(e.Light != null ? $" luz {e.Light.Color} corona '{e.Light.CoronaTexture}' tam {e.Light.CoronaSize} flags 0x{e.Light.Flags:X}" : "")}{(e.ParticleName != null ? $" '{e.ParticleName}'" : "")}{(e.EnEx != null ? $" enex '{e.EnEx.InteriorName}'" : "")}" );
		}
		return 0;
	}

	// dff-hash <img:nombre.dff | ruta.dff> ... : MD5 por geometría de posiciones, normales, prelight, UV, noche y triángulos (para DragonFF)
	public static int Hash( string[] a )
	{
		using var md5 = MD5.Create();
		string H( byte[] b ) => b == null ? "-" : Convert.ToHexString( md5.ComputeHash( b ) ).ToLowerInvariant();
		static byte[] V3s( RwV3[] v ) { if ( v == null ) return null; var b = new byte[v.Length * 12]; for ( var i = 0; i < v.Length; i++ ) { BitConverter.TryWriteBytes( b.AsSpan( i * 12 ), v[i].X ); BitConverter.TryWriteBytes( b.AsSpan( i * 12 + 4 ), v[i].Y ); BitConverter.TryWriteBytes( b.AsSpan( i * 12 + 8 ), v[i].Z ); } return b; }
		static byte[] Cols( RwRgba[] c ) { if ( c == null ) return null; var b = new byte[c.Length * 4]; for ( var i = 0; i < c.Length; i++ ) { b[i * 4] = c[i].R; b[i * 4 + 1] = c[i].G; b[i * 4 + 2] = c[i].B; b[i * 4 + 3] = c[i].A; } return b; }
		static byte[] Uvs( RwV2[] v ) { if ( v == null ) return null; var b = new byte[v.Length * 8]; for ( var i = 0; i < v.Length; i++ ) { BitConverter.TryWriteBytes( b.AsSpan( i * 8 ), v[i].U ); BitConverter.TryWriteBytes( b.AsSpan( i * 8 + 4 ), v[i].V ); } return b; }
		static byte[] Tris( IEnumerable<(int, int, int, int)> ts ) { var l = new List<byte>(); foreach ( var (x, y, z, m) in ts ) foreach ( var v in new[] { x, y, z, m } ) l.AddRange( BitConverter.GetBytes( v ) ); return l.ToArray(); }

		foreach ( var arg in a )
		{
			var data = Load( arg, out var name );
			if ( data == null ) { Console.Error.WriteLine( $"{arg}: no encontrado" ); continue; }
			DffFile dff;
			try { dff = DffFile.Parse( data ); }
			catch ( InvalidDataException e ) { Console.WriteLine( $"{name}\tERROR\t{e.Message}" ); continue; }
			var frames = string.Join( "|", dff.Frames.Select( f => f.Name ) );
			var fxs = dff.Geometries.SelectMany( g => g.Effects2d ).ToList();
			var fxPos = new List<byte>();
			foreach ( var e in fxs ) fxPos.AddRange( V3s( new[] { e.Position } ) );
			Console.WriteLine( $"{name}\tFILE\t{dff.Frames.Count}\t{dff.Geometries.Count}\t{dff.Atomics.Count}\t{frames}\t{fxs.Count}\t{H( fxPos.ToArray() )}\t{string.Join( ",", dff.Atomics.Select( x => $"{x.FrameIndex}/{x.GeometryIndex}" ) )}" );
			for ( var i = 0; i < dff.Geometries.Count; i++ )
			{
				var g = dff.Geometries[i];
				var mats = string.Join( "|", g.Materials.Select( m => $"{m.Texture?.Name ?? ""}:{m.Color}" ) );
				var structTris = g.Triangles.Select( t => (t.V0, t.V1, t.V2, t.Material) );
				Console.WriteLine( string.Join( "\t", name, "GEOM", i, g.VertexCount, g.TriangleCount, g.Materials.Count, H( V3s( g.Positions ) ), H( V3s( g.Normals ) ), H( Cols( g.Prelit ) ),
					H( Uvs( g.TexCoords.Count > 0 ? g.TexCoords[0] : null ) ), H( Cols( g.NightColors ) ), H( Tris( structTris ) ), H( Tris( Normalized( g.RenderTriangles() ) ) ), mats ) );
			}
		}
		return 0;
	}
}
