using GtaSa.Formats.Dff;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// Interiores y entradas (tarea 02j): las <c>enex</c> de los IPL (<see cref="EntryExitTable"/>) como marcadores y puertas entre el
/// mundo abierto y los interiores, con <c>CEntryExitManager::Update</c> y <c>CEntryExit::TransitionStarted/Finished</c>.
/// <list type="bullet">
/// <item><b>Marcador</b>: una estrella amarilla (el cono giratorio del juego, APROXIMACIÓN) sobre cada entrada habilitada del
/// área actual que esté abierta a esa hora, a menos de 40 m y a la vista. Como el juego: con enlace y del área actual, o sin
/// enlace y de otra.</item>
/// <item><b>Cruzar</b>: pisar el rectángulo de la entrada (girado, a menos de 1 m de la z) con el jugador local. Fundido a negro,
/// <see cref="GtaWorldStreamer.SwitchAreaAsync"/> (carga y cambia los objetos del área, <c>CGame::currArea</c>), el jugador va
/// a la salida del destino con su rumbo (<c>FindValidTeleportPoint</c> incluido), el color extra del cielo de la entrada
/// (<c>StartExtraColour</c>) y fundido de vuelta. No se vuelve a disparar hasta salir de todas las entradas.</item>
/// <item><b>Datos</b>: nada fijo: posiciones, ángulos, horarios, pares y cielo salen de los <c>enex</c> de los IPL.</item>
/// </list>
/// APROXIMACIONES: el jugador no camina hasta la puerta ni abre puertas (<c>CTaskComplexGotoDoorAndOpen</c>); sin vehículos
/// (el juego solo deja pasar coches con la bandera), peatones de interior ni nombre de la zona en pantalla; las entradas que el
/// script mantiene cerradas (casas de robo, <c>BurglaryAccess</c>) están abiertas; el sorteo de <c>UnknownBurglary</c> no se hace.
/// Cada cliente maneja su propio jugador y su propia área: el mundo de GTA SA es local a cada uno.
/// </summary>
[Title( "GTA SA: interiores y entradas" ), Category( "GTA SA" ), Icon( "meeting_room" )]
public sealed class GtaInteriors : Component
{
	/// <summary>Último componente activo (para <see cref="CanSeeWater"/> y los comandos).</summary>
	public static GtaInteriors Current { get; private set; }

	/// <summary><c>CGame::CanSeeWaterFromCurrArea</c>: solo en el mundo abierto (y el área 5).</summary>
	public static bool CanSeeWater => Current == null || Current.Area is 0 or 5;

	/// <summary>Área actual (<c>CGame::currArea</c>).</summary>
	public int Area => _streamer.IsValid() ? _streamer.Area : 0;

	/// <summary>Alcance de los marcadores (m): <c>CEntryExitManager::Update</c> los muestra a menos de 40 m de la cámara.</summary>
	[Property, Group( "Opciones" )] public float MarkerRange { get; set; } = 40f;

	/// <summary>Segundos del fundido a negro (y de vuelta).</summary>
	[Property, Group( "Opciones" ), Range( 0.1f, 3f )] public float FadeSeconds { get; set; } = 0.5f;

	/// <summary>Dibuja los marcadores.</summary>
	[Property, Group( "Opciones" )] public bool ShowMarkers { get; set; } = true;

	/// <summary>Cruza las entradas al pisarlas. Apagado: solo los marcadores y los comandos.</summary>
	[Property, Group( "Opciones" )] public bool AutoEnter { get; set; } = true;

	// --- Estado (solo lectura: pruebas) ---
	public EntryExitTable Table { get; private set; }
	public bool Busy => _busy;
	public int MarkersShown { get; private set; }
	public string LastName { get; private set; }
	public EntryExit Last { get; private set; }
	/// <summary>Veces que se cruzó una entrada.</summary>
	public int Transitions { get; private set; }

	const int MaxMarkers = 16;

	GtaWorldStreamer _streamer;
	GameObject _root;
	SpriteRenderer[] _markers;
	Sprite _sprite;
	bool _busy, _armed = true;
	float _fade;
	PlayerController _player;
	RealTimeSince _lookedForPlayer;
	readonly List<(float Dist, EntryExit E)> _visible = new();

	protected override void OnEnabled()
	{
		Current = this;
		_root = new GameObject( GameObject, true, "Marcadores de entradas (02j)" );
		_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		_markers = new SpriteRenderer[MaxMarkers];
		for ( var i = 0; i < _markers.Length; i++ )
		{
			var go = new GameObject( _root, true, $"Marcador {i}" );
			var r = go.AddComponent<SpriteRenderer>();
			r.Additive = true;
			r.Lighting = false;
			r.Shadows = false;
			r.DepthFeather = 0f;
			r.FogStrength = 0f;
			r.IsSorted = false;
			r.Enabled = false;
			_markers[i] = r;
		}
	}

	protected override void OnDisabled()
	{
		if ( Current == this ) Current = null;
		if ( _root.IsValid() ) _root.Destroy();
		_root = null;
		_markers = null;
		_sprite = null;
	}

	protected override void OnUpdate()
	{
		if ( !_streamer.IsValid() ) _streamer = Scene.GetAllComponents<GtaWorldStreamer>().FirstOrDefault();
		var streamer = _streamer;
		var time = GtaTimeOfDay.Current;
		if ( streamer == null || !streamer.SceneLoaded || streamer.Map == null || time == null || !time.HasColours ) return;
		Table ??= new EntryExitTable( streamer.Map );

		DrawFade();
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		var hour = time.Clock.Hours;

		UpdateMarkers( camera, hour );
		if ( _busy || !AutoEnter ) return;

		if ( !_player.IsValid() || _player.IsProxy )
		{
			if ( _lookedForPlayer < 0.5f ) return;
			_lookedForPlayer = 0;
			_player = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
			if ( !_player.IsValid() ) return;
		}

		// El punto del jugador es el del ped del juego: el centro del cuerpo, 1 m sobre los pies.
		var p = GtaSpaceSbox.ToGta( _player.WorldPosition );
		p = new RwV3( p.X, p.Y, p.Z + 1f );
		EntryExit hit = null;
		foreach ( var e in Table.At( p ) )
		{
			if ( !EntryExitTable.ShowsMarker( e, Area ) || !e.IsOpenAt( hour ) ) continue;
			hit = e;
			break;
		}
		if ( hit == null )
		{
			// ms_exitEnterState: se rearma al salir de todas las entradas.
			if ( !Table.At( p ).Any() ) _armed = true;
			return;
		}
		if ( !_armed ) return;
		_ = Enter( hit );
	}

	// ------------------------------------------------------------------ marcadores

	void UpdateMarkers( CameraComponent camera, int hour )
	{
		MarkersShown = 0;
		if ( _markers == null ) return;
		if ( !ShowMarkers || Table == null ) { HideMarkers( 0 ); return; }
		_sprite ??= SpriteFromParticle( "coronastar" );
		if ( _sprite == null ) { HideMarkers( 0 ); return; }

		var camGta = GtaSpaceSbox.ToGta( camera.WorldPosition );
		var forward = camera.WorldRotation.Forward;
		var area = Area;
		_visible.Clear();
		foreach ( var e in Table.All )
		{
			if ( !EntryExitTable.ShowsMarker( e, area ) || !e.IsOpenAt( hour ) ) continue;
			var c = e.Center;
			float dx = c.X - camGta.X, dy = c.Y - camGta.Y, dz = c.Z - camGta.Z;
			var d2 = dx * dx + dy * dy + dz * dz;
			if ( d2 >= MarkerRange * MarkerRange ) continue;
			// IsSphereVisible: delante de la cámara (el frustum exacto no hace falta para un marcador).
			if ( dx * forward.x + dy * forward.y + dz * forward.z < -1f ) continue;
			_visible.Add( (d2, e) );
		}
		_visible.Sort( ( a, b ) => a.Dist.CompareTo( b.Dist ) );

		var pulse = 1f + 0.12f * MathF.Sin( Time.Now * 5f );
		var n = Math.Min( _visible.Count, _markers.Length );
		for ( var i = 0; i < n; i++ )
		{
			var e = _visible[i].E;
			var r = _markers[i];
			var c = e.Center;
			// C3dMarkers::PlaceMarkerCone sobre el centro de la entrada, 1 m arriba (EntranceZ ya trae el +1 de z).
			r.GameObject.WorldPosition = GtaSpaceSbox.ToSbox( new RwV3( c.X, c.Y, c.Z + 0.6f ) );
			var size = GtaSpaceSbox.ToSbox( 1.3f * pulse );
			r.Size = new Vector2( size, size );
			r.Sprite = _sprite;
			r.Color = new Color( 1f, 0.78f, 0.05f, 1f ) * 0.9f;
			if ( !r.Enabled ) r.Enabled = true;
		}
		MarkersShown = n;
		HideMarkers( n );
	}

	void HideMarkers( int from )
	{
		for ( var i = from; i < _markers.Length; i++ )
			if ( _markers[i].Enabled ) _markers[i].Enabled = false;
	}

	static Sprite SpriteFromParticle( string name )
	{
		var tex = Texture.Load( $"mount://gtasa/txd/particle/{name}.vtex" );
		return tex == null ? null : Sprite.FromTexture( tex );
	}

	// ------------------------------------------------------------------ cruzar

	/// <summary>Cruza la entrada <paramref name="enex"/> con el jugador local (<c>TransitionStarted</c> + <c>TransitionFinished</c>).</summary>
	public async Task<bool> Enter( EntryExit enex )
	{
		if ( _busy || enex == null || !_streamer.IsValid() ) return false;
		var player = _player.IsValid() ? _player.GameObject : Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy )?.GameObject;
		if ( player == null ) { Log.Warning( "[gtasa] interiores: no hay jugador local" ); return false; }
		_busy = true;
		_armed = false;
		try
		{
			var dest = EntryExitTable.Use( enex );
			Last = enex;
			LastName = enex.Name;
			await FadeTo( 1f );
			if ( !this.IsValid() ) return false;

			// FindValidTeleportPoint necesita el destino cargado: primero el cambio de área, después el punto libre.
			var exit = new Vector3( dest.ExitPos.X, dest.ExitPos.Y, dest.ExitPos.Z );
			if ( !await _streamer.SwitchAreaAsync( dest.Area, exit ) ) return false;
			if ( !this.IsValid() ) return false;

			var spot = FindValidTeleportPoint( dest.ExitPos, player );
			var feet = GtaSpaceSbox.ToSbox( new RwV3( spot.x, spot.y, spot.z - 1f ) ) + Vector3.Up * 2f;
			var yaw = dest.ExitAngleDeg + 90f; // GtaSpaceSbox.HeadingToSbox: rumbo 0 mira a +Y
			player.WorldPosition = feet;
			player.WorldRotation = Rotation.FromYaw( yaw );
			var pc = player.GetComponent<PlayerController>();
			if ( pc.IsValid() ) pc.EyeAngles = new Angles( 0, yaw, 0 );
			var body = player.GetComponent<Rigidbody>();
			if ( body.IsValid() ) { body.Velocity = Vector3.Zero; body.AngularVelocity = Vector3.Zero; }
			player.Transform.ClearInterpolation();

			// CTimeCycle::StartExtraColour / StopExtraColour con el cielo de la salida.
			var cycle = GtaTimeOfDay.Current?.TimeCycle;
			if ( cycle != null )
			{
				if ( dest.SkyColor != 0 ) cycle.StartExtraColour( dest.SkyColor - 1, false );
				else cycle.StopExtraColour( false );
			}
			Transitions++;
			Log.Info( $"[gtasa] interiores: {enex.Name} → área {dest.Area}, salida ({dest.ExitPos.X:0.0}, {dest.ExitPos.Y:0.0}, {dest.ExitPos.Z:0.0}), rumbo {dest.ExitAngleDeg:0}°, cielo {dest.SkyColor}" );
			await FadeTo( 0f );
			return true;
		}
		finally
		{
			_busy = false;
			if ( this.IsValid() && _fade > 0f && !_fading ) _ = FadeTo( 0f );
		}
	}

	/// <summary><c>CEntryExit::FindValidTeleportPoint</c>: la salida si no choca; si no, 8 puntos a 1,25 m y a 2 m.</summary>
	Vector3 FindValidTeleportPoint( RwV3 exit, GameObject player )
	{
		var origin = new Vector3( exit.X, exit.Y, exit.Z );
		if ( !SphereBlocked( origin, player ) ) return origin;
		foreach ( var r in new[] { 1.25f, 2f } )
		{
			for ( var i = 0; i < 8; i++ )
			{
				var a = i * MathF.PI * 2f / 8f;
				var p = origin + new Vector3( MathF.Cos( a ) * r, MathF.Sin( a ) * r, 0f );
				if ( !SphereBlocked( p, player ) && LineClear( origin, p, player ) ) return p;
			}
		}
		return origin;
	}

	bool SphereBlocked( Vector3 posGta, GameObject player )
	{
		var p = GtaSpaceSbox.ToSbox( new RwV3( posGta.x, posGta.y, posGta.z ) );
		return Scene.Trace.Sphere( GtaSpaceSbox.ToSbox( 0.35f ), p, p ).WithTag( "world" ).IgnoreGameObjectHierarchy( player ).Run().StartedSolid;
	}

	bool LineClear( Vector3 a, Vector3 b, GameObject player ) =>
		!Scene.Trace.Ray( GtaSpaceSbox.ToSbox( new RwV3( a.x, a.y, a.z ) ), GtaSpaceSbox.ToSbox( new RwV3( b.x, b.y, b.z ) ) )
			.WithTag( "world" ).IgnoreGameObjectHierarchy( player ).Run().Hit;

	// ------------------------------------------------------------------ fundido

	bool _fading;

	async Task FadeTo( float target )
	{
		_fading = true;
		var start = _fade;
		var t = 0f;
		var dur = MathF.Max( 0.05f, FadeSeconds );
		while ( t < dur && this.IsValid() )
		{
			await GameTask.DelayRealtime( 1 );
			await GameTask.MainThread();
			t += RealTime.Delta;
			_fade = start + (target - start) * Math.Clamp( t / dur, 0f, 1f );
		}
		_fade = target;
		_fading = false;
	}

	void DrawFade()
	{
		if ( _fade <= 0.001f ) return;
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		using var hud = camera.BeginHud();
		hud.Fill = Color.Black.WithAlpha( _fade );
		hud.Rect( new Rect( 0, 0, Screen.Width, Screen.Height ), 0f );
	}

	// ------------------------------------------------------------------ consola

	/// <summary>Cruza la primera entrada del mundo abierto con ese nombre (<c>gtasa_enex AMMUN1</c>); sin nombre, lista las que hay.</summary>
	[ConCmd( "gtasa_enex" )]
	public static void EnterByName( string name = null )
	{
		var self = Current;
		if ( self?.Table == null ) { Log.Info( "[gtasa] interiores: la escena de San Andreas no está cargada" ); return; }
		if ( string.IsNullOrWhiteSpace( name ) )
		{
			Log.Info( "[gtasa] entradas: " + string.Join( " ", self.Table.All.Where( e => e.Area == 0 && e.Link != null ).Select( e => e.Name ).Distinct( StringComparer.OrdinalIgnoreCase ) ) );
			return;
		}
		var from = self.Table.All.FirstOrDefault( e => e.Link != null && e.Area == self.Area && e.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) )
			?? self.Table.All.FirstOrDefault( e => e.Name.Equals( name, StringComparison.OrdinalIgnoreCase ) );
		if ( from == null ) { Log.Info( $"[gtasa] interiores: no hay una entrada llamada {name}" ); return; }
		_ = self.Enter( from );
	}
}
