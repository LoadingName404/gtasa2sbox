using System;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Weather;

/// <summary>
/// Lo que dibuja el cielo del juego en un cuadro, ya calculado para un shader: degradado de <c>CClouds::RenderSkyPolys</c>
/// (0x714650), sprites de <c>CClouds::Render</c> (0x713950: luna, estrellas del logo R*, nubes bajas, arco iris) y las
/// dos coronas del sol de <c>CCoronas::DoSunAndMoon</c> (0x6FC5A0) con su desvanecimiento y <c>CCoronas::LightsMult</c>.
/// Colores en 0–255 y en gamma (el juego suma los sprites con ONE/ONE sobre un framebuffer de 8 bits); posiciones
/// relativas a la cámara en metros del juego; tamaños = mitad del sprite (ver <see cref="SpriteHalfSize"/>).
/// </summary>
public sealed class GameSky
{
	/// <summary>
	/// Medio tamaño en el mundo, a la profundidad del sprite, de un sprite de <c>CSprite</c> de tamaño 1.
	/// <c>CSprite::CalcScreenCoors</c> da <c>W/z·70/FOV</c> y <c>H/z·70/FOV</c> píxeles; con la cámara del juego (FOV 70 en
	/// 4:3, <c>tan(35°) = 0,7</c>) eso equivale a 1,4 m de ancho y 1,05 m de alto a la distancia z. APROXIMACIÓN: en s&amp;box
	/// los sprites se dibujan con ese tamaño en el mundo, así que se ven como en el juego a FOV 70 y escalan con el FOV real.
	/// </summary>
	public static readonly (float X, float Y) SpriteHalfSize = (1.4f, 1.05f);

	// CClouds::Render_RenderLowClouds: LOW_CLOUDS_COORDS.
	public static readonly RwV3[] LowCloudCoords =
	{
		new( 1f, 0f, 0f ), new( 0.7f, -0.7f, 1f ), new( 0f, -1f, 0.5f ), new( -0.7f, -0.7f, 0f ),
		new( -1f, 0f, 1f ), new( -0.7f, 0.7f, 0.3f ), new( 0f, 1f, 0.9f ), new( 0.7f, 0.7f, 0.4f ),
		new( 0.8f, 0.4f, 1.3f ), new( -0.8f, 0.4f, 1.4f ), new( 0.4f, -0.8f, 1.2f ), new( -0.4f, -0.8f, 1.7f ),
	};

	// Estrellas del logo R* (0x8D55EC, 0x8D5610, 0x8D5634).
	static readonly float[] StarsY = { 0f, 0.05f, 0.13f, 0.40f, 0.70f, 0.60f, 0.27f, 0.55f, 0.75f };
	static readonly float[] StarsZ = { 0f, 0.45f, 0.90f, 1f, 0.85f, 0.52f, 0.48f, 0.35f, 0.20f };
	static readonly float[] StarsSize = { 1f, 1.4f, 0.9f, 1f, 0.6f, 1.5f, 1.3f, 1f, 0.8f };

	/// <summary>Las 11 estrellas de la R (offset desde la cámara, tamaño) y la del asterisco al final (índice 11).</summary>
	public static readonly (RwV3 Offset, float Size)[] Stars = BuildStars();

	static (RwV3, float)[] BuildStars()
	{
		var s = new (RwV3, float)[12];
		for ( int i = 0; i < 11; i++ )
		{
			var k = i % 9;
			s[i] = (new RwV3( i >= 9 ? -100f : 100f, -StarsY[k] * 90f, 10f + StarsZ[k] * 80f ), StarsSize[k] * 0.8f);
		}
		s[11] = (new RwV3( 100f, -90f, 10f ), 5f);
		return s;
	}

	/// <summary>Arco iris: 6 líneas en (i·1,5; 100; 5) de tamaño (2, 50) (<c>Render_MaybeRenderRainbows</c>).</summary>
	public static readonly byte[,] RainbowColours = { { 30, 0, 0 }, { 30, 15, 0 }, { 30, 30, 0 }, { 10, 30, 10 }, { 0, 0, 30 }, { 15, 0, 30 } };

	/// <summary>Posición de la luna respecto de la cámara (<c>CAMERA_TO_CLOUD_OFFSET</c>).</summary>
	public static readonly RwV3 MoonOffset = new( 0f, -100f, 15f );
	/// <summary><c>CCoronas::MoonSize</c> (por defecto 3; lo cambia un script de misión).</summary>
	public int MoonSize = 3;

	// --- Coronas del sol (CRegisteredCorona, ids 1 y 2) ---
	/// <summary><c>CCoronas::LightsMult</c>: baja hasta 0,6 mientras se ve el sol (deslumbra) y vuelve a 1.</summary>
	public float LightsMult = 1f;
	/// <summary>Intensidad desvanecida de la corona del núcleo (id 1) y de la grande (id 2), 0–255.</summary>
	public float SunCoreFade, SunCoronaFade;
	bool _coreActive, _coronaActive, _coreJustCreated, _coronaJustCreated;

	// --- Resultado de Update ---
	public float SkyTopR, SkyTopG, SkyTopB, SkyBottomR, SkyBottomG, SkyBottomB;
	/// <summary>Gris bajo el horizonte ya mezclado con el cielo según la altura y la niebla (RenderSkyPolys).</summary>
	public float BelowHorizonR, BelowHorizonG, BelowHorizonB;
	/// <summary>Sol: posición respecto de la cámara (<c>vecToSun · farClip · 0,95</c>) y, por corona, color final y medio tamaño.</summary>
	public RwV3 SunOffset;
	public float SunCoreR, SunCoreG, SunCoreB, SunCoreHalfX, SunCoreHalfY;
	public float SunCoronaR, SunCoronaG, SunCoronaB, SunCoronaHalfX, SunCoronaHalfY;
	public float MoonR, MoonG, MoonB, MoonHalfX, MoonHalfY;
	/// <summary>Brillo de cada estrella (0–255; 0 = no se dibuja).</summary>
	public readonly float[] StarColour = new float[12];
	public float LowCloudsR, LowCloudsG, LowCloudsB;
	/// <summary><c>CWeather::Rainbow</c> (0–1).</summary>
	public float Rainbow;

	uint _flickerTickMs;
	bool _flickerInit;

	/// <summary>
	/// Coronas del sol: <c>DoSunAndMoon</c> + <c>CCoronas::Update</c>. <paramref name="coreOffScreen"/> y
	/// <paramref name="coronaOffScreen"/> = <c>m_bOffScreen</c> del último dibujo (fuera de la pantalla, detrás de la cámara
	/// o más lejos que la distancia de dibujo); <paramref name="coronaLosClear"/> = <c>CWorld::GetIsLineOfSightClear</c>
	/// del sol a la cámara contra edificios. APROXIMACIÓN: la intensidad se guarda en float; el juego la trunca a byte en
	/// cada cuadro (a muchos FPS el paso de 1,5·timestep no llegaría a subirla).
	/// </summary>
	public void UpdateCoronas( RwV3 vectorToSun, float timeStep, bool coreOffScreen, bool coronaOffScreen, bool coronaLosClear )
	{
		bool regCore = vectorToSun.Z > -0.1f, regCorona = vectorToSun.Z > 0f;
		if ( regCore && !_coreActive ) { _coreActive = true; _coreJustCreated = true; SunCoreFade = 0f; }
		if ( regCorona && !_coronaActive ) { _coronaActive = true; _coronaJustCreated = true; SunCoronaFade = 0f; }

		LightsMult = MathF.Min( timeStep * 0.03f + LightsMult, 1f );
		var fadeStep = timeStep * 1.5f;
		if ( _coreActive )
			UpdateCorona( ref SunCoreFade, ref _coreActive, ref _coreJustCreated, regCore ? 255f : 0f, fadeStep, coreOffScreen, true, false, timeStep );
		if ( _coronaActive )
			UpdateCorona( ref SunCoronaFade, ref _coronaActive, ref _coronaJustCreated, regCorona ? 255f : 0f, fadeStep, coronaOffScreen, coronaLosClear, true, timeStep );
	}

	void UpdateCorona( ref float faded, ref bool active, ref bool justCreated, float alpha, float fadeStep, bool offScreen, bool losClear, bool isSunFlare, float timeStep )
	{
		if ( losClear )
		{
			if ( offScreen ) faded = MathF.Max( 0f, faded - fadeStep );
			else
			{
				faded = faded < alpha ? MathF.Min( faded + fadeStep, alpha ) : MathF.Max( faded - fadeStep, alpha );
				if ( isSunFlare ) LightsMult = MathF.Max( 0.6f, LightsMult - timeStep * 0.06f );
			}
		}
		else faded = MathF.Max( 0f, faded - fadeStep );
		if ( faded <= 0f && !justCreated ) active = false;
		justCreated = false;
	}

	static float CalculateColorWithBalance( float c, float balance ) => (byte)(c * (1f - balance));
	/// <summary><c>CalcSpriteColor</c>: <c>(color · intensidad) &gt;&gt; 8</c>.</summary>
	static float Sprite( float c, int intensity ) => ((int)c * intensity) >> 8;

	/// <summary>
	/// Valores del cielo del cuadro (<c>RenderSkyPolys</c> y <c>CClouds::Render</c> tras <c>CTimeCycle::Update</c>).
	/// <paramref name="camZ"/> = altura de la cámara. La distancia de dibujo sale de <c>tc.CurrentColours.FarClip</c> y con
	/// <c>CWeather::LightningFlash</c> el horizonte queda blanco como en el juego (<c>SetFogRed(255)…</c>).
	/// </summary>
	public void Update( GameClock clock, GameWeather weather, GameTimeCycle tc, RwV3 vectorToSun, float camZ, uint timeMs, Random rng )
	{
		var c = tc.CurrentColours;
		SkyTopR = (byte)c.SkyTopRed; SkyTopG = (byte)c.SkyTopGreen; SkyTopB = (byte)c.SkyTopBlue;
		SkyBottomR = (byte)c.SkyBottomRed; SkyBottomG = (byte)c.SkyBottomGreen; SkyBottomB = (byte)c.SkyBottomBlue;
		if ( weather.LightningFlash ) SkyBottomR = SkyBottomG = SkyBottomB = 255f;

		// RenderSkyPolys: el gris de abajo se acerca al color del horizonte con la altura y la niebla.
		var blend = MathF.Max( Math.Clamp( (camZ - 25f) * (1f / 80f), 0f, 1f ), weather.Foggyness );
		// (RwUInt8) de un negativo: el byte bajo del entero (resta módulo 256), como el exe.
		float Grey( byte g, float sky ) => unchecked( (byte)(g + (byte)(int)(blend * (sky - g))) );
		BelowHorizonR = Grey( tc.BelowHorizonGreyRed, SkyBottomR );
		BelowHorizonG = Grey( tc.BelowHorizonGreyGreen, SkyBottomG );
		BelowHorizonB = Grey( tc.BelowHorizonGreyBlue, SkyBottomB );

		// Sol: DoSunAndMoon + CCoronas::Render. La escala por niebla usa la profundidad del sprite (min(40, z) = 40).
		var farClip = c.FarClip;
		SunOffset = vectorToSun * (farClip * 0.95f);
		var scale = weather.Foggyness + 1f;
		void Corona( float fade, ushort r, ushort g, ushort b, float size, out float cr, out float cg, out float cb, out float hx, out float hy )
		{
			var intensity = (short)fade;
			var inv = 1f / scale; // LerpColorC(c, 1 / scale)
			cr = Sprite( (byte)((byte)r * inv), intensity );
			cg = Sprite( (byte)((byte)g * inv), intensity );
			cb = Sprite( (byte)((byte)b * inv), intensity );
			hx = SpriteHalfSize.X * c.SunSize * size;
			hy = SpriteHalfSize.Y * c.SunSize * size * scale;
		}
		Corona( _coreActive ? SunCoreFade : 0f, c.SunCoreRed, c.SunCoreGreen, c.SunCoreBlue, 2.7335f, out SunCoreR, out SunCoreG, out SunCoreB, out SunCoreHalfX, out SunCoreHalfY );
		Corona( _coronaActive ? SunCoronaFade : 0f, c.SunCoronaRed, c.SunCoronaGreen, c.SunCoronaBlue, 6f, out SunCoronaR, out SunCoronaG, out SunCoronaB, out SunCoronaHalfX, out SunCoronaHalfY );

		var colorBalance = MathF.Max( weather.Foggyness, weather.CloudCoverage );

		// Luna: de 0:00 a 7:20, más brillante a las 3:40 (verificado en el exe: 220 minutos, no 20:20–3:40).
		MoonR = MoonG = MoonB = 0f;
		var moonVis = (uint)MathF.Abs( clock.MinutesToday - 220f );
		if ( moonVis < 220 )
		{
			var colorB = 220u - moonVis;
			var colorRG = CalculateColorWithBalance( colorB, colorBalance );
			if ( colorRG != 0 )
			{
				MoonR = MoonG = Sprite( colorRG, 255 );
				MoonB = Sprite( (byte)(colorB * 0.85f), 255 );
			}
		}
		var moonSize = MoonSize * 2f + 4f;
		MoonHalfX = SpriteHalfSize.X * moonSize;
		MoonHalfY = SpriteHalfSize.Y * moonSize;

		// Estrellas del logo R*, de 22:00 a 6:00 (aparecen durante la hora 22 y se van durante la hora 5). El parpadeo
		// (rand() por estrella y por cuadro) se sortea a 25 Hz para no depender de los FPS.
		Array.Clear( StarColour, 0, StarColour.Length );
		if ( clock.IsTimeInRange( 22, 6 ) )
		{
			uint t = clock.Hours == 22 ? clock.Minutes : clock.Hours == 5 ? 60u - clock.Minutes : 60u;
			if ( t != 0 )
			{
				var colorB = (byte)(255u * t / 60u);
				if ( !_flickerInit || unchecked( timeMs - _flickerTickMs ) >= 40 || _starRand == null )
				{
					_flickerInit = true;
					_flickerTickMs = timeMs;
					_starRand ??= new int[12];
					for ( int i = 0; i < 11; i++ ) _starRand[i] = rng.Next( 32 );
					_starRand[11] = rng.Next( 128 );
				}
				for ( int i = 0; i < 11; i++ ) StarColour[i] = Sprite( CalculateColorWithBalance( colorB, _starRand[i] * 0.015f ), 255 );
				StarColour[11] = Sprite( CalculateColorWithBalance( colorB, _starRand[11] * 0.0015625f + 0.5f ), 255 );
			}
		}

		// Nubes bajas: además se apagan con el cielo muy despejado.
		var cloudBalance = MathF.Max( colorBalance, weather.ExtraSunnyness );
		LowCloudsR = Sprite( CalculateColorWithBalance( (byte)c.LowCloudsRed, cloudBalance ), 255 );
		LowCloudsG = Sprite( CalculateColorWithBalance( (byte)c.LowCloudsGreen, cloudBalance ), 255 );
		LowCloudsB = Sprite( CalculateColorWithBalance( (byte)c.LowCloudsBlue, cloudBalance ), 255 );

		Rainbow = weather.Rainbow;
	}

	int[] _starRand;
}
