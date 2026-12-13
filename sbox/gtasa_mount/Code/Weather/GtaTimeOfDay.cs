using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Weather;
using Sandbox.Rendering;

namespace GtaSa.Mount;

/// <summary>Clima elegible desde el menú: automático (la lista de la región, como el juego) o uno fijo.</summary>
public enum GtaWeatherChoice
{
	[Title( "Automático (lista de la región)" )] Automatic = -1,
	ExtraSunnyLA = 0, SunnyLA, ExtraSunnySmogLA, SunnySmogLA, CloudyLA,
	SunnySF, ExtraSunnySF, CloudySF, RainySF, FoggySF,
	SunnyVegas, ExtraSunnyVegas, CloudyVegas,
	ExtraSunnyCountryside, SunnyCountryside, CloudyCountryside, RainyCountryside,
	ExtraSunnyDesert, SunnyDesert, SandstormDesert,
}

/// <summary>
/// Hora, clima, luz, niebla y cielo de GTA SA (tarea 02g). Corre el port de la biblioteca (<see cref="GameClock"/>,
/// <see cref="GameWeather"/>, <see cref="GameTimeCycle"/>, <see cref="GameSky"/>) con la cámara de la escena, en el orden
/// de <c>CGame::Process</c> (reloj → clima → timecyc → coronas), y cada cuadro aplica el resultado a s&amp;box:
/// <list type="bullet">
/// <item>shader del mundo (02f): balance día/noche y ambiente (<see cref="GtaWorldLighting"/>);</item>
/// <item>luz direccional fija del juego (<c>m_vecDirnLightToSun</c>) con <c>Illumination · LightsMult</c> y una
/// <see cref="AmbientLight"/> con <c>Amb_Obj</c> para lo que no es del juego;</item>
/// <item>niebla lineal de RenderWare: color del horizonte, de <c>FogStart</c> a <c>FarClip</c> (y el ZFar de la cámara);</item>
/// <item>cielo propio (<c>gtasa_sky.shader</c> en un <see cref="SkyBox2D"/>) y exposición fija (Tonemapping lineal).</item>
/// </list>
/// Hora y clima se editan desde el menú de Sandbox (<see cref="ClientEditableAttribute"/>); el host lleva el reloj y el
/// clima y los sincroniza.
/// </summary>
[Title( "GTA SA: hora y clima" ), Category( "GTA SA" ), Icon( "wb_sunny" )]
public sealed class GtaTimeOfDay : Component, Component.ExecuteInEditor
{
	/// <summary>El componente activo (para el streamer, 02e: distancia de dibujo y multiplicador de LOD).</summary>
	public static GtaTimeOfDay Current { get; private set; }

	/// <summary>Hora del juego (0–23).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 23 ), Title( "Hora" ), Group( "Hora y clima" )]
	public int Hour { get; set; } = 12;

	/// <summary>Minuto del juego (0–59).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 59 ), Title( "Minuto" ), Group( "Hora y clima" )]
	public int Minute { get; set; }

	/// <summary>Detiene el reloj (como el truco del juego).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Detener el reloj" ), Group( "Hora y clima" )]
	public bool FreezeTime { get; set; }

	/// <summary>Segundos reales por minuto de juego (el juego usa 1: un día dura 24 minutos).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0.05f, 10f ), Title( "Segundos por minuto" ), Group( "Hora y clima" )]
	public float SecondsPerGameMinute { get; set; } = 1f;

	/// <summary>Clima: automático o fijo (<c>CWeather::ForceWeatherNow</c>).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Clima" ), Group( "Hora y clima" )]
	public GtaWeatherChoice Weather { get; set; } = GtaWeatherChoice.Automatic;

	/// <summary>Clima viejo y nuevo del host (los clientes interpolan con su reloj).</summary>
	[Sync( SyncFlags.FromHost )] public WeatherType SyncOldWeather { get; set; } = WeatherType.ExtraSunnyLA;
	[Sync( SyncFlags.FromHost )] public WeatherType SyncNewWeather { get; set; } = WeatherType.ExtraSunnyLA;

	/// <summary>Cámara que hace de <c>TheCamera</c> (región, cajas tcyc, sol, ZFar). Vacía = la cámara principal de la escena.</summary>
	[Property, Group( "Opciones" )] public CameraComponent CameraOverride { get; set; }

	/// <summary>Pone el ZFar de la cámara en la distancia de dibujo del juego (<c>RwCameraSetFarClipPlane(GetFarClip())</c>).</summary>
	[Property, Group( "Opciones" )] public bool LimitCameraFarClip { get; set; } = true;

	/// <summary>Sombras de la luz direccional. El juego no tiene (solo manchas y sombras de peds aparte): apagadas.</summary>
	[Property, Group( "Opciones" )] public bool SunShadows { get; set; }

	/// <summary>Apaga los cielos, soles, ambientes y nieblas que ya tenga la escena (y los vuelve a prender al quitar esto).</summary>
	[Property, Group( "Opciones" )] public bool TakeOverScene { get; set; } = true;

	// --- Estado del cuadro (solo lectura, para depurar y para otros sistemas) ---
	/// <summary>Distancia de dibujo del cuadro, en metros del juego (<c>m_fFarClip</c>).</summary>
	public float FarClipMeters => _cycle?.CurrentColours.FarClip ?? 800f;
	/// <summary>Multiplicador de distancia de LOD (<c>m_fLodDistMult</c>, cajas <c>tcyc</c>).</summary>
	public float LodDistMult => _cycle?.CurrentColours.LodDistMult ?? 1f;
	public GameClock Clock => _clock;

	/// <summary>
	/// ¿Ya se calcularon los colores del cuadro (<see cref="FarClipMeters"/>, <see cref="LodDistMult"/>)? No antes del primer
	/// <c>OnUpdate</c>: durante la carga de la escena (02e) valen 0.
	/// </summary>
	public bool HasColours => _frame > 0;

	/// <summary>
	/// <c>CTimeCycle::FindFarClipForCoors</c> en un punto con la hora y el clima actuales, sin esperar al primer cuadro: lo que hace
	/// el juego antes de un <c>LoadScene</c> (<c>CGameLogic</c>, <c>CEntryExit</c>). API para el streamer (02e).
	/// </summary>
	public float FindFarClipForCoors( RwV3 posGta ) =>
		_cycle?.FindFarClipForCoors( posGta, _clock, _weather, _sky.LightsMult ) ?? 800f;
	public GameWeather GameWeather => _weather;
	public GameTimeCycle TimeCycle => _cycle;
	public GameSky Sky => _sky;

	readonly GameClock _clock = new();
	readonly GameWeather _weather = new();
	readonly GameSky _sky = new();
	readonly Random _rng = new();
	GameTimeCycle _cycle;
	uint _nowMs;
	uint _frame;
	int _lastHour = -1, _lastMinute = -1;
	GtaWeatherChoice _lastWeather = (GtaWeatherChoice)(-2);
	bool _sunCoreOffScreen = true, _sunCoronaOffScreen = true;

	GameObject _root;
	DirectionalLight _sun;
	AmbientLight _ambient;
	Sandbox.Fog _fog;
	SkyBox2D _skyBox;
	Material _skyMaterial;
	bool _skyLoading;
	readonly List<Component> _disabled = new();

	protected override void OnEnabled()
	{
		Current = this;
		_cycle = GtaWeatherData.CreateCycle();
		_clock.Initialise( 1000, _nowMs );
		_clock.SetGameClock( (byte)Math.Clamp( Hour, 0, 23 ), (byte)Math.Clamp( Minute, 0, 59 ), 0, _nowMs );
		_lastHour = Hour;
		_lastMinute = Minute;
		_weather.Init();
		var cam = CameraPosGta();
		_weather.SetWeatherToAppropriateTypeNow( cam );
		_lastWeather = (GtaWeatherChoice)(-2);
		BuildObjects();
	}

	protected override void OnDisabled()
	{
		if ( Current == this ) Current = null;
		if ( _root.IsValid() ) _root.Destroy();
		_root = null;
		foreach ( var c in _disabled ) if ( c.IsValid() ) c.Enabled = true;
		_disabled.Clear();
		GtaWorldLighting.SetDayNightBalance( Scene, 0f );
		GtaWorldLighting.SetAmbient( Scene, Vector3.Zero, Vector3.Zero );
	}

	void BuildObjects()
	{
		if ( TakeOverScene )
		{
			foreach ( var c in Scene.GetAllComponents<Component>() )
			{
				if ( c is not (SkyBox2D or DirectionalLight or AmbientLight or Sandbox.Fog) || !c.Enabled ) continue;
				c.Enabled = false;
				_disabled.Add( c );
			}
		}

		_root = new GameObject( GameObject, true, "GTA SA: luz, niebla y cielo" );
		_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;

		var sunGo = new GameObject( _root, true, "Luz direccional (CTimeCycle::m_vecDirnLightToSun)" );
		// La luz viaja del sol al suelo: hacia −m_vecDirnLightToSun (fija en el juego, no sigue la hora).
		sunGo.WorldRotation = Rotation.LookAt( -GtaSpaceSbox.DirToSbox( DirnLightToSun ) );
		_sun = sunGo.AddComponent<DirectionalLight>();
		_sun.Shadows = SunShadows;
		_sun.SkyColor = Color.Black;

		_ambient = new GameObject( _root, true, "Ambiente (Amb_Obj)" ).AddComponent<AmbientLight>();

		var fogGo = new GameObject( _root, true, "Niebla (RenderWare, lineal)" );
		_fog = fogGo.AddComponent<Sandbox.Fog>();
		_fog.FogEnabled = true;
		_fog.DistanceEnabled = true;
		_fog.HeightEnabled = false;
		_fog.Mode = FogMode.Distance;
		// D3D9 hace la niebla por profundidad de vista, lineal entre el comienzo y la distancia de dibujo.
		_fog.DistanceMetric = FogDistanceMetric.ViewDepth;
		_fog.FalloffExponent = 1f;
		_fog.MaximumOpacity = 1f;
		_fog.SkyAffect = 0f;
		_fog.SunLightingEnabled = false;

		var post = new GameObject( _root, true, "Exposición fija" );
		var volume = post.AddComponent<PostProcessVolume>();
		var v = volume.SceneVolume;
		v.Type = Sandbox.Volumes.SceneVolume.VolumeTypes.Infinite;
		volume.SceneVolume = v;
		var tone = post.AddComponent<Tonemapping>();
		// El juego escribe su color en gamma tal cual: sin curva ni autoexposición (Sandbox trae AgX con autoexposición).
		tone.Mode = Tonemapping.TonemappingMode.Linear;
		tone.AutoExposureEnabled = false;
		tone.ExposureCompensation = 0;

		_skyBox = new GameObject( _root, true, "Cielo (gtasa_sky.shader)" ).AddComponent<SkyBox2D>();
		_skyBox.SkyIndirectLighting = false;
		_skyBox.Tint = Color.White;
		_ = LoadSkyAsync();
	}

	async Task LoadSkyAsync()
	{
		if ( _skyLoading ) return;
		_skyLoading = true;
		try
		{
			var shader = await SkyShader.LoadAsync();
			if ( shader == null || !this.IsValid() || !_skyBox.IsValid() ) return;
			_skyMaterial = Material.Create( "gtasa/sky", shader );
			_skyMaterial.Set( "g_tGtaStar", Texture.Load( "mount://gtasa/txd/particle/coronastar.vtex" ) ?? Texture.Black );
			_skyMaterial.Set( "g_tGtaMoon", Texture.Load( "mount://gtasa/txd/particle/coronamoon.vtex" ) ?? Texture.Black );
			_skyMaterial.Set( "g_tGtaCloud", Texture.Load( "mount://gtasa/txd/particle/cloud1.vtex" ) ?? Texture.Black );
			_skyMaterial.Set( "g_flGtaInchesPerMeter", GtaSpaceSbox.ToSbox( 1f ) );
			_skyBox.SkyMaterial = _skyMaterial;
		}
		finally { _skyLoading = false; }
	}

	/// <summary><c>CTimeCycle::m_vecDirnLightToSun</c> (fijada en <c>CTimeCycle::Initialise</c>, 0x5BC020: ángulos −3π/4 y π/4).</summary>
	static RwV3 DirnLightToSun
	{
		get
		{
			float a = -3f * MathF.PI / 4f, b = MathF.PI / 4f;
			var v = new RwV3( MathF.Cos( a ) * MathF.Cos( b ), MathF.Sin( a ) * MathF.Cos( b ), MathF.Sin( b ) );
			return v * (1f / v.Length);
		}
	}

	CameraComponent ActiveCamera => CameraOverride.IsValid() ? CameraOverride : Scene?.Camera;

	RwV3 CameraPosGta()
	{
		var cam = ActiveCamera;
		return cam.IsValid() ? GtaSpaceSbox.ToGta( cam.WorldPosition ) : new RwV3( 0, 0, 0 );
	}

	protected override void OnUpdate()
	{
		if ( _cycle == null )
		{
			_cycle = GtaWeatherData.CreateCycle();
			if ( _cycle == null ) return; // el mount aún no montó
		}

		// CTimer: tiempo en ms y paso en unidades de 20 ms (50 fps), recortado como el juego.
		var deltaMs = Math.Clamp( Time.Delta * 1000f, 0f, 1000f );
		_nowMs = unchecked( _nowMs + (uint)MathF.Round( deltaMs ) );
		var timeStep = Math.Clamp( deltaMs / 20f, 0.00001f, 3f );
		_frame++;

		var camera = ActiveCamera;
		var camPosGta = CameraPosGta();
		var camForward = camera.IsValid() ? camera.WorldRotation.Forward : Vector3.Forward;

		UpdateClockAndWeather( camPosGta, timeStep );
		_cycle.Update( _clock, _weather, camPosGta, camForward.z, _sky.LightsMult, timeStep );
		UpdateSunVisibility( camera );
		_sky.UpdateCoronas( _cycle.VectorToSun, timeStep, _sunCoreOffScreen, _sunCoronaOffScreen, SunLineOfSightClear( camera ) );
		_sky.Update( _clock, _weather, _cycle, _cycle.VectorToSun, camPosGta.Z, _nowMs, _rng );

		Apply( camera );
	}

	void UpdateClockAndWeather( RwV3 camPosGta, float timeStep )
	{
		_clock.MillisecondsPerGameMinute = (uint)Math.Clamp( SecondsPerGameMinute * 1000f, 50f, 600000f );
		_clock.Frozen = FreezeTime;

		// Hora editada (menú o red): se pone el reloj ahí (CClock::SetGameClock).
		if ( Hour != _lastHour || Minute != _lastMinute )
			_clock.SetGameClock( (byte)Math.Clamp( Hour, 0, 23 ), (byte)Math.Clamp( Minute, 0, 59 ), 0, _nowMs );
		_clock.Update( _nowMs );

		if ( IsProxy )
		{
			// Cliente: el clima lo decide el host; si la hora da la vuelta antes de que llegue, se pasa al nuevo.
			_weather.OldWeatherType = SyncOldWeather;
			_weather.NewWeatherType = SyncNewWeather;
			_weather.ForcedWeatherType = SyncNewWeather;
		}
		else if ( Weather != _lastWeather )
		{
			if ( Weather == GtaWeatherChoice.Automatic ) _weather.ReleaseWeather();
			else _weather.ForceWeatherNow( (WeatherType)(int)Weather );
			_lastWeather = Weather;
		}

		_weather.Update( _clock, camPosGta, _nowMs, timeStep, _frame, _cycle.VectorToSun.Z, _rng );

		if ( !IsProxy )
		{
			Hour = _clock.Hours;
			Minute = _clock.Minutes;
			SyncOldWeather = _weather.OldWeatherType;
			SyncNewWeather = _weather.NewWeatherType;
		}
		_lastHour = Hour;
		_lastMinute = Minute;
	}

	/// <summary>
	/// <c>m_bOffScreen</c> de las coronas del sol (<c>CCoronas::Render</c>): <c>CSprite::CalcScreenCoors</c> falla (más cerca
	/// que el plano cercano + 1 o más lejos que la distancia de dibujo) o el centro queda fuera de la pantalla.
	/// </summary>
	void UpdateSunVisibility( CameraComponent camera )
	{
		if ( !camera.IsValid() ) { _sunCoreOffScreen = _sunCoronaOffScreen = true; return; }
		var farClip = _cycle.CurrentColours.FarClip;
		var sunPos = camera.WorldPosition + GtaSpaceSbox.ToSbox( _cycle.VectorToSun * (farClip * 0.95f) );
		var local = camera.WorldTransform.PointToLocal( sunPos ); // x adelante, y izquierda, z arriba
		var z = local.x;
		var off = z <= GtaSpaceSbox.ToSbox( 1.1f ) || z >= GtaSpaceSbox.ToSbox( farClip );
		if ( !off )
		{
			// FieldOfView de s&box es horizontal.
			var tanH = MathF.Tan( camera.FieldOfView.DegreeToRadian() * 0.5f );
			var aspect = Screen.Height > 0 ? Screen.Width / Screen.Height : 16f / 9f;
			var tanV = tanH / aspect;
			off = MathF.Abs( local.y / z ) > tanH || MathF.Abs( local.z / z ) > tanV;
		}
		_sunCoreOffScreen = _sunCoronaOffScreen = off;
	}

	/// <summary><c>CWorld::GetIsLineOfSightClear(sol, cámara, buildings)</c>: solo lo estático tapa el sol.</summary>
	bool SunLineOfSightClear( CameraComponent camera )
	{
		if ( !camera.IsValid() || _cycle.VectorToSun.Z <= 0f ) return false;
		var farClip = _cycle.CurrentColours.FarClip;
		var from = camera.WorldPosition + GtaSpaceSbox.ToSbox( _cycle.VectorToSun * (farClip * 0.95f) );
		var tr = Scene.Trace.Ray( from, camera.WorldPosition ).IgnoreDynamic().Run();
		return !tr.Hit;
	}

	static float Lin( float c255 )
	{
		var c = c255 / 255f;
		return c <= 0.04045f ? c / 12.92f : MathF.Pow( (c + 0.055f) / 1.055f, 2.4f );
	}

	void Apply( CameraComponent camera )
	{
		var c = _cycle.CurrentColours;
		var lightning = _weather.LightningFlash;

		// SetLightsWithTimeOfDayColour.
		var lm = _sky.LightsMult;
		var amb = lightning ? Vector3.One : new Vector3( c.AmbientRed, c.AmbientGreen, c.AmbientBlue ) * lm;
		var ambObj = lightning ? Vector3.One : new Vector3( c.AmbientRedObj, c.AmbientGreenObj, c.AmbientBlueObj ) * lm;
		GtaWorldLighting.SetDayNightBalance( Scene, GtaWorldLighting.DayNightBalance( _clock.MinutesToday ) );
		GtaWorldLighting.SetAmbient( Scene, amb, ambObj );

		if ( _sun.IsValid() )
		{
			var dir = c.Illumination * 0.99609375f * lm;
			_sun.LightColor = new Color( dir, dir, dir );
			_sun.Shadows = SunShadows;
		}
		if ( _ambient.IsValid() )
			_ambient.Color = new Color( Lin( ambObj.x * 255f ), Lin( ambObj.y * 255f ), Lin( ambObj.z * 255f ) );

		// Niebla: color del horizonte (blanco con relámpago), de FogStart a FarClip.
		if ( _fog.IsValid() )
		{
			_fog.Color = new Color( Lin( _sky.SkyBottomR ), Lin( _sky.SkyBottomG ), Lin( _sky.SkyBottomB ), 1f );
			_fog.DistanceRange = new Vector2( GtaSpaceSbox.ToSbox( c.FogStart ), GtaSpaceSbox.ToSbox( MathF.Max( c.FarClip, c.FogStart + 1f ) ) );
		}
		if ( LimitCameraFarClip && camera.IsValid() )
			camera.ZFar = GtaSpaceSbox.ToSbox( c.FarClip );

		if ( _skyMaterial != null ) ApplySky();
	}

	void ApplySky()
	{
		var s = _sky;
		var m = _skyMaterial;
		Vector3 V( float r, float g, float b ) => new Vector3( r, g, b ) / 255f;
		m.Set( "g_vGtaSkyTop", V( s.SkyTopR, s.SkyTopG, s.SkyTopB ) );
		m.Set( "g_vGtaSkyBottom", V( s.SkyBottomR, s.SkyBottomG, s.SkyBottomB ) );
		m.Set( "g_vGtaBelowHorizon", V( s.BelowHorizonR, s.BelowHorizonG, s.BelowHorizonB ) );
		m.Set( "g_vGtaSunOffset", new Vector3( s.SunOffset.X, s.SunOffset.Y, s.SunOffset.Z ) );
		m.Set( "g_vGtaSunCore", V( s.SunCoreR, s.SunCoreG, s.SunCoreB ) );
		m.Set( "g_vGtaSunCorona", V( s.SunCoronaR, s.SunCoronaG, s.SunCoronaB ) );
		m.Set( "g_vGtaSunSizes", new Vector4( s.SunCoreHalfX, s.SunCoreHalfY, s.SunCoronaHalfX, s.SunCoronaHalfY ) );
		m.Set( "g_vGtaMoon", V( s.MoonR, s.MoonG, s.MoonB ) );
		m.Set( "g_vGtaMoonSize", new Vector2( s.MoonHalfX, s.MoonHalfY ) );
		var st = s.StarColour;
		m.Set( "g_vGtaStars0", new Vector4( st[0], st[1], st[2], st[3] ) / 255f );
		m.Set( "g_vGtaStars1", new Vector4( st[4], st[5], st[6], st[7] ) / 255f );
		m.Set( "g_vGtaStars2", new Vector4( st[8], st[9], st[10], st[11] ) / 255f );
		m.Set( "g_vGtaLowClouds", V( s.LowCloudsR, s.LowCloudsG, s.LowCloudsB ) );
		m.Set( "g_flGtaRainbow", s.Rainbow );
	}
}
