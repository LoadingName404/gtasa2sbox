using System;
using System.Collections.Generic;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.World;

/// <summary><c>e2dCoronaFlashType</c> (gta-reversed <c>Plugins/TwoDEffectPlugin/2dEffect.h</c>).</summary>
public enum CoronaFlashType : byte
{
	Default = 0, Random = 1, RandomWhenWet = 2, Anim4x = 3, Anim2x = 4, Anim1x = 5, Unknown = 6,
	TrafficLight = 7, TrainCrossing = 8, Unused = 9, OnlyRain = 10, FiveOnFiveOff = 11, SixOnFourOff = 12, FourOnSixOff = 13,
}

/// <summary>Bits de <see cref="Dff2dLight.Flags"/> (<c>tEffectLight</c>: <c>m_nFlags</c> = flags1 | flags2 &lt;&lt; 8).</summary>
public static class Light2dFlags
{
	public static bool CheckObstacles( this Dff2dLight l ) => (l.Flags1 & 0x01) != 0;
	public static int FogType( this Dff2dLight l ) => (l.Flags1 >> 1) & 3;
	public static bool WithoutCorona( this Dff2dLight l ) => (l.Flags1 & 0x08) != 0;
	public static bool OnlyLongDistance( this Dff2dLight l ) => (l.Flags1 & 0x10) != 0;
	public static bool AtDay( this Dff2dLight l ) => (l.Flags1 & 0x20) != 0;
	public static bool AtNight( this Dff2dLight l ) => (l.Flags1 & 0x40) != 0;
	public static bool Blinking1( this Dff2dLight l ) => (l.Flags1 & 0x80) != 0;
	public static bool OnlyFromBelow( this Dff2dLight l ) => (l.Flags2 & 0x01) != 0;
	public static bool Blinking2( this Dff2dLight l ) => (l.Flags2 & 0x02) != 0;
	public static bool UpdateHeightAboveGround( this Dff2dLight l ) => (l.Flags2 & 0x04) != 0;
	public static bool CheckDirection( this Dff2dLight l ) => (l.Flags2 & 0x08) != 0;
	public static bool Blinking3( this Dff2dLight l ) => (l.Flags2 & 0x10) != 0;
}

/// <summary>Lo que decide una luz 2DFX en un cuadro (<c>CEntity::ProcessLightsForEntity</c>).</summary>
public struct Light2dState
{
	/// <summary>Luz prendida (<c>ApplyLight</c>): corona con el color de la luz.</summary>
	public bool On;
	/// <summary>Versión apagada (<c>ApplyOnVersion</c>): corona negra que queda de "lámpara apagada".</summary>
	public bool OffVersion;
	/// <summary>Solo actualizar la posición de una corona ya registrada (<c>UpdateCoors</c>).</summary>
	public bool UpdateCoords;
	/// <summary>Color × brillo (0–255) y alfa de la corona (<c>LightFade</c> × 255).</summary>
	public byte R, G, B, Alpha;
	public float Size;
	/// <summary>Parpadeo/brillo ya multiplicado por <c>SpriteBrightness / 10</c> (lo usa también la luz puntual).</summary>
	public float TimeFade;
	public float LightFade;
}

/// <summary>
/// Port de la parte de luces de <c>CEntity::ProcessLightsForEntity</c> (0x6FC7A0): cuándo está prendida una luz 2DFX
/// (horario día/noche, destellos, parpadeos) y con qué color/tamaño se registra su corona. Sin sombras estáticas ni luces
/// puntuales de niebla (APROXIMACIÓN: solo la corona y la luz puntual).
/// </summary>
public static class Light2dLogic
{
	static readonly ushort[] RandomSeedRandomiser = { 0, 27034, 43861, 52326, 64495, 38437, 21930, 39117 };
	const float FadeRate = 0.0009f;

	/// <param name="light">La luz del modelo.</param>
	/// <param name="index">Índice del efecto en el modelo (<c>C</c>; cuenta todos los 2DFX, no solo las luces).</param>
	/// <param name="entitySeed"><c>m_nRandomSeed</c> de la entidad.</param>
	/// <param name="timeMs"><c>CTimer::GetTimeInMS</c>.</param>
	/// <param name="frame"><c>CTimer::GetFrameCounter</c>.</param>
	/// <param name="dayNightBalance">0 día, 1 noche (<c>GetDayNightBalance</c>).</param>
	/// <param name="wetRoads"><c>CWeather::WetRoads</c>.</param>
	/// <param name="rain"><c>CWeather::Rain</c>.</param>
	/// <param name="entityX">Posición X del origen de la entidad (para los destellos 11–13).</param>
	/// <param name="entityY">Posición Y del origen de la entidad.</param>
	/// <param name="directionDot">Producto punto de la dirección de la luz (en mundo) con (cámara − corona); solo se mira con <c>CheckDirection</c>.</param>
	/// <param name="spriteBrightness"><c>m_CurrentColours.m_fSpriteBrightness</c> (× 10 como lo guarda el timecyc).</param>
	/// <param name="random">Para <c>CGeneral::GetRandomNumber</c> (parpadeo 1).</param>
	public static Light2dState Process( Dff2dLight light, int index, uint entitySeed, uint timeMs, uint frame, float dayNightBalance,
		float wetRoads, float rain, float entityX, float entityY, float directionDot, float spriteBrightness, Random random )
	{
		var s = new Light2dState { Size = light.CoronaSize };
		var timeFade = 1f;
		var lightFade = 1f;
		var seed = (uint)((ushort)entitySeed ^ RandomSeedRandomiser[index % 8]);
		bool applyLight = false, applyOff = false, applyOn = false, updateCoors = false;

		bool atDay = light.AtDay(), atNight = light.AtNight();
		if ( atDay && atNight ) applyOff = true;
		else if ( atDay && dayNightBalance < 1f ) { applyOff = true; lightFade = 1f - dayNightBalance; }
		else if ( atNight && dayNightBalance > 0f ) { applyOff = true; lightFade = dayNightBalance; }

		var flash = (CoronaFlashType)light.CoronaFlashType;
		if ( (flash == CoronaFlashType.RandomWhenWet && wetRoads > 0.5f) || applyOff )
		{
			switch ( flash )
			{
				case CoronaFlashType.Default:
					applyLight = true;
					break;
				case CoronaFlashType.Random:
				case CoronaFlashType.RandomWhenWet:
					if (((timeMs ^ seed) & 0x60) != 0) applyLight = true; else applyOn = true;
					if (((seed ^ (timeMs / 4096)) & 0x3) != 0) applyLight = true;
					break;
				case CoronaFlashType.Anim4x:
					if (((timeMs + (uint)index * 128) & 0x200) == 0) updateCoors = true; else applyLight = true;
					break;
				case CoronaFlashType.Anim2x:
					if (((timeMs + (uint)index * 256) & 0x400) == 0) updateCoors = true; else applyLight = true;
					break;
				case CoronaFlashType.Anim1x:
					if (((timeMs + (uint)index * 512) & 0x800) == 0) updateCoors = true; else applyLight = true;
					break;
				case CoronaFlashType.Unknown:
					if ( (byte)seed > 0x10 ) { applyLight = true; break; }
					if (((timeMs ^ (seed * 8)) & 0x60) != 0) applyLight = true; else applyOn = true;
					if (((seed ^ (timeMs / 4096)) & 0x3) != 0) applyLight = true;
					break;
				case CoronaFlashType.TrainCrossing:
					// Los cruces de tren no se activan sin el script (bTrainCrossEnabled): apagadas. APROXIMACIÓN.
					applyLight = false;
					break;
				case CoronaFlashType.Unused:
					// CBridge::ShouldLightsBeFlashing: sin puentes levadizos, nunca.
					break;
				case CoronaFlashType.OnlyRain:
					if ( rain > 0.0001f ) { timeFade = rain; applyLight = true; }
					break;
				case CoronaFlashType.FiveOnFiveOff:
				case CoronaFlashType.SixOnFourOff:
				case CoronaFlashType.FourOnSixOff:
				{
					applyLight = true;
					var offset = timeMs + 3333u * (uint)(light.CoronaFlashType - 11);
					offset += (uint)(int)(entityX * 20f);
					offset += (uint)(int)(entityY * 10f);
					// APROXIMACIÓN: gta-reversed escribe 9 * (offset % 10000 / 10000) con división entera (siempre 0, un error de
					// transcripción: daría un brillo de 0 a 9). Se usa 9 * (offset % 10000) / 10000: nueve tramos de 1111 ms
					// (subir, 2 prendidos, bajar, 5 apagados).
					var mode = (int)(9 * (offset % 10000) / 10000);
					var fade = (offset % 10000 - 1111 * mode) * FadeRate;
					switch ( mode )
					{
						case 0: timeFade = fade; break;
						case 1:
						case 2: timeFade = 1f; break;
						case 3: timeFade = 1f - fade; break;
						default: applyLight = false; break;
					}
					break;
				}
				// TrafficLight (7): el juego no hace nada en ProcessLightsForEntity (los semáforos los maneja CTrafficLights).
			}
		}

		if ( applyLight )
		{
			if ( light.CheckDirection() && directionDot < 0f )
			{
				applyLight = false;
				updateCoors = true;
			}
			else
			{
				var brightness = timeFade;
				if ( light.Blinking1() ) brightness = (1f - random.Next( 32 ) * 0.012f) * timeFade;
				if ( light.Blinking2() && ((frame + seed) & 3) != 0 ) brightness = 0f;
				if ( light.Blinking3() && ((frame + seed) & 0x3F) != 0 )
					brightness = ((frame + seed) & 0x3F) == 1 ? brightness * 0.5f : 0f;

				timeFade = spriteBrightness * brightness / 10f;
				s.R = (byte)Math.Min( 255f, light.Color.R * timeFade );
				s.G = (byte)Math.Min( 255f, light.Color.G * timeFade );
				s.B = (byte)Math.Min( 255f, light.Color.B * timeFade );
				s.Alpha = (byte)Math.Clamp( lightFade * 255f, 0f, 255f );
				s.On = true;
				s.TimeFade = timeFade;
				s.LightFade = lightFade;
				return s;
			}
		}

		s.OffVersion = !s.On && applyOn;
		s.UpdateCoords = !s.On && !s.OffVersion && updateCoors;
		s.TimeFade = timeFade;
		s.LightFade = lightFade;
		return s;
	}
}

/// <summary>Una corona registrada (<c>CRegisteredCorona</c>).</summary>
public sealed class Corona
{
	public uint Id;
	public byte R, G, B, A;
	public byte FadedIntensity;
	public RwV3 Position;
	public float Size, FarClip, NearClip, FadeSpeed;
	public string Texture;
	public bool CheckObstacles, OnlyFromBelow, OffScreen = true, JustCreated, RegisteredThisFrame;
	public bool Active => Id != 0;
}

/// <summary>
/// Port de <c>CCoronas</c> sin el dibujo: <c>RegisterCorona</c> (0x6FC580), <c>UpdateCoronaCoors</c> y
/// <c>CRegisteredCorona::Update</c> (0x6FABF0, el desvanecido y la línea de vista). 64 coronas como el juego. El dibujo
/// (<c>Render</c>) lo hace el mount con <see cref="Intensity"/>.
/// </summary>
public sealed class CoronaPool
{
	public const int MaxCoronas = 64;
	public Corona[] Coronas { get; } = new Corona[MaxCoronas];
	public int Count { get; private set; }
	/// <summary>Coronas descartadas por no haber hueco (las 64 ocupadas).</summary>
	public int Dropped { get; private set; }

	public CoronaPool()
	{
		for ( var i = 0; i < Coronas.Length; i++ ) Coronas[i] = new Corona();
	}

	Corona Find( uint id )
	{
		foreach ( var c in Coronas ) if ( c.Id == id ) return c;
		return null;
	}

	/// <summary><c>CCoronas::RegisterCorona</c> (0x6FC580). Id 0 no vale (es "libre").</summary>
	public void Register( uint id, byte r, byte g, byte b, byte intensity, RwV3 pos, float size, float range, string texture,
		bool checkObstacles, bool neonFade, float pullTowardsCam, bool fullBrightAtStart, float fadeSpeed, bool onlyFromBelow, RwV3 camPos )
	{
		var d = pos - camPos;
		if ( range * range < d.X * d.X + d.Y * d.Y ) return; // más allá de la distancia de la corona

		var alpha = intensity;
		if ( neonFade )
		{
			var dist = d.Length;
			if ( dist < 35f ) return;
			if ( dist < 50f ) alpha = (byte)(alpha * (byte)((dist - 35f) / 15f));
		}

		var c = Find( id );
		if ( c != null )
		{
			if ( c.A == 0 && alpha == 0 )
			{
				c.Id = 0;
				Count--;
				return;
			}
		}
		else
		{
			foreach ( var free in Coronas ) if ( free.Id == 0 ) { c = free; break; }
			if ( c == null ) { Dropped++; return; }
			c.FadedIntensity = (byte)(fullBrightAtStart ? 255 : 0);
			c.OffScreen = true;
			c.JustCreated = true;
			c.Id = id;
			Count++;
		}

		c.R = r; c.G = g; c.B = b; c.A = alpha;
		c.Position = pos;
		c.Size = size;
		c.RegisteredThisFrame = true;
		c.FarClip = range;
		c.NearClip = pullTowardsCam;
		c.Texture = texture;
		c.CheckObstacles = checkObstacles;
		c.FadeSpeed = fadeSpeed;
		c.OnlyFromBelow = onlyFromBelow;
	}

	/// <summary><c>CCoronas::UpdateCoronaCoors</c> (0x6FC4D0).</summary>
	public void UpdateCoords( uint id, RwV3 pos, float range, RwV3 camPos )
	{
		var d = pos - camPos;
		if ( range * range < d.X * d.X + d.Y * d.Y ) return;
		var c = Find( id );
		if ( c != null ) c.Position = pos;
	}

	/// <summary>
	/// <c>CCoronas::Update</c> + <c>CRegisteredCorona::Update</c> de cada corona. <paramref name="lineOfSightClear"/> =
	/// <c>CWorld::GetIsLineOfSightClear(corona, cámara)</c>; <paramref name="timeStep"/> en unidades de 20 ms.
	/// </summary>
	public void Update( float timeStep, RwV3 camPos, Func<RwV3, RwV3, bool> lineOfSightClear )
	{
		foreach ( var c in Coronas )
		{
			if ( c.Id == 0 ) continue;
			if ( !c.RegisteredThisFrame ) c.A = 0;

			var fadeStep = timeStep * c.FadeSpeed;
			if ( !c.CheckObstacles || lineOfSightClear( c.Position, camPos ) )
			{
				if ( c.OffScreen || (c.OnlyFromBelow && camPos.Z > c.Position.Z) )
					c.FadedIntensity = (byte)Math.Max( 0f, c.FadedIntensity - fadeStep );
				else
					c.FadedIntensity = (byte)StepTo( c.FadedIntensity, c.A, fadeStep );
			}
			else c.FadedIntensity = (byte)Math.Max( 0f, c.FadedIntensity - fadeStep );

			if ( c.FadedIntensity == 0 && !c.JustCreated )
			{
				c.Id = 0;
				Count--;
			}
			c.JustCreated = false;
			c.RegisteredThisFrame = false;
		}
	}

	static float StepTo( float value, float target, float step ) =>
		value < target ? Math.Min( value + step, target ) : Math.Max( value - step, target );

	/// <summary><c>CRegisteredCorona::CalculateIntensity</c>: plena hasta la mitad de la distancia, se apaga hacia ella.</summary>
	public static float Fade( float depth, float farClip )
	{
		var t = (farClip - depth) / (farClip - farClip / 2f);
		return Math.Clamp( t, 0f, 1f );
	}

	/// <summary>Intensidad (0–255) con que se dibuja la corona a una profundidad de vista.</summary>
	public static float Intensity( Corona c, float depth ) => c.FadedIntensity * Fade( depth, c.FarClip );
}
