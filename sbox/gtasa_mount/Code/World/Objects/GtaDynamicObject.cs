using GtaSa.Formats;
using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// Una instancia del mapa cuyo modelo tiene datos en <c>object.dat</c> (tarea 02o): el <c>CObject</c> del juego. La pone el
/// streamer (<see cref="GtaWorldStreamer"/>) en el objeto de la instancia. Las decisiones son las del juego, portadas en la
/// biblioteca (<see cref="DynamicObjectState"/>); la física, la de s&amp;box:
/// <list type="bullet">
/// <item><b>Quieto</b> (<c>m_bIsStatic</c>) con la colisión exacta del streamer (<c>ModelCollider</c> estático) hasta que un
/// golpe pasa su uproot limit. Choques (<see cref="Component.ICollisionListener"/>): el jugador cuenta como peatón (masa 70 ×
/// velocidad), lo demás como vehículo u objeto (masa × velocidad, o el impulso del contacto si es mayor). Balas, golpes y
/// explosiones de Sandbox llegan por <see cref="Component.IDamageable"/>.</item>
/// <item><b>Suelto</b>: <c>Rigidbody</c> con la masa de object.dat, el frenado de su resistencia del aire, el centro de masa de
/// los árboles (<c>CObject::Init</c>) y formas convexas del COL (cajas y esferas tal cual; la malla, como una envolvente
/// convexa: APROXIMACIÓN).</item>
/// <item><b>Daño</b>: modelo <c>_dam</c>, destrozado (desaparece), roto en pedazos (<see cref="GtaBreakPieces"/>), explosión
/// (<c>CObject::Explode</c>) y el efecto de partículas de object.dat (<see cref="GtaObjectFx"/>, aproximado).</item>
/// <item><b>Reaparición</b>: como <c>CPopulation::ManageObject</c>, cuando el objeto y su posición original quedan a más de
/// 80 m de la cámara vuelve a estar como nuevo en su sitio (el dummy no guarda el daño). Si el streamer lo destruye, al
/// volver se crea nuevo.</item>
/// </list>
/// Red: local a cada cliente, como todo el mundo del streamer (ver BITACORA, 02o). APROXIMACIÓN.
/// </summary>
[Title( "GTA SA: objeto dinámico" ), Category( "GTA SA" ), Icon( "view_in_ar" )]
public sealed class GtaDynamicObject : Component, Component.IDamageable, Component.ICollisionListener
{
	/// <summary>
	/// APROXIMACIÓN: las explosiones de Sandbox no tienen la "distancia visible" ni el radio del juego; se usan los de una granada
	/// o un coche (<c>EXPLOSION_GRENADE</c>/<c>EXPLOSION_CAR</c>: radio 9 m, 300).
	/// </summary>
	public const float SandboxExplosionVisibleDistance = 300f;
	public const float SandboxExplosionRadius = 9f;
	/// <summary><c>CObject::Explode</c>: <c>EXPLOSION_OBJECT</c> (radio 10 m) medio metro por encima del objeto.</summary>
	public const float ObjectExplosionRadius = 10f;
	/// <summary>Cada cuánto se mira si vuelve a ser dummy (s).</summary>
	const float RevertCheckSeconds = 0.5f;

	public string ModelName { get; private set; }
	public ObjectInfo Info { get; private set; }
	public DynamicObjectState State => _state;
	/// <summary>Invisible y sin colisión (destrozado o roto): el streamer no lo prende.</summary>
	public bool Removed => _state?.Removed ?? false;
	/// <summary>¿Se soltó (tiene cuerpo físico)?</summary>
	public bool Loose => _body.IsValid();
	/// <summary>Transformación de la instancia (la del dummy).</summary>
	public Transform Home { get; private set; }

	/// <summary>Estadísticas para las pruebas por script: sueltos, destrozados/rotos y reposiciones desde que se cargó.</summary>
	public static int Uprooted, Destroyed, Reverted, Hits;

	IdeObject _def;
	ModelRenderer _renderer;
	Model _normal;
	ModelCollider _static;
	Rigidbody _body;
	readonly List<Collider> _convex = new();
	DynamicObjectState _state;
	GtaObjectData.Kit _kit;
	RealTimeSince _sinceRevertCheck;

	internal void Setup( IdeObject def, ObjectInfo info, ModelRenderer renderer, ModelCollider staticCollider )
	{
		_def = def;
		ModelName = def.Model;
		Info = info;
		_renderer = renderer;
		_normal = renderer.Model;
		_static = staticCollider;
		Home = WorldTransform;
	}

	DynamicObjectState EnsureState()
	{
		if ( _state != null ) return _state;
		_kit = GtaObjectData.KitFor( ModelName, _def.Txd );
		var glass = _def.Has( IdeFlags.GlassType1 ) || _def.Has( IdeFlags.GlassType2 );
		_state = new DynamicObjectState( ModelName, Info, _kit.Breakable != null, _kit.HasDamagedAtomic, glass );
		return _state;
	}

	// ------------------------------------------------------------------ golpes

	void ICollisionListener.OnCollisionStart( Collision c )
	{
		if ( Removed ) return;
		var other = c.Other.GameObject;
		if ( !other.IsValid() || other == GameObject ) return;
		var root = other.Root;
		var isPed = IsPlayer( other ) || IsPlayer( root );
		var body = c.Other.Body;
		var otherDynamic = body.IsValid() && body.BodyType == PhysicsBodyType.Dynamic;
		// El juego no daña un objeto contra edificios ni el suelo: solo vehículos, objetos y peatones.
		if ( !isPed && !otherDynamic ) return;
		if ( other.Tags.Has( "debris" ) ) return;

		var st = EnsureState();
		var normalSpeedSbox = MathF.Abs( c.Contact.NormalSpeed );
		var kind = isPed ? ObjectHitKind.Ped : IsBike( root ) ? ObjectHitKind.Bike : ObjectHitKind.Vehicle;
		var otherMass = isPed ? DynamicObjectRules.PedMass : body.Mass;
		// APROXIMACIÓN: la elasticidad del que choca (la del vehículo) no se conoce: 0.
		var intensity = DynamicObjectRules.HitIntensity( otherMass, GtaSpaceSbox.SpeedToGta( normalSpeedSbox ), isPed );
		if ( !isPed ) intensity = MathF.Max( intensity, GtaSpaceSbox.ImpulseToGta( c.Contact.Impulse ) );

		var wasStatic = st.IsStatic;
		var r = st.Collide( intensity, kind );
		// Un vehículo que lo pisa (por encima de su caja) sin llegar a 20: 50 de daño si se destroza o rompe.
		if ( !r.Destroyed && !isPed && kind != ObjectHitKind.Ped && intensity <= DynamicObjectRules.CollisionDamageThreshold && IsAbove( root ) )
			Merge( ref r, st.RunOver() );
		Hits++;

		// Dirección del empuje: del otro hacia el objeto.
		var n = c.Contact.Normal;
		if ( Vector3.Dot( n, WorldPosition - root.WorldPosition ) < 0f ) n = -n;
		Apply( r, c.Contact.Point, n );

		if ( wasStatic && (r.Uprooted || r.Removed) )
		{
			// En el juego el choque sigue entre dos cuerpos que se mueven (o el objeto ya no tiene colisión): s&box ya lo resolvió
			// contra un objeto quieto. APROXIMACIÓN: se reparte la velocidad normal como un choque 1D con la masa de object.dat.
			var m1 = otherMass;
			var m2 = r.Removed ? 0f : Info.Mass;
			var e = Info.Elasticity;
			var keep = normalSpeedSbox * (m1 - e * m2) / (m1 + m2);
			if ( otherDynamic && !isPed )
			{
				var now = Vector3.Dot( body.Velocity, n );
				if ( keep > now ) body.Velocity += n * (keep - now);
			}
			if ( _body.IsValid() && !r.Removed )
				_body.Velocity += n * (normalSpeedSbox * (1f + e) * m1 / (m1 + m2));
		}
	}

	void IDamageable.OnDamage( in DamageInfo d )
	{
		if ( Removed ) return;
		var st = EnsureState();
		var dir = d.Position - d.Origin;
		dir = dir.Length > 0.01f ? dir.Normal : Vector3.Zero;
		var at = d.Position == default ? WorldPosition : d.Position;
		if ( d.Tags.Has( "bullet" ) )
		{
			var r = st.Shot( out var push );
			Apply( r, at, dir );
			// CWeapon::FireInstantHit: ApplyMoveForce( −2 × normal ) al objeto suelto.
			if ( push && _body.IsValid() && dir != Vector3.Zero )
				_body.ApplyImpulseAt( at, dir * GtaSpaceSbox.ImpulseToSbox( DynamicObjectRules.BulletForce ) );
		}
		else if ( d.Tags.Has( "explosion" ) )
		{
			var centre = d.Origin == default ? d.Position : d.Origin;
			var distance = GtaSpaceSbox.ToGta( WorldPosition - centre ).Length;
			var strength = DynamicObjectRules.BlastStrength( distance, SandboxExplosionRadius );
			if ( strength <= 0f ) strength = 0.01f; // Sandbox le pegó: está en su radio aunque sea más grande que el del juego
			var r = st.Blast( SandboxExplosionVisibleDistance, strength );
			Apply( r, at, dir );
			if ( r.BlastPush && _body.IsValid() ) PushFromBlast( centre, strength, SandboxExplosionVisibleDistance );
		}
		else if ( d.Tags.Has( "melee" ) )
			Apply( st.Melee( d.Damage ), at, dir );
		// "impact" (Rigidbody.HandleImpactDamage) y lo demás: los choques ya llegan por OnCollisionStart.
	}

	/// <summary>Empuje de <c>TriggerExplosionSectorList</c> a un objeto suelto.</summary>
	void PushFromBlast( Vector3 centreSbox, float strength, float visibleDistance )
	{
		var toObj = WorldPosition - centreSbox;
		var dir = toObj.Length > 0.01f ? toObj.Normal : Vector3.Up;
		dir = dir.WithZ( MathF.Max( dir.z, 0f ) );
		if ( dir.z < 0.1f ) dir = dir.WithZ( 0.2f );
		var impulseGta = DynamicObjectRules.BlastImpulse( Info.Mass, strength, visibleDistance );
		var radius = _kit?.Col != null ? GtaSpaceSbox.ToSbox( _kit.Col.BoundsSphere.Radius ) : 0f;
		_body.ApplyImpulseAt( WorldPosition + Vector3.Up * (radius * 0.5f), dir * GtaSpaceSbox.ImpulseToSbox( impulseGta ) );
	}

	static void Merge( ref ObjectHitResult a, in ObjectHitResult b )
	{
		a.Uprooted |= b.Uprooted; a.Destroyed |= b.Destroyed; a.ModelChanged |= b.ModelChanged; a.Removed |= b.Removed;
		a.Break |= b.Break; a.BreakJustFaces |= b.BreakJustFaces; a.Explode |= b.Explode; a.PlayFx |= b.PlayFx;
		a.FxAtHitPoint |= b.FxAtHitPoint; a.HydrantWater |= b.HydrantWater; a.BlastPush |= b.BlastPush; a.ExplodeLaunch |= b.ExplodeLaunch;
	}

	static bool IsPlayer( GameObject go ) => go.IsValid() && (go.Tags.Has( "player" ) || go.Tags.Has( "playercontroller" ));

	/// <summary>APROXIMACIÓN: s&amp;box no dice si es una moto; se mira el nombre de sus componentes.</summary>
	static bool IsBike( GameObject root )
	{
		foreach ( var c in root.Components.GetAll() )
		{
			var name = c.GetType().Name;
			if ( name.Contains( "Bike", StringComparison.OrdinalIgnoreCase ) || name.Contains( "Motorcycle", StringComparison.OrdinalIgnoreCase ) ) return true;
		}
		return false;
	}

	/// <summary>¿Está el otro por encima de la caja del objeto (<c>ProcessCollisionSectorList</c>, pisar con un vehículo)?</summary>
	bool IsAbove( GameObject other )
	{
		var col = (_kit ??= GtaObjectData.KitFor( ModelName, _def.Txd )).Col;
		if ( col == null ) return false;
		var top = WorldTransform.PointToWorld( GtaSpaceSbox.ToSbox( col.BoundsMax - col.BoundsMin ) );
		return other.WorldPosition.z > top.z;
	}

	// ------------------------------------------------------------------ efectos

	/// <summary>Aplica lo que decidió la biblioteca: soltarse, modelo dañado, desaparecer, romperse, explotar y partículas.</summary>
	void Apply( in ObjectHitResult r, Vector3 pointSbox, Vector3 dirSbox )
	{
		var transform = WorldTransform;
		if ( r.Uprooted && !r.Removed ) MakeLoose();
		if ( r.ModelChanged && _renderer.IsValid() )
		{
			var damaged = _kit?.Damaged();
			if ( damaged != null ) _renderer.Model = damaged;
		}
		if ( r.Removed )
		{
			Destroyed++;
			Hide();
			if ( r.Break ) GtaBreakPieces.Spawn( Scene, transform, _kit, Info, r.BreakJustFaces, GameObject );
		}
		if ( r.Explode )
		{
			var posSbox = transform.Position + Vector3.Up * GtaSpaceSbox.ToSbox( 0.5f );
			GtaObjectFx.Explosion( Scene, posSbox, GtaSpaceSbox.ToSbox( ObjectExplosionRadius ), GameObject );
		}
		if ( r.ExplodeLaunch && _body.IsValid() )
		{
			var side = DynamicObjectState.ExplodeLaunchSideRand;
			var vGta = new Vector3( Random.Shared.NextSingle() * 2f * side - side, Random.Shared.NextSingle() * 2f * side - side, DynamicObjectState.ExplodeLaunchSpeed );
			_body.Velocity += vGta * (GtaSpace.MetersToInches / GtaSpace.TimeStepSeconds);
		}
		if ( r.PlayFx && Info.FxName != null )
		{
			// m_vFxOffset en el espacio del objeto; con x < −500, en el punto del golpe.
			var at = r.FxAtHitPoint ? pointSbox : transform.PointToWorld( GtaSpaceSbox.ToSbox( Info.FxOffset ) );
			GtaObjectFx.Play( Scene, Info.FxName, at, dirSbox );
		}
		if ( r.HydrantWater ) GtaObjectFx.Play( Scene, "water_hydrant", transform.Position, Vector3.Up );
	}

	/// <summary><c>SetIsStatic(false)</c>: cambia la colisión exacta y quieta por un cuerpo con formas convexas del COL.</summary>
	void MakeLoose()
	{
		if ( _body.IsValid() || Info.Immovable ) return;
		Uprooted++;
		_kit ??= GtaObjectData.KitFor( ModelName, _def.Txd );
		if ( _static.IsValid() ) _static.Enabled = false;
		GameObject.Tags.Remove( "world" );
		GameObject.Tags.Add( "gtasa_object" );

		_body = AddComponent<Rigidbody>();
		_body.MassOverride = Info.Mass;
		var damping = DynamicObjectRules.DampingPerSecond( Info.AirResistance );
		_body.LinearDamping = damping;
		_body.AngularDamping = damping;
		_body.EnableImpactDamage = false;
		_body.CollisionEventsEnabled = true;
		var col = _kit.Col;
		// CObject::Init: árboles y palmeras (SwaysInWind) con el centro de masa al 20 % de la altura de su caja.
		if ( col != null && (_def.Has( IdeFlags.Tree ) || _def.Has( IdeFlags.Palm )) )
		{
			_body.OverrideMassCenter = true;
			_body.MassCenterOverride = new Vector3( 0f, 0f, GtaSpaceSbox.ToSbox( col.BoundsMin.Z + (col.BoundsMax.Z - col.BoundsMin.Z) * 0.2f ) );
		}
		AddConvexColliders( col );
	}

	void AddConvexColliders( ColModel col )
	{
		if ( col != null )
		{
			foreach ( var b in col.Boxes )
			{
				var box = AddComponent<BoxCollider>();
				var min = GtaSpaceSbox.ToSbox( b.Min );
				var max = GtaSpaceSbox.ToSbox( b.Max );
				box.Center = (min + max) * 0.5f;
				box.Scale = AtLeast( max - min, 0.5f );
				_convex.Add( box );
			}
			foreach ( var s in col.Spheres )
			{
				var sphere = AddComponent<SphereCollider>();
				sphere.Center = GtaSpaceSbox.ToSbox( s.Center );
				sphere.Radius = MathF.Max( GtaSpaceSbox.ToSbox( s.Radius ), 0.25f );
				_convex.Add( sphere );
			}
			if ( col.Triangles.Length > 0 && col.Vertices.Length >= 4 )
			{
				var hull = AddComponent<HullCollider>();
				hull.Type = HullCollider.PrimitiveType.Points;
				hull.Points = col.Vertices.Select( v => GtaSpaceSbox.ToSbox( v ) ).ToList();
				_convex.Add( hull );
			}
		}
		if ( _convex.Count > 0 ) return;
		// Sin COL: la caja del modelo.
		var bounds = _normal?.Bounds ?? new BBox( -Vector3.One * 8f, Vector3.One * 8f );
		var fallback = AddComponent<BoxCollider>();
		fallback.Center = bounds.Center;
		fallback.Scale = AtLeast( bounds.Size, 0.5f );
		_convex.Add( fallback );
	}

	static Vector3 AtLeast( Vector3 v, float min ) => new( MathF.Max( v.x, min ), MathF.Max( v.y, min ), MathF.Max( v.z, min ) );

	void Hide()
	{
		if ( _renderer.IsValid() ) _renderer.Enabled = false;
		if ( _static.IsValid() ) _static.Enabled = false;
		foreach ( var c in _convex ) if ( c.IsValid() ) c.Enabled = false;
		if ( _body.IsValid() ) _body.Enabled = false;
	}

	// ------------------------------------------------------------------ reaparición

	protected override void OnUpdate()
	{
		if ( _state == null || _sinceRevertCheck < RevertCheckSeconds ) return;
		_sinceRevertCheck = 0;
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		var pristine = _state.IsStatic && !_state.Removed && !_state.RenderDamaged && _state.Health >= DynamicObjectRules.InitialHealth;
		if ( pristine ) return;
		if ( DynamicObjectRules.ShouldRevertToDummy( ModelName, GtaSpaceSbox.ToGta( WorldPosition ), GtaSpaceSbox.ToGta( Home.Position ), GtaSpaceSbox.ToGta( camera.WorldPosition ) ) )
			ResetToDummy();
	}

	/// <summary>Como nuevo en su sitio (<c>CPopulation::ConvertToDummyObject</c> + el dummy que lo vuelve a crear).</summary>
	public void ResetToDummy()
	{
		Reverted++;
		if ( _body.IsValid() ) _body.Destroy();
		_body = null;
		foreach ( var c in _convex ) if ( c.IsValid() ) c.Destroy();
		_convex.Clear();
		WorldTransform = Home;
		if ( _static.IsValid() ) _static.Enabled = true;
		if ( _renderer.IsValid() ) _renderer.Model = _normal; // el streamer lo prende si se dibuja
		GameObject.Tags.Remove( "gtasa_object" );
		GameObject.Tags.Add( "world" );
		_state?.Reset();
	}
}
