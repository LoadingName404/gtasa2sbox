using System;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Weather;

/// <summary>Región de clima (<c>eWeatherRegion</c>).</summary>
public enum WeatherRegion { Default = 0, LA, SF, LV, Desert }

/// <summary>
/// Clima: port de <c>CWeather</c> (gta-reversed <c>Weather.cpp</c>; <c>Update</c> 0x72B850). Cada región tiene una lista
/// de 64 climas que avanza uno por hora de juego (cuando el minuto vuelve a 0); entre el clima viejo y el nuevo se
/// interpola con los minutos de la hora (<see cref="InterpolationValue"/>). De aquí salen lluvia, niebla, nubosidad, arco
/// iris, viento y relámpagos para el resto de sistemas. Lo que el juego usa para la partida (sonido del trueno, vibración
/// del mando, partículas de lluvia, calima) queda fuera o pendiente; ver <c>docs/cielo_clima.md</c>.
/// </summary>
public sealed class GameWeather
{
	public const int ListSize = 64;

	// Listas de climas por región (WeatherTypesList*, int8 en el exe: 0x8D5EB0, 0x8D5EF0, 0x8D5F30, 0x8D5F70, 0x8D5FB0;
	// comparadas byte a byte con gta_sa.exe 1.0 US).
	static readonly sbyte[] ListDefault = { 13, 13, 13, 13, 13, 13, 13, 13, 14, 15, 9, 9, 15, 14, 13, 14, 14, 13, 13, 13, 13, 14, 14, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 14, 14, 14, 14, 14, 14, 15, 9, 9, 15, 16, 16, 16, 16, 15, 14, 14, 14, 14, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13 };
	static readonly sbyte[] ListLA = { 2, 2, 0, 0, 0, 2, 2, 2, 3, 0, 3, 2, 0, 0, 3, 3, 3, 4, 4, 0, 0, 1, 1, 0, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 2, 2, 3, 3, 0, 0, 16, 0, 4, 1, 1, 1, 1, 0, 0, 2, 2, 2, 2, 2, 2, 2, 2, 2 };
	static readonly sbyte[] ListSF = { 5, 5, 5, 5, 5, 7, 7, 9, 9, 7, 5, 5, 5, 5, 5, 7, 7, 7, 8, 8, 7, 7, 5, 5, 5, 5, 6, 6, 5, 7, 9, 9, 7, 5, 5, 7, 5, 5, 6, 6, 5, 5, 5, 7, 7, 8, 8, 7, 7, 9, 9, 5, 5, 6, 6, 6, 5, 5, 6, 7, 7, 6, 6, 5 };
	static readonly sbyte[] ListVegas = { 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 10, 10, 10, 10, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 11, 11, 11, 11, 10, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 10, 12, 12, 10, 12, 10, 10 };
	static readonly sbyte[] ListDesert = { 17, 17, 17, 19, 19, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 18, 18, 18, 18, 18, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 19, 19, 19, 17, 17, 17, 17, 17, 17, 17, 17, 17, 17, 18, 18, 18, 17, 17, 17, 17, 17, 17, 17, 19, 19, 19, 17 };

	/// <summary>Viento por clima (<c>WIND_FOR_WEATHER_TYPE</c>, 0x8D5E50; comparado con el exe).</summary>
	static readonly float[] WindForWeather = { 0f, 0.25f, 0f, 0.2f, 0.7f, 0.25f, 0f, 0.7f, 1f, 0f, 0.2f, 0f, 0.4f, 0f, 0.3f, 0.7f, 1f, 0f, 0.3f, 1.5f, 0f, 0f, 0f };
	static readonly float[] WindDirScales = { 1f, 0.5f, 1f, 0.2f, 0.4f, 1f, 1f, 1f, 1f, 0.8f, 0f, 1f, 1f, 0.7f, 1f, 1f }; // 0x8D5FF8
	static readonly float[] WindDirOffsets = { 0.5f, -0.3f, 0.8f, 0f, -0.4f, -0.8f, 0.3f, -0.1f, -0.9f, -0.5f, 0.7f, 0.7f, 0.3f, 0.7f, 0f, -0.5f }; // 0x8D6038

	public WeatherType OldWeatherType = WeatherType.ExtraSunnyLA, NewWeatherType = WeatherType.ExtraSunnyLA;
	/// <summary>Clima forzado (<c>ForceWeather</c>); <see cref="WeatherType.Undefined"/> = sigue la lista.</summary>
	public WeatherType ForcedWeatherType = WeatherType.Undefined;
	public WeatherRegion Region = WeatherRegion.Default;
	public int WeatherTypeInList;
	public float InterpolationValue;

	public float Rain, Sandstorm, WetRoads, CloudCoverage, Foggyness, FoggynessSF, ExtraSunnyness, Rainbow, SunGlare, HeatHaze;
	public float Wind, WindClipped, Wavyness, TrafficLightsBrightness, HeadLightsSpectrum;
	public RwV3 WindDir;
	/// <summary>Bajo el agua (0–1) y dentro de un túnel (0–1). Hoy siempre 0 (pendiente: agua 02h, cull zones).</summary>
	public float UnderWaterness, InTunnelness;
	public bool LightningFlash, LightningBurst;
	public uint LightningStart, LightningFlashLastChange, LightningDuration;

	/// <summary>Contador de cuadros de los relámpagos (ver <see cref="Update"/>).</summary>
	uint _lightningFrame;
	uint _lightningLastTickMs;
	bool _lightningTickInit;

	/// <summary>
	/// Cuadros por segundo con los que se simulan los relámpagos. APROXIMACIÓN: el juego tira los dados una vez por
	/// cuadro y cuenta la ráfaga en cuadros (depende de los FPS; el limitador de PC lo deja en 25), así que aquí se
	/// avanzan en pasos fijos de 1/25 s para que la frecuencia no cambie con los FPS de s&amp;box.
	/// </summary>
	public const int LightningTicksPerSecond = 25;

	/// <summary><c>CWeather::Init</c> (0x72A480).</summary>
	public void Init()
	{
		NewWeatherType = OldWeatherType = WeatherType.ExtraSunnyLA;
		Region = WeatherRegion.Default;
		InterpolationValue = 0f;
		WeatherTypeInList = 0;
		ForcedWeatherType = WeatherType.Undefined;
		Rain = Sandstorm = InTunnelness = 0f;
	}

	public static sbyte[] TypesList( WeatherRegion region ) => region switch
	{
		WeatherRegion.LA => ListLA,
		WeatherRegion.SF => ListSF,
		WeatherRegion.LV => ListVegas,
		WeatherRegion.Desert => ListDesert,
		_ => ListDefault,
	};

	/// <summary><c>CWeather::FindWeatherRegion</c> (basado en 0x72A640).</summary>
	public static WeatherRegion FindWeatherRegion( float x, float y )
	{
		if ( x > 1000f && y > 910f ) return WeatherRegion.LV;
		if ( x > -850f && x < 1000f && y > 1280f ) return WeatherRegion.Desert;
		if ( x < -1430f && y > -580f && y < 1430f ) return WeatherRegion.SF;
		if ( x > 250f && x < 3000f && y > -3000f && y < -850f ) return WeatherRegion.LA;
		return WeatherRegion.Default;
	}

	/// <summary><c>ForceWeather</c>: el siguiente cambio de hora pasa a este clima y se queda.</summary>
	public void ForceWeather( WeatherType w ) => ForcedWeatherType = w;

	/// <summary><c>ForceWeatherNow</c>: cambia ya, sin transición.</summary>
	public void ForceWeatherNow( WeatherType w ) { ForcedWeatherType = w; OldWeatherType = w; NewWeatherType = w; }

	/// <summary><c>ReleaseWeather</c>: vuelve a la lista de la región.</summary>
	public void ReleaseWeather() => ForcedWeatherType = WeatherType.Undefined;

	/// <summary><c>SetWeatherToAppropriateTypeNow</c> (0x72A790): primer clima de la lista de la región, sin forzar.</summary>
	public void SetWeatherToAppropriateTypeNow( RwV3 camPos )
	{
		Region = FindWeatherRegion( camPos.X, camPos.Y );
		var w = (WeatherType)TypesList( Region )[0];
		ForcedWeatherType = WeatherType.Undefined;
		OldWeatherType = NewWeatherType = w;
	}

	static bool IsSunny( WeatherType w ) => w is WeatherType.SunnyLA or WeatherType.SunnySmogLA or WeatherType.SunnyCountryside or WeatherType.SunnySF or WeatherType.SunnyVegas or WeatherType.SunnyDesert;
	static bool IsExtraSunny( WeatherType w ) => w is WeatherType.ExtraSunnyLA or WeatherType.ExtraSunnySmogLA or WeatherType.ExtraSunnyCountryside or WeatherType.ExtraSunnySF or WeatherType.ExtraSunnyVegas or WeatherType.ExtraSunnyDesert;
	static bool IsCloudy( WeatherType w ) => w is WeatherType.CloudyLA or WeatherType.CloudyCountryside or WeatherType.CloudyVegas or WeatherType.CloudySF;
	public static bool IsRainy( WeatherType w ) => w is WeatherType.RainyCountryside or WeatherType.RainySF;
	static bool IsFoggy( WeatherType w ) => w is WeatherType.FoggySF or WeatherType.SandstormDesert;
	static bool IsHeatHazy( WeatherType w ) => w is WeatherType.SunnyDesert or WeatherType.ExtraSunnyDesert or WeatherType.ExtraSunnyVegas or WeatherType.ExtraSunnyLA;

	float LerpOldToNew( Func<WeatherType, bool> pred )
	{
		float from = pred( OldWeatherType ) ? 1f : 0f, to = pred( NewWeatherType ) ? 1f : 0f;
		return from == to ? to : from + (to - from) * InterpolationValue;
	}

	static float StepTo( float from, float to, float step ) => from < to ? MathF.Min( from + step, to ) : MathF.Max( from - step, to );

	/// <summary>
	/// <c>CWeather::Update</c>. <paramref name="camPos"/> en coordenadas del juego; <paramref name="timeMs"/> =
	/// <c>CTimer::GetTimeInMS</c>; <paramref name="timeStep"/> = <c>CTimer::ms_fTimeStep</c> (duración del cuadro / 20 ms);
	/// <paramref name="vectorToSunZ"/> = <c>CTimeCycle::GetVectorToSun().z</c> del cuadro anterior.
	/// </summary>
	public void Update( GameClock clock, RwV3 camPos, uint timeMs, float timeStep, uint frameCounter, float vectorToSunZ, Random rng )
	{
		if ( frameCounter % 16 == 0 ) Region = FindWeatherRegion( camPos.X, camPos.Y );

		// 0x72B866: cambio de clima cuando la hora da la vuelta.
		var prev = InterpolationValue;
		InterpolationValue = (clock.Seconds / 60f + clock.Minutes) / 60f;
		if ( InterpolationValue < prev )
		{
			Region = FindWeatherRegion( camPos.X, camPos.Y );
			OldWeatherType = NewWeatherType;
			if ( ForcedWeatherType >= 0 )
				NewWeatherType = ForcedWeatherType;
			else if ( camPos.Z < 950f ) // por encima de 950 la lista no avanza
			{
				WeatherTypeInList = (WeatherTypeInList + 1) % ListSize;
				NewWeatherType = (WeatherType)TypesList( Region )[WeatherTypeInList];
			}
		}

		UpdateLightning( timeMs, rng );

		// 0x72BB87
		WetRoads = IsRainy( OldWeatherType )
			? (IsRainy( NewWeatherType ) ? 1f : 1f - InterpolationValue)
			: (IsRainy( NewWeatherType ) ? InterpolationValue : 0f);

		var step = timeStep * 0.005f;
		var intensity = ((timeMs >> 13) % 4) * 0.1f + 0.7f;
		Rain = StepTo( Rain, intensity * LerpOldToNew( IsRainy ), step );
		Sandstorm = StepTo( Sandstorm, intensity * LerpOldToNew( w => w == WeatherType.SandstormDesert ), step );
		CloudCoverage = LerpOldToNew( w => !IsSunny( w ) && !IsExtraSunny( w ) );
		Foggyness = LerpOldToNew( IsFoggy );
		FoggynessSF = LerpOldToNew( w => w == WeatherType.FoggySF );
		ExtraSunnyness = LerpOldToNew( IsExtraSunny );

		// 0x72BECB
		Rainbow = IsCloudy( OldWeatherType ) && IsSunny( NewWeatherType ) && InterpolationValue < 0.5f && clock.Hours > 6 && clock.Hours < 21
			? 1f - MathF.Abs( InterpolationValue - 0.25f ) * 4f
			: 0f;

		SunGlare = LerpOldToNew( w => IsExtraSunny( w ) || IsSunny( w ) );
		if ( SunGlare > 0f )
		{
			SunGlare *= MathF.Min( vectorToSunZ * 7f, 1f );
			SunGlare = Math.Clamp( SunGlare, 0f, 1f );
			SunGlare *= 1f - rng.Next( 32 ) * 0.007f;
		}

		HeatHaze = LerpOldToNew( IsHeatHazy );

		// 0x72C398: viento.
		Wind = WindForWeather[(int)OldWeatherType] + (WindForWeather[(int)NewWeatherType] - WindForWeather[(int)OldWeatherType]) * InterpolationValue;
		WindClipped = MathF.Min( Wind, 1f );
		float wx = WindClipped * 0.7f, wy = WindClipped * 0.7f, wz;
		float Off( uint idx, float t ) { var a = WindDirOffsets[idx % 16]; var b = WindDirOffsets[(idx + 1) % 16]; return a + (b - a) * t; }
		var slowIdx = (timeMs / 1024) % 16;
		var slowT = 0.5f - MathF.Cos( (timeMs % 1024) / 1024f * MathF.PI ) * 0.5f;
		var windX = Off( slowIdx, slowT ) * WindClipped * 0.4f + wx;
		var windY = Off( slowIdx + 3, slowT ) * WindClipped * 0.4f + wy;
		wz = Off( slowIdx + 6, slowT ) * WindClipped * 0.2f;
		var gust = (WindClipped - 0.5f) * 0.4f;
		if ( gust > 0f )
		{
			var fastIdx = (timeMs / 256) % 16;
			var fastT = (timeMs % 256) / 256f;
			windX += Off( fastIdx, fastT ) * gust;
			windY += Off( fastIdx + 3, fastT ) * gust;
			wz += Off( fastIdx + 6, fastT ) * gust;
		}
		var scaleIdx = (timeMs / 2048) % 16;
		var scaleT = 0.5f - MathF.Cos( (timeMs % 2048) / 2048f * MathF.PI ) * 0.5f;
		var scale = WindDirScales[scaleIdx] + (WindDirScales[(scaleIdx + 1) % 16] - WindDirScales[scaleIdx]) * scaleT;
		WindDir = new RwV3( scale * windX, scale * windY, wz * scale );

		Wavyness = MathF.Min( WindClipped + 0.3f, 1f );
		Rain = MathF.Min( Rain, 1f - UnderWaterness );

		// 0x72C690
		var h = clock.Hours;
		if ( h > 20 ) TrafficLightsBrightness = 1f;
		else if ( h > 19 ) TrafficLightsBrightness = clock.Minutes / 60f;
		else if ( h > 6 ) TrafficLightsBrightness = 0f;
		else if ( h > 5 ) TrafficLightsBrightness = 1f - clock.Minutes / 60f;
		else TrafficLightsBrightness = 1f;
		HeadLightsSpectrum = MathF.Min( MathF.Max( Rain, Foggyness ), 1f );
		TrafficLightsBrightness = MathF.Max( MathF.Max( TrafficLightsBrightness, WetRoads ), MathF.Max( Foggyness, Rain ) );
	}

	/// <summary>Relámpagos (0x72B96E), en pasos fijos de <see cref="LightningTicksPerSecond"/>.</summary>
	void UpdateLightning( uint timeMs, Random rng )
	{
		const uint tickMs = 1000 / LightningTicksPerSecond;
		if ( !_lightningTickInit ) { _lightningLastTickMs = timeMs; _lightningTickInit = true; }
		var ticks = 0;
		while ( unchecked( timeMs - _lightningLastTickMs ) >= tickMs && ticks < 8 )
		{
			_lightningLastTickMs = unchecked( _lightningLastTickMs + tickMs );
			ticks++;
			_lightningFrame++;
			LightningTick( _lightningLastTickMs, rng );
		}
		if ( unchecked( timeMs - _lightningLastTickMs ) >= tickMs ) _lightningLastTickMs = timeMs; // se atrasó mucho
	}

	void LightningTick( uint timeMs, Random rng )
	{
		// Sin cull zones ni interiores: CamNoRain, PlayerNoRain y CanSeeOutSideFromCurrArea quedan como "afuera".
		if ( IsRainy( NewWeatherType ) && IsRainy( OldWeatherType ) && UnderWaterness <= 0f )
		{
			if ( LightningBurst )
			{
				if ( rng.Next( 256 ) < 24 ) // CGeneral::RandomBool(9.4f)
				{
					LightningBurst = false;
					LightningDuration = Math.Min( _lightningFrame - LightningStart, 20u );
					LightningFlash = false;
				}
				else if ( unchecked( timeMs - LightningFlashLastChange ) > 50 )
				{
					var was = LightningFlash;
					LightningFlash = rng.Next( 2 ) == 0;
					if ( LightningFlash != was ) LightningFlashLastChange = timeMs;
				}
			}
			else if ( rng.Next( 32768 ) < 200 ) // CGeneral::RandomBool(0.6f): rand() < 200 sobre RAND_MAX
			{
				LightningStart = _lightningFrame;
				LightningFlashLastChange = timeMs;
				LightningBurst = true;
				LightningFlash = true;
			}
			else LightningFlash = false;
		}
		else
		{
			LightningFlash = false;
			LightningBurst = false;
		}
	}
}
