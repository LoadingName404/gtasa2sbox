using System.Runtime.InteropServices;
using GtaSa.Formats.Col;
using GtaSa.Formats.Dff;

namespace GtaSa.Mount;

/// <summary>
/// Vértice de los modelos del juego. <c>Color</c> = prelight de día (luz horneada, RwRGBA); <c>TexCoord(4)</c> = prelight
/// de noche en 0–1 (plugin de colores extra de <c>CCustomBuildingDNPipeline</c>). Los lee el shader del mundo (02f).
/// </summary>
[StructLayout( LayoutKind.Sequential )]
public struct GtaModelVertex
{
	[Sandbox.VertexLayout.Position] public Vector3 Position;
	[Sandbox.VertexLayout.Normal] public Vector3 Normal;
	[Sandbox.VertexLayout.Tangent] public Vector4 Tangent;
	[Sandbox.VertexLayout.TexCoord] public Vector2 TexCoord;
	[Sandbox.VertexLayout.Color] public Color32 Color;
	[Sandbox.VertexLayout.TexCoord( 4 )] public Vector4 Night;
}

/// <summary>
/// Modelo de un DFF: <c>mount://gtasa/models/&lt;modelo&gt;.vmdl</c>, armado con <c>Model.Builder</c> al pedirlo.
/// Sigue la regla del juego para objetos del mapa (<see cref="DffFile.ObjectAtomic"/>): el último atómico que no es
/// <c>_dam</c>, sin la transformación de su frame, en el origen del objeto. Una malla por material, en el orden del
/// archivo. Con la colisión del COL del mismo nombre (02c, <see cref="ColIndex"/>), en el mismo modelo. Los vehículos, peds y objetos animados (clumps con jerarquía) son de fases posteriores:
/// aquí salen solo con ese atómico.
/// </summary>
/// <param name="file">Archivo de la instalación que contiene el DFF (IMG o suelto).</param>
/// <param name="offset">Posición del DFF dentro del archivo.</param>
/// <param name="length">Tamaño en bytes (en un IMG, redondeado al sector).</param>
/// <param name="model">Nombre del modelo (el DFF sin extensión, en minúsculas).</param>
/// <param name="txd">TXD del IDE, o null para tomarlo de <see cref="IdeModelInfo"/> (<see cref="ModelMaterials.ResolveTxd"/>).</param>
public sealed class DffModelLoader( string file, long offset, long length, string model, string txd ) : ResourceLoader<GtaSaMount>
{
	/// <summary>
	/// Pedido con <c>Model.LoadAsync</c> (el streaming, el menú de Sandbox): espera al shader del mundo (02f) para que los
	/// materiales no salgan con el respaldo. s&amp;box cachea el modelo por ruta: lo que se arme antes de tener el shader
	/// queda con complex hasta reiniciar.
	/// <para>
	/// Tarea 02k (picos de 30–50 ms al cruzar el mapa, medidos con el streaming): lo que no crea recursos de s&amp;box va en un hilo
	/// de trabajo (leer y parsear el DFF y su COL, armar los vértices, leer y decodificar sus texturas con
	/// <see cref="TxdTextureLoader.PrepareAhead"/>, un TXD una sola vez); en el hilo principal quedan materiales, mallas y el
	/// modelo (<see cref="Finish"/>).
	/// </para>
	/// </summary>
	protected override async Task<object> LoadAsync()
	{
		await WorldShader.LoadAsync();
		await GameTask.WorkerThread();
		var fs = Host.FileSystem;
		DffFile dff;
		try
		{
			dff = DffFile.Parse( ReadBytes( fs, file, offset, length ) );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			Log.Warning( $"[gtasa] {model}.dff: {e.Message}" );
			await GameTask.MainThread();
			return null;
		}
		var col = ColIndex.Read( fs, model );
		var geometry = Geometry( dff, model, false );
		if ( geometry != null )
		{
			try { TxdTextureLoader.PrepareAhead( fs, geometry.TextureNames.Select( t => (ModelMaterials.ResolveTxd( t, model, txd ), t) ) ); }
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				Log.Warning( $"[gtasa] {model}: texturas: {e.Message}" ); // las lee Texture.Load en el hilo principal
			}
		}
		await GameTask.MainThread();
		return geometry == null ? null : Finish( geometry, model, txd, col );
	}

	/// <summary>Pedido con <c>Model.Load</c>: se arma ya, con el shader del mundo si está compilado (si no, complex).</summary>
	protected override object Load()
	{
		DffFile dff;
		try
		{
			dff = DffFile.Parse( ReadBytes( Host.FileSystem, file, offset, length ) );
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			Log.Warning( $"[gtasa] {model}.dff: {e.Message}" );
			return null;
		}
		return Build( dff, model, txd, false, ColIndex.Read( Host.FileSystem, model ) );
	}

	internal static byte[] ReadBytes( BaseFileSystem fs, string file, long offset, long length )
	{
		using var stream = fs.OpenRead( file );
		var data = new byte[length];
		stream.Seek( offset, SeekOrigin.Begin );
		var got = 0;
		while ( got < data.Length )
		{
			var n = stream.Read( data, got, data.Length - got );
			if ( n <= 0 ) throw new InvalidDataException( $"{file} truncado." );
			got += n;
		}
		return data;
	}

	/// <summary>
	/// Arma el modelo de objeto de un DFF ya leído. Público para probar sin reiniciar el editor (hotload).
	/// <paramref name="col"/> = la colisión del juego para este modelo (<see cref="ColIndex.Read"/>), o null para no ponerle.
	/// El modelo <c>_dam</c> no lleva colisión propia: el juego usa la misma del objeto.
	/// </summary>
	public static Model Build( DffFile dff, string model, string txd, bool damaged = false, ColModel col = null )
	{
		var geometry = Geometry( dff, model, damaged );
		return geometry == null ? null : Finish( geometry, model, txd, col );
	}

	/// <summary>Una malla por material del DFF, lista para subir (sin recursos de s&amp;box: se arma en cualquier hilo).</summary>
	sealed class MeshData
	{
		public DffMaterial Material;
		public List<GtaModelVertex> Vertices;
		public List<int> Indices;
		public BBox Bounds;
		public bool VertexAlpha; // alfa de prelight < 255 en algún vértice de la malla (el juego mezcla esa malla)
	}

	/// <summary>El atómico del objeto ya convertido a vértices de s&amp;box, por material (<see cref="Geometry"/>).</summary>
	sealed class GeometryData
	{
		public DffGeometry G;
		public bool Damaged;
		public IReadOnlyList<Dff2dEffect> Effects;
		public List<MeshData> Meshes = new();
		public IEnumerable<string> TextureNames => Meshes.Select( m => m.Material.Texture?.Name ).Where( n => !string.IsNullOrEmpty( n ) ).Distinct();
	}

	/// <summary>
	/// La parte de <see cref="Build"/> que no toca recursos de s&amp;box (02k: corre en un hilo de trabajo): el atómico del objeto,
	/// posiciones, normales, tangentes y una malla por material.
	/// </summary>
	static GeometryData Geometry( DffFile dff, string model, bool damaged )
	{
		var atomic = dff.ObjectAtomic( damaged );
		if ( atomic == null )
		{
			Log.Warning( $"[gtasa] {model}.dff no tiene atómico {(damaged ? "_dam" : "normal")}" );
			return null;
		}
		var g = dff.Geometries[atomic.GeometryIndex];
		var tris = g.RenderTriangles();
		var data = new GeometryData { G = g, Damaged = damaged, Effects = damaged ? null : dff.ObjectEffects() };

		var posSbox = new Vector3[g.VertexCount];
		for ( var i = 0; i < posSbox.Length; i++ ) posSbox[i] = GtaSpaceSbox.ToSbox( g.Positions[i] );
		var normals = g.Normals != null ? g.Normals.Select( GtaSpaceSbox.DirToSbox ).ToArray() : ComputeNormals( posSbox, tris );
		var uv = g.TexCoords.Count > 0 ? g.TexCoords[0] : null;
		var tangents = ComputeTangents( posSbox, normals, uv, tris );

		for ( var m = 0; m < g.Materials.Count; m++ )
		{
			var remap = new Dictionary<int, int>();
			var verts = new List<GtaModelVertex>();
			var vertexAlpha = false; // alfa de prelight < 255 en algún vértice de la malla (el juego mezcla esa malla)
			var indices = new List<int>();
			BBox bounds = default;
			foreach ( var t in tris )
			{
				if ( t.Material != m ) continue;
				// Mismo orden que el juego: los dos espacios tienen la misma cara frontal (GtaSpace).
				int a = t.V0, b = GtaSpaceSbox.FlipWinding ? t.V2 : t.V1, c = GtaSpaceSbox.FlipWinding ? t.V1 : t.V2;
				foreach ( var vi in new[] { a, b, c } )
				{
					if ( !remap.TryGetValue( vi, out var ni ) )
					{
						ni = verts.Count;
						remap[vi] = ni;
						verts.Add( Vertex( g, vi, posSbox, normals, tangents, uv ) );
						vertexAlpha |= (g.Prelit != null && g.Prelit[vi].A < 255) || (g.NightColors != null && g.NightColors[vi].A < 255);
						bounds = ni == 0 ? new BBox( posSbox[vi], posSbox[vi] ) : bounds.AddPoint( posSbox[vi] );
					}
					indices.Add( ni );
				}
			}
			if ( indices.Count == 0 ) continue;
			data.Meshes.Add( new MeshData { Material = g.Materials[m], Vertices = verts, Indices = indices, Bounds = bounds, VertexAlpha = vertexAlpha } );
		}
		return data;
	}

	/// <summary>
	/// 02k, medida: el modelo que más hilo principal usó al armarse (<see cref="Finish"/>, con sus texturas), cuántos pasaron de
	/// 8 ms y cuántos se armaron. <see cref="ResetStats"/> las pone en cero (pruebas por script).
	/// </summary>
	public static float MainThreadMsMax { get; private set; }
	public static string MainThreadMsMaxModel { get; private set; }
	public static int MainThreadOver8Ms { get; private set; }
	public static int BuiltCount { get; private set; }
	public static void ResetStats() { MainThreadMsMax = 0; MainThreadMsMaxModel = null; MainThreadOver8Ms = 0; BuiltCount = 0; }

	/// <summary>Lo que crea recursos de s&amp;box (hilo principal): luces 2DFX, materiales y texturas, mallas, colisión y el modelo.</summary>
	static Model Finish( GeometryData data, string model, string txd, ColModel col )
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var result = FinishCore( data, model, txd, col );
		var ms = (float)sw.Elapsed.TotalMilliseconds;
		BuiltCount++;
		if ( ms > 8f ) MainThreadOver8Ms++;
		if ( ms > MainThreadMsMax ) { MainThreadMsMax = ms; MainThreadMsMaxModel = model; }
		return result;
	}

	static Model FinishCore( GeometryData data, string model, string txd, ColModel col )
	{
		var g = data.G;
		var damaged = data.Damaged;
		if ( !damaged ) ModelLights.Register( model, data.Effects ); // 02i: luces 2DFX del objeto

		var builder = Model.Builder.WithName( $"gtasa/models/{model}{(damaged ? "_dam" : "")}" );
		var meshes = 0;
		var missing = new List<string>();
		foreach ( var md in data.Meshes )
		{
			var material = ModelMaterials.Get( g, md.Material, model, txd, md.VertexAlpha, out var found );
			if ( !found ) missing.Add( md.Material.Texture?.Name ?? "?" );
			var mesh = new Mesh( material );
			mesh.CreateVertexBuffer( md.Vertices.Count, md.Vertices );
			mesh.CreateIndexBuffer( md.Indices.Count, md.Indices );
			mesh.Bounds = md.Bounds;
			builder.AddMesh( mesh );
			meshes++;
		}
		if ( missing.Count > 0 ) Log.Warning( $"[gtasa] {model}: texturas no encontradas: {string.Join( ", ", missing.Distinct() )}" );
		if ( meshes == 0 )
		{
			Log.Warning( $"[gtasa] {model}.dff no tiene triángulos" );
			return null;
		}
		if ( !damaged && col != null ) AddCollision( builder, col, $"gtasa/models/{model}" );
		return builder.Create();
	}

	/// <summary>
	/// Colisión del juego en el mismo modelo (<c>AddCollisionMesh</c>, un solo lado) con un surface de s&amp;box por triángulo, y la
	/// tabla de superficies del juego registrada con el nombre del modelo (<see cref="CollisionSurfaces.FromTrace"/>).
	/// </summary>
	static void AddCollision( ModelBuilder builder, ColModel col, string name )
	{
		var verts = new List<Vector3>();
		var indices = new List<int>();
		var table = ColGeometry.Build( col, verts, indices );
		if ( table == null ) return; // COL vacío (p. ej. vegetación, decoración): sin colisión, como en el juego
		foreach ( var material in table.Palette ) builder.AddSurface( CollisionSurfaces.SboxSurfaceFor( material ) );
		builder.AddCollisionMesh( verts, indices, table.Materials );
		CollisionSurfaces.Register( name, table );
	}

	static GtaModelVertex Vertex( DffGeometry g, int i, Vector3[] posSbox, Vector3[] normals, Vector4[] tangents, RwV2[] uv )
	{
		var v = new GtaModelVertex
		{
			Position = posSbox[i],
			Normal = normals[i],
			Tangent = tangents[i],
			TexCoord = uv != null ? GtaSpaceSbox.UvToSbox( uv[i] ) : Vector2.Zero,
		};
		// Sin prelight (lo iluminan solo las luces dinámicas en el juego): blanco. Sin noche: la de día (el pipeline
		// de día/noche no se usa si la geometría no trae colores nocturnos).
		var day = g.Prelit != null ? g.Prelit[i] : new RwRgba( 255, 255, 255, 255 );
		var night = g.NightColors != null ? g.NightColors[i] : day;
		v.Color = new Color32( day.R, day.G, day.B, day.A );
		v.Night = new Vector4( night.R / 255f, night.G / 255f, night.B / 255f, night.A / 255f );
		return v;
	}

	/// <summary>
	/// Normales suaves para las geometrías que no las traen (casi todo el mapa, que usa solo prelight): suma de las
	/// normales de cara (ponderadas por área) de los triángulos que comparten el vértice. APROXIMACIÓN: el juego no
	/// ilumina esas geometrías con luz direccional; s&amp;box necesita normales para su iluminación.
	/// </summary>
	static Vector3[] ComputeNormals( Vector3[] pos, List<DffTriangle> tris )
	{
		var n = new Vector3[pos.Length];
		foreach ( var t in tris )
		{
			var face = Vector3.Cross( pos[t.V1] - pos[t.V0], pos[t.V2] - pos[t.V0] );
			n[t.V0] += face; n[t.V1] += face; n[t.V2] += face;
		}
		for ( var i = 0; i < n.Length; i++ ) n[i] = n[i].LengthSquared > 1e-12f ? n[i].Normal : Vector3.Up;
		return n;
	}

	/// <summary>Tangentes por las derivadas de UV (Lengyel), ortogonalizadas contra la normal; w = sentido de la binormal.</summary>
	static Vector4[] ComputeTangents( Vector3[] pos, Vector3[] normals, RwV2[] uv, List<DffTriangle> tris )
	{
		var tan = new Vector3[pos.Length];
		var bit = new Vector3[pos.Length];
		if ( uv != null )
			foreach ( var t in tris )
			{
				var e1 = pos[t.V1] - pos[t.V0]; var e2 = pos[t.V2] - pos[t.V0];
				float du1 = uv[t.V1].U - uv[t.V0].U, dv1 = uv[t.V1].V - uv[t.V0].V;
				float du2 = uv[t.V2].U - uv[t.V0].U, dv2 = uv[t.V2].V - uv[t.V0].V;
				var det = du1 * dv2 - du2 * dv1;
				if ( MathF.Abs( det ) < 1e-12f ) continue;
				var r = 1f / det;
				var sdir = (e1 * dv2 - e2 * dv1) * r;
				var tdir = (e2 * du1 - e1 * du2) * r;
				foreach ( var vi in new[] { t.V0, t.V1, t.V2 } ) { tan[vi] += sdir; bit[vi] += tdir; }
			}
		var result = new Vector4[pos.Length];
		for ( var i = 0; i < pos.Length; i++ )
		{
			var n = normals[i];
			var t = tan[i] - n * Vector3.Dot( n, tan[i] );
			if ( t.LengthSquared < 1e-12f ) t = MathF.Abs( n.x ) < 0.9f ? Vector3.Cross( n, Vector3.Forward ) : Vector3.Cross( n, Vector3.Left );
			t = t.Normal;
			var w = Vector3.Dot( Vector3.Cross( n, t ), bit[i] ) < 0 ? -1f : 1f;
			result[i] = new Vector4( t.x, t.y, t.z, w );
		}
		return result;
	}
}
