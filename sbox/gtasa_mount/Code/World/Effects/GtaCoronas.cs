using GtaSa.Formats.Dff;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// Coronas y luces 2DFX del mapa (tarea 02i): farolas, neones, luces de edificios, semáforos y destellos de sol. Cada cuadro hace
/// lo que el juego: <c>CEntity::ProcessLightsForEntity</c> (0x6FC7A0, <see cref="Light2dLogic"/>) para cada entidad que se
/// dibuja, <c>CCoronas::RegisterCorona</c> / <c>Update</c> (<see cref="CoronaPool"/>, 64 coronas, desvanecido y línea de vista)
/// y <c>CCoronas::Render</c> (aquí, un <see cref="SpriteRenderer"/> aditivo que mira a la cámara por corona).
/// Color, tamaño, distancia, destello y horario salen de los 2DFX de cada modelo (<see cref="ModelLights"/>); la hora y el clima,
/// de <see cref="GtaTimeOfDay"/>: solo de noche (balance día/noche del juego), más con lluvia y niebla.
/// <para>
/// APROXIMACIONES: sin sombras estáticas de luz (<c>StoreStaticShadow</c>), sin luces de niebla (<c>PLTYPE_ONLYFOGEFFECT</c>), sin
/// reflejos en calle mojada ni flares de faros; el sprite hace prueba de profundidad contra el mundo siempre (el juego solo
/// con las coronas de línea de vista); semáforos y cruces de tren sin script (los semáforos de <c>CTrafficLights</c> no se
/// portan: sin tráfico); las luces puntuales de s&amp;box (<see cref="PointLights"/>) van apagadas por defecto porque el
/// prelight nocturno de los edificios ya trae la luz horneada.
/// </para>
/// </summary>
[Title( "GTA SA: coronas y luces 2DFX" ), Category( "GTA SA" ), Icon( "lightbulb" )]
public sealed class GtaCoronas : Component
{
	/// <summary>El tamaño de corona del juego (<c>CSprite::CalcScreenCoors</c> con FOV 70): medio lado = tamaño × 1,4 m.</summary>
	const float HalfSizePerSize = 1.4f;

	/// <summary>Cámara que hace de <c>TheCamera</c>. Vacía = la cámara principal de la escena.</summary>
	[Property, Group( "Opciones" )] public CameraComponent CameraOverride { get; set; }

	/// <summary>Multiplica el brillo de las coronas (1 = la fórmula del juego). Para ajustar a ojo contra el original.</summary>
	[Property, Group( "Opciones" ), Range( 0.05f, 4f )] public float Brightness { get; set; } = 1f;

	/// <summary>Dibuja las coronas. Apagado: solo se evalúan (para medir).</summary>
	[Property, Group( "Opciones" )] public bool Draw { get; set; } = true;

	/// <summary>
	/// Luces puntuales de s&amp;box en las luces 2DFX más cercanas (<c>CPointLights</c>). Apagado por defecto: los edificios
	/// ya traen su luz nocturna horneada en el prelight (02f) y la puntual la doblaría (decisión pendiente con el usuario).
	/// </summary>
	[Property, Group( "Luces puntuales" )] public bool PointLights { get; set; }

	/// <summary>Cuántas luces puntuales de s&amp;box como máximo (las más cercanas a la cámara).</summary>
	[Property, Group( "Luces puntuales" ), Range( 1, 32 )] public int PointLightCount { get; set; } = 8;

	/// <summary>Intensidad de las luces puntuales (multiplica el color del 2DFX; el juego usa el color × brillo).</summary>
	[Property, Group( "Luces puntuales" ), Range( 0.1f, 10f )] public float PointLightScale { get; set; } = 1f;

	// --- Estado (solo lectura: pruebas, Borealis) ---
	/// <summary>Entidades con luces evaluadas el último cuadro.</summary>
	public int Entities { get; private set; }
	/// <summary>Luces evaluadas el último cuadro (las prendidas y las apagadas).</summary>
	public int Evaluated { get; private set; }
	/// <summary>Luces prendidas (registran corona de color).</summary>
	public int LightsOn { get; private set; }
	/// <summary>Coronas vivas y dibujadas.</summary>
	public int Registered => _pool.Count;
	public int Drawn { get; private set; }
	public int Dropped => _pool.Dropped;
	public float Milliseconds { get; private set; }

	readonly CoronaPool _pool = new();
	readonly Random _rng = new();
	readonly Dictionary<string, Sprite> _sprites = new();
	readonly List<(float Dist, Vector3 Pos, Color Color, float Range)> _lit = new();
	GameObject _root;
	GtaWorldStreamer _streamer;
	SpriteRenderer[] _renderers;
	PointLight[] _pointLights;
	uint _frame;
	RealTimeSince _since;

	// Cámara del cuadro.
	RwV3 _camGta;
	Vector3 _camSbox;
	float _spriteBrightness, _balance, _wetRoads, _rain, _foggyness;
	uint _nowMs;
	Rotation _camRotInv;
	float _tanH, _tanV;

	protected override void OnEnabled()
	{
		_root = new GameObject( GameObject, true, "Coronas (CCoronas)" );
		_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		_renderers = new SpriteRenderer[CoronaPool.MaxCoronas];
		for ( var i = 0; i < _renderers.Length; i++ )
		{
			var go = new GameObject( _root, true, $"Corona {i}" );
			var r = go.AddComponent<SpriteRenderer>();
			r.Additive = true;
			r.Lighting = false;
			r.Shadows = false;
			r.DepthFeather = 0f;
			r.FogStrength = 0f;
			r.IsSorted = false;
			r.Enabled = false;
			_renderers[i] = r;
		}
	}

	protected override void OnDisabled()
	{
		if ( _root.IsValid() ) _root.Destroy();
		_root = null;
		_renderers = null;
		_pointLights = null;
		_sprites.Clear();
		foreach ( var c in _pool.Coronas ) c.Id = 0;
	}

	CameraComponent ActiveCamera => CameraOverride.IsValid() ? CameraOverride : Scene?.Camera;

	protected override void OnUpdate()
	{
		var time = GtaTimeOfDay.Current;
		var camera = ActiveCamera;
		if ( !_streamer.IsValid() ) _streamer = Scene.GetAllComponents<GtaWorldStreamer>().FirstOrDefault();
		var streamer = _streamer;
		if ( time == null || !time.HasColours || !camera.IsValid() || streamer == null || !streamer.SceneLoaded || _renderers == null ) return;
		var t0 = System.Diagnostics.Stopwatch.GetTimestamp();

		_frame++;
		_nowMs = (uint)(_since * 1000f);
		var timeStep = Math.Clamp( Time.Delta * 1000f / 20f, 0.00001f, 3f );
		_camSbox = camera.WorldPosition;
		_camGta = GtaSpaceSbox.ToGta( _camSbox );
		_camRotInv = camera.WorldRotation.Inverse;
		_tanH = MathF.Tan( camera.FieldOfView.DegreeToRadian() * 0.5f );
		_tanV = _tanH / (Screen.Height > 0 ? Screen.Width / Screen.Height : 16f / 9f);
		var colours = time.TimeCycle.CurrentColours;
		var weather = time.GameWeather;
		_spriteBrightness = colours.SpriteBrightness;
		_balance = GtaWorldLighting.DayNightBalance( time.Clock.MinutesToday );
		_wetRoads = weather.WetRoads;
		_rain = weather.Rain;
		_foggyness = weather.Foggyness;

		// CEntity::PreRender de lo que se dibuja → ProcessLightsForEntity.
		Entities = Evaluated = LightsOn = 0;
		_lit.Clear();
		streamer.ForEachDrawn( ProcessEntity );

		// CCoronas::Update (desvanecido y línea de vista) y Render.
		_pool.Update( timeStep, _camGta, LineOfSightClear );
		RenderCoronas( camera, time );
		UpdatePointLights();
		Milliseconds = (float)System.Diagnostics.Stopwatch.GetElapsedTime( t0 ).TotalMilliseconds;
	}

	/// <summary><c>CWorld::GetIsLineOfSightClear(corona, cámara, buildings)</c>: solo lo estático tapa la corona.</summary>
	bool LineOfSightClear( RwV3 corona, RwV3 camera )
	{
		var from = GtaSpaceSbox.ToSbox( corona );
		var to = GtaSpaceSbox.ToSbox( camera );
		// Un poco hacia la cámara: la corona está pegada al poste o a la pared que la lleva.
		var dir = (to - from).Normal;
		from += dir * GtaSpaceSbox.ToSbox( 0.3f );
		return !Scene.Trace.Ray( from, to ).IgnoreDynamic().Run().Hit;
	}

	void ProcessEntity( int instance, string model, Transform xf )
	{
		var entries = ModelLights.Get( model );
		if ( entries == null || entries.Length == 0 ) return;
		// "else if ( m_matrix && m_matrix->GetUp().z < 0.96f ) return;"
		if ( (xf.Rotation * Vector3.Up).z < 0.96f ) return;
		Entities++;

		// m_nRandomSeed: un número fijo por entidad (en el juego sale de CGeneral::GetRandomNumber al crearla).
		var seed = (uint)((uint)(instance * 2654435761u) >> 16);
		var origin = GtaSpaceSbox.ToGta( xf.Position );
		var id = (uint)instance * 64u + 1u;
		foreach ( var (index, fx) in entries )
		{
			var posSbox = xf.PointToWorld( GtaSpaceSbox.ToSbox( fx.Position ) );
			var posGta = GtaSpaceSbox.ToGta( posSbox );
			var corona = id + (uint)index;
			// El juego solo recorre las entidades de la lista de render (dentro del frustum); la nuestra es un círculo de 360°.
			// Sin este filtro, las luces de atrás llenarían las 64 coronas. Con margen: la corona de una entidad a medias en
			// pantalla puede estar un poco fuera.
			if ( !InView( posSbox ) ) continue;
			if ( fx.Type == Dff2dEffectType.SunGlare ) { ProcessSunGlare( corona, posGta, origin ); continue; }

			var l = fx.Light;
			Evaluated++;
			var dirDot = 1f;
			if ( l.CheckDirection() )
			{
				var dir = xf.Rotation * new Vector3( l.OffsetX, l.OffsetY, l.OffsetZ );
				dirDot = Vector3.Dot( dir, _camSbox - posSbox );
			}
			var s = Light2dLogic.Process( l, index, seed, _nowMs, _frame, _balance, _wetRoads, _rain, origin.X, origin.Y, dirDot, _spriteBrightness, _rng );
			var tex = string.IsNullOrEmpty( l.CoronaTexture ) ? "coronastar" : l.CoronaTexture.ToLowerInvariant();
			var range = l.CoronaFarClip;
			var los = l.CheckObstacles();
			if ( s.On )
			{
				LightsOn++;
				if ( !l.WithoutCorona() )
					_pool.Register( corona, s.R, s.G, s.B, s.Alpha, posGta, s.Size, range, tex, los, l.OnlyLongDistance(), 0.8f, false, 15f, l.OnlyFromBelow(), _camGta );
				if ( PointLights && l.PointLightRange != 0f && (l.Color.R | l.Color.G | l.Color.B) != 0 )
				{
					var mult = s.LightFade * s.TimeFade / 256f * PointLightScale;
					_lit.Add( (Vector3.DistanceBetween( posSbox, _camSbox ), posSbox,
						new Color( l.Color.R * mult, l.Color.G * mult, l.Color.B * mult ), GtaSpaceSbox.ToSbox( l.PointLightRange )) );
				}
			}
			else if ( s.OffVersion && !l.WithoutCorona() )
				_pool.Register( corona, 0, 0, 0, 255, posGta, l.CoronaSize, range, tex, los, l.OnlyLongDistance(), 1.5f, false, 15f, false, _camGta );
			else if ( s.UpdateCoords )
				_pool.UpdateCoords( corona, posGta, range, _camGta );
		}
	}

	/// <summary>APROXIMACIÓN: ¿cae el punto dentro del frustum de la cámara (con margen)? Sustituye al recorte de la lista de render.</summary>
	bool InView( Vector3 posSbox )
	{
		var local = _camRotInv * (posSbox - _camSbox);
		if ( local.x <= 0f ) return false;
		return MathF.Abs( local.y ) <= local.x * _tanH * 1.5f && MathF.Abs( local.z ) <= local.x * _tanV * 1.5f;
	}

	/// <summary><c>EFFECT_SUN_GLARE</c> de <c>ProcessLightsForEntity</c>: destello del sol en cristales (solo con sol).</summary>
	void ProcessSunGlare( uint id, RwV3 effectPos, RwV3 origin )
	{
		var time = GtaTimeOfDay.Current;
		var glareAmount = time.GameWeather.SunGlare;
		if ( glareAmount <= 0.001f ) return;
		var toEffect = effectPos - origin;
		var len = toEffect.Length;
		if ( len < 1e-4f ) return;
		var direction = toEffect * (1f / len);
		var cameraDir = _camGta - effectPos;
		var cameraDist = cameraDir.Length;
		if ( cameraDist < 1e-3f ) return;
		var scale = 2f / cameraDist;
		var scaled = cameraDir * scale;
		var combined = direction + scaled;
		var cl = combined.Length;
		if ( cl < 1e-5f ) return;
		combined = combined * (1f / cl);
		var dot = -RwV3.Dot( combined, time.TimeCycle.VectorToSun );
		if ( dot <= 0f ) return;
		var glare = MathF.Sqrt( dot ) * glareAmount;
		var radius = MathF.Sqrt( cameraDist ) * glareAmount * 0.5f;
		var c = time.TimeCycle.CurrentColours;
		byte B( float core ) => (byte)Math.Clamp( (core + 510f) * glare / 3f, 0f, 255f );
		_pool.Register( id, B( c.SunCoreRed ), B( c.SunCoreGreen ), B( c.SunCoreBlue ), 255, effectPos + scaled, radius, 120f, "coronastar",
			false, false, 1.5f, false, 15f, false, _camGta );
	}

	Sprite SpriteFor( string name )
	{
		if ( _sprites.TryGetValue( name, out var s ) ) return s;
		var tex = Texture.Load( $"mount://gtasa/txd/particle/{name}.vtex" );
		s = tex == null ? null : Sprite.FromTexture( tex );
		_sprites[name] = s;
		return s;
	}

	/// <summary>
	/// <c>CCoronas::Render</c> (0x6FAEC0): para cada corona calcula si está en pantalla (<c>m_bOffScreen</c>, para el desvanecido del
	/// cuadro siguiente), su intensidad según la distancia y la dibuja aditiva, un poco acercada a la cámara.
	/// </summary>
	void RenderCoronas( CameraComponent camera, GtaTimeOfDay time )
	{
		var farClip = time.FarClipMeters;
		var tanH = MathF.Tan( camera.FieldOfView.DegreeToRadian() * 0.5f );
		var aspect = Screen.Height > 0 ? Screen.Width / Screen.Height : 16f / 9f;
		var tanV = tanH / aspect;
		var rot = camera.WorldRotation;
		Drawn = 0;
		for ( var i = 0; i < _renderers.Length; i++ )
		{
			var c = _pool.Coronas[i];
			var r = _renderers[i];
			if ( c.Id == 0 || (c.FadedIntensity == 0 && c.A == 0) ) { if ( r.Enabled ) r.Enabled = false; continue; }

			// CSprite::CalcScreenCoors: más cerca que near + 1 o más lejos que el far clip = fuera.
			var local = rot.Inverse * (GtaSpaceSbox.ToSbox( c.Position ) - _camSbox);
			var z = local.x / GtaSpaceSbox.ToSbox( 1f ); // profundidad de vista en metros
			var off = z <= 1.1f || z >= farClip;
			if ( !off ) off = MathF.Abs( local.y / local.x ) > tanH || MathF.Abs( local.z / local.x ) > tanV;
			c.OffScreen = off;
			if ( off || c.FadedIntensity == 0 || z >= c.FarClip || !Draw ) { if ( r.Enabled ) r.Enabled = false; continue; }

			var sprite = SpriteFor( c.Texture );
			if ( sprite == null ) { if ( r.Enabled ) r.Enabled = false; continue; }

			var intensity = CoronaPool.Intensity( c, z );
			// Niebla: la corona se estira y se oscurece (scale = min(40, z) * Foggyness / 40 + 1).
			var scale = MathF.Min( 40f, z ) * _foggyness / 40f + 1f;
			// RenderOneXLUSprite_Rotate_Aspect: nada a menos de 1,3 m; se enciende entre 1,3 y 2,3 m.
			if ( z < 1.3f ) { if ( r.Enabled ) r.Enabled = false; continue; }
			if ( z < 2.3f ) intensity *= (z - 1.3f);

			var toCam = (_camGta - c.Position);
			var len = toCam.Length;
			var pulled = len > 1e-4f ? c.Position + toCam * (c.NearClip / len) : c.Position;
			var half = c.Size * HalfSizePerSize;
			var k = intensity / 255f / scale / 255f * Brightness;
			r.Sprite = sprite;
			r.GameObject.WorldPosition = GtaSpaceSbox.ToSbox( pulled );
			r.Size = new Vector2( GtaSpaceSbox.ToSbox( half * 2f ), GtaSpaceSbox.ToSbox( half * 2f * scale ) );
			// El juego suma en espacio gamma (ONE/ONE sobre el framebuffer sin linealizar); s&box suma en lineal: se pasa el color a lineal.
			r.Color = new Color( Lin( c.R * k ), Lin( c.G * k ), Lin( c.B * k ), 1f );
			r.Enabled = true;
			Drawn++;
		}
	}

	static float Lin( float c )
	{
		c = Math.Clamp( c, 0f, 1f );
		return c <= 0.04045f ? c / 12.92f : MathF.Pow( (c + 0.055f) / 1.055f, 2.4f );
	}

	void UpdatePointLights()
	{
		if ( !PointLights )
		{
			if ( _pointLights != null ) foreach ( var l in _pointLights ) if ( l.IsValid() ) l.Enabled = false;
			return;
		}
		var n = Math.Clamp( PointLightCount, 1, 32 );
		if ( _pointLights == null || _pointLights.Length != n )
		{
			if ( _pointLights != null ) foreach ( var l in _pointLights ) if ( l.IsValid() ) l.GameObject.Destroy();
			_pointLights = new PointLight[n];
			for ( var i = 0; i < n; i++ )
			{
				var go = new GameObject( _root, true, $"Luz puntual {i}" );
				go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
				var pl = go.AddComponent<PointLight>();
				pl.Shadows = false;
				pl.Enabled = false;
				_pointLights[i] = pl;
			}
		}
		_lit.Sort( ( a, b ) => a.Dist.CompareTo( b.Dist ) );
		for ( var i = 0; i < _pointLights.Length; i++ )
		{
			var pl = _pointLights[i];
			if ( i >= _lit.Count ) { pl.Enabled = false; continue; }
			var (_, pos, color, range) = _lit[i];
			pl.GameObject.WorldPosition = pos;
			pl.Radius = range;
			pl.LightColor = color;
			pl.Enabled = true;
		}
	}
}
