using GtaSa.Formats;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// Un objeto roto en pedazos (tarea 02o): port de <c>BreakObject_c</c> (<c>BreakManager_c</c>). Los grupos salen de
/// <see cref="BreakPieces.Build"/> (biblioteca: <c>SetBreakInfo</c>, <c>CalcGroupCenter</c>, <c>SetGroupData</c>) y aquí se mueven
/// como en <c>BreakObject_c::Update</c> (0x59E220): gravedad de 1/125 m por paso², giro libre los primeros 5 cuadros y después se
/// acuestan sobre su eje más delgado; contra el suelo (una línea vertical al romperse, <c>ProcessVerticalLine</c>) rebotan
/// con 0,85 / 0,8 y se paran por debajo de 0,05 m por paso. Viven 256–288 cuadros (32–64 tras pararse si se destrozó por
/// caras) y se dibujan con el color de vértice × color del material + el ambiente del cuadro.
/// <para>
/// En el juego los pedazos no son cuerpos rígidos: no chocan con nada más que con el suelo. Así se portan (no se inventan
/// gibs con física). Cada grupo es un objeto con su malla fija y su transformación (la <c>m_Matrix</c> del grupo).
/// APROXIMACIONES: el juego cuenta cuadros (aquí a 30 por segundo, <c>APP_MAX_FPS</c>) y desvanece con alfa = cuadros × 2
/// (× 8 por caras); aquí el pedazo desaparece de golpe al final. Destrozado por caras con más de <see cref="MaxPieces"/>
/// triángulos, los vecinos se juntan en un pedazo. Sin el humo (<c>SmokeII3expand</c>) ni las chispas al tocar el suelo.
/// </para>
/// Local a cada cliente (no se guarda ni va por red).
/// </summary>
[Title( "GTA SA: objeto roto" ), Category( "GTA SA" ), Icon( "broken_image" )]
public sealed class GtaBreakPieces : Component
{
	/// <summary>Cuadros por segundo con los que el juego cuenta la vida de los pedazos (limitador de 30).</summary>
	public const float GameFramesPerSecond = 30f;
	/// <summary>Tope de pedazos (objetos) por rotura; por encima se juntan triángulos vecinos (APROXIMACIÓN, solo por caras).</summary>
	public const int MaxPieces = 128;
	/// <summary>Pedazos vivos en la escena (pruebas).</summary>
	public static int Live { get; private set; }

	sealed class Piece
	{
		public BreakGroup G;
		public GameObject Go;
		public ModelRenderer Renderer;
		public Vector3 PosSbox;        // centro del grupo en el mundo (pulgadas)
		public Rotation Rot;           // m_Matrix del grupo
		public Vector3 VelGta;         // m por paso, en el mundo
		public float RotationSpeed;    // grados por paso
		public Vector3 Axis;           // eje de giro (espacio del grupo)
		public float Frames;
		public bool Stopped;
	}

	readonly List<Piece> _pieces = new();
	bool _justFaces;
	float _framesActive;
	float _groundZSbox;
	Vector3 _groundNormal = Vector3.Up;
	static int _counter;

	/// <summary>Pruebas: centro (pulgadas, mundo), cuadros que le quedan y si se paró, de cada pedazo.</summary>
	public IEnumerable<(Vector3 Position, float Frames, bool Stopped)> Pieces => _pieces.Select( p => (p.PosSbox, p.Frames, p.Stopped) );

	/// <summary>
	/// Rompe un objeto: arma los grupos de su Breakable PLG y los suelta desde <paramref name="objectTransform"/> (la del objeto
	/// al romperse). <paramref name="ignore"/> = el objeto (no cuenta como suelo). Null si el modelo no tiene Breakable PLG.
	/// </summary>
	public static GtaBreakPieces Spawn( Scene scene, Transform objectTransform, GtaObjectData.Kit kit, ObjectInfo info, bool justFaces, GameObject ignore )
	{
		if ( scene == null || kit?.Breakable == null ) return null;
		var groups = BreakPieces.Build( kit.Breakable, justFaces, info.BreakVelocity, info.BreakVelocityRand, new Random() );
		if ( groups.Count == 0 ) return null;
		if ( groups.Count > MaxPieces ) groups = Merge( groups );

		var go = new GameObject( true, $"Roto {kit.Model}" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "debris" );
		go.WorldPosition = objectTransform.Position;
		var pieces = go.AddComponent<GtaBreakPieces>();
		pieces.Init( scene, objectTransform, kit, groups, justFaces, ignore );
		return pieces;
	}

	/// <summary>Junta grupos vecinos (en el orden del PLG) hasta <see cref="MaxPieces"/>: el primero pone el movimiento.</summary>
	static List<BreakGroup> Merge( List<BreakGroup> groups )
	{
		var per = (groups.Count + MaxPieces - 1) / MaxPieces;
		var merged = new List<BreakGroup>();
		for ( var i = 0; i < groups.Count; i += per )
		{
			var first = groups[i];
			for ( var j = i + 1; j < Math.Min( groups.Count, i + per ); j++ )
			{
				var g = groups[j];
				var offset = g.Center - first.Center;
				for ( var k = 0; k < g.Positions.Count; k++ )
				{
					first.Positions.Add( g.Positions[k] + offset );
					first.TexCoords.Add( g.TexCoords[k] );
					first.Colors.Add( g.Colors[k] );
				}
			}
			merged.Add( first );
		}
		return merged;
	}

	void Init( Scene scene, Transform objectTransform, GtaObjectData.Kit kit, List<BreakGroup> groups, bool justFaces, GameObject ignore )
	{
		_justFaces = justFaces;
		var ambient255 = GtaWorldLighting.Ambient * 255f;

		// BreakObject_c::Init: una línea vertical hacia abajo desde el centro de la caja del COL + 0,25 m (o desde el origen
		// del objeto + min.z + 0,25 con posRule OBJECT_ORIGIN), hasta 1000 m.
		var info = kit.Breakable;
		var col = kit.Col;
		Vector3 fromSbox;
		if ( col != null && info.PositionRule != 0 )
		{
			var c = (col.BoundsMin + col.BoundsMax) * 0.5f;
			fromSbox = objectTransform.PointToWorld( GtaSpaceSbox.ToSbox( new RwV3( c.X, c.Y, c.Z + 0.25f ) ) );
		}
		else
			fromSbox = objectTransform.Position + Vector3.Up * GtaSpaceSbox.ToSbox( (col?.BoundsMin.Z ?? 0f) + 0.25f );
		var tr = scene.Trace.Ray( fromSbox, fromSbox + Vector3.Down * GtaSpaceSbox.ToSbox( 1000f ) )
			.WithTag( "world" ).IgnoreGameObjectHierarchy( ignore ).Run();
		_groundZSbox = tr.Hit ? tr.HitPosition.z : GtaSpaceSbox.ToSbox( -1000f );
		_groundNormal = tr.Hit && tr.Normal.Length > 0.01f ? tr.Normal.Normal : Vector3.Up;

		var materials = new Dictionary<int, Material>();
		foreach ( var g in groups )
		{
			if ( !materials.TryGetValue( g.Material, out var material ) )
				materials[g.Material] = material = MaterialFor( kit, info.Materials[g.Material] );

			// La malla del grupo, fija, alrededor de su centro (las posiciones de BreakGroup ya son relativas a él).
			var verts = new List<GtaModelVertex>( g.Positions.Count );
			var indices = new List<int>( g.Positions.Count );
			BBox bounds = default;
			for ( var i = 0; i + 2 < g.Positions.Count; i += 3 )
			{
				var a = GtaSpaceSbox.ToSbox( g.Positions[i] );
				var b = GtaSpaceSbox.ToSbox( g.Positions[i + 1] );
				var c = GtaSpaceSbox.ToSbox( g.Positions[i + 2] );
				var n = Vector3.Cross( b - a, c - a );
				n = n.Length > 1e-6f ? n.Normal : Vector3.Up;
				foreach ( var (k, p) in new[] { (i, a), (i + 1, b), (i + 2, c) } )
				{
					var col3 = g.Colors[k];
					// SetBreakInfo: min(255, color de vértice × color del material + ambiente × 255).
					var color = new Color32( Clamp255( col3.X + ambient255.x ), Clamp255( col3.Y + ambient255.y ), Clamp255( col3.Z + ambient255.z ), 255 );
					verts.Add( new GtaModelVertex
					{
						Position = p,
						Normal = n,
						Tangent = new Vector4( 1, 0, 0, 1 ),
						TexCoord = GtaSpaceSbox.UvToSbox( g.TexCoords[k] ),
						Color = color,
						Night = new Vector4( color.r / 255f, color.g / 255f, color.b / 255f, 1f ),
					} );
					indices.Add( indices.Count );
					bounds = indices.Count == 1 ? new BBox( p, p ) : bounds.AddPoint( p );
				}
			}
			if ( verts.Count == 0 ) continue;
			var mesh = new Mesh( material );
			mesh.CreateVertexBuffer( verts.Count, verts );
			mesh.CreateIndexBuffer( indices.Count, indices );
			mesh.Bounds = bounds;

			var piece = new Piece
			{
				G = g,
				PosSbox = objectTransform.PointToWorld( GtaSpaceSbox.ToSbox( g.Center ) ),
				Rot = objectTransform.Rotation,
				VelGta = new Vector3( g.Velocity.X, g.Velocity.Y, g.Velocity.Z ),
				RotationSpeed = g.RotationSpeed,
				Axis = GtaSpaceSbox.DirToSbox( g.RotationAxis ),
				Frames = g.FramesToLive,
			};
			piece.Go = new GameObject( GameObject, true, "pedazo" );
			piece.Go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			piece.Go.WorldTransform = new Transform( piece.PosSbox, piece.Rot );
			piece.Renderer = piece.Go.AddComponent<ModelRenderer>();
			piece.Renderer.Model = Model.Builder.WithName( $"gtasa/break/{kit.Model}/{++_counter}" ).AddMesh( mesh ).Create();
			_pieces.Add( piece );
		}
		Live += _pieces.Count;
	}

	static byte Clamp255( float v ) => (byte)Math.Clamp( (int)v, 0, 255 );

	static Material MaterialFor( GtaObjectData.Kit kit, BreakableMaterial mat )
	{
		var texName = string.IsNullOrEmpty( mat.Texture ) ? null : mat.Texture.ToLowerInvariant();
		var txd = texName != null ? ModelMaterials.ResolveTxd( texName, kit.Model, kit.Txd ) : null;
		Texture tex = Texture.White;
		if ( txd != null )
		{
			var t = Texture.Load( $"mount://gtasa/txd/{txd}/{texName}.vtex" );
			if ( t != null && t.IsValid() ) tex = t;
		}
		return ModelMaterials.ForPlants( $"break/{txd ?? "-"}/{texName ?? "-"}", tex );
	}

	protected override void OnUpdate()
	{
		var dt = Time.Delta;
		if ( dt <= 0f || _pieces.Count == 0 ) return;
		// CTimer::ms_fTimeStep: pasos de 1/50 s en este cuadro.
		var timeStep = dt / GtaSpace.TimeStepSeconds;
		var frames = dt * GameFramesPerSecond;
		var alive = false;
		foreach ( var p in _pieces )
		{
			if ( !p.Stopped ) Move( p, timeStep );
			p.Frames = MathF.Max( 0f, p.Frames - frames );
			var visible = p.Frames > 0f;
			alive |= visible;
			if ( !p.Go.IsValid() ) continue;
			if ( p.Renderer.Enabled != visible ) p.Renderer.Enabled = visible;
			if ( visible && !p.Stopped ) p.Go.WorldTransform = new Transform( p.PosSbox, p.Rot );
		}
		_framesActive += frames;
		if ( !alive ) GameObject.Destroy();
	}

	protected override void OnDestroy()
	{
		Live -= _pieces.Count;
		_pieces.Clear();
	}

	/// <summary><c>BreakObject_c::Update</c> de un grupo que todavía se mueve.</summary>
	void Move( Piece p, float timeStep )
	{
		p.VelGta = p.VelGta.WithZ( p.VelGta.z - timeStep * BreakPieces.Gravity );
		p.PosSbox += p.VelGta * timeStep * GtaSpace.MetersToInches;

		if ( _framesActive >= 5f )
		{
			// Se acuesta: lleva su eje más delgado hacia la normal del suelo, 1/20 del ángulo por paso.
			var facing = p.Rot * AxisVector( p.G.ThinAxis );
			var angle = MathF.Acos( Math.Clamp( Vector3.Dot( _groundNormal, facing ), -1f, 1f ) );
			if ( MathF.Abs( angle ) > 0.01f )
			{
				var axis = Vector3.Cross( facing, _groundNormal );
				if ( axis.Length > 1e-6f ) p.Rot = Rotation.FromAxis( axis.Normal, angle.RadianToDegree() * timeStep / 20f ) * p.Rot;
			}
		}
		else
			p.Rot *= Rotation.FromAxis( p.Axis, timeStep * p.RotationSpeed );

		// DoCollision / DoCollisionResponse (0x59DE40).
		var bound = GtaSpaceSbox.ToSbox( p.G.BoundingSize );
		if ( p.PosSbox.z - bound >= _groundZSbox ) return;
		var n = _groundNormal;
		var dot = Vector3.Dot( p.VelGta, n ) * 0.85f;
		var v = p.VelGta - n * (dot * 2f);
		var speed = v.Length;
		v += new Vector3( RandomRange( -1f, 1f ), RandomRange( -1f, 1f ), RandomRange( -1f, 1f ) ).Normal * (timeStep * 0.05f);
		p.RotationSpeed = 0f;
		p.VelGta = (v.Length > 1e-6f ? v.Normal : Vector3.Zero) * speed * 0.8f;
		p.PosSbox = p.PosSbox.WithZ( _groundZSbox + bound );
		if ( speed < 0.05f )
		{
			p.Stopped = true;
			if ( _justFaces ) p.Frames = 32 + Random.Shared.Next( 0, 32 );
			if ( p.Go.IsValid() ) p.Go.WorldTransform = new Transform( p.PosSbox, p.Rot );
		}
	}

	static float RandomRange( float min, float max ) => min + Random.Shared.NextSingle() * (max - min);

	static Vector3 AxisVector( int axis ) => axis == 0 ? Vector3.Forward : axis == 1 ? Vector3.Left : Vector3.Up;
}
