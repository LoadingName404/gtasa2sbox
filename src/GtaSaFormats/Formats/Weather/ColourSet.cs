using GtaSa.Formats.Data;

namespace GtaSa.Formats.Weather;

/// <summary>
/// Conjunto de colores de una hora y un clima, o la mezcla de varios: port de <c>CColourSet</c> (gta-reversed
/// <c>Collision/ColourSet.cpp</c>, constructor 0x55F4B0 e <c>Interpolate</c> 0x55F870). Mismos tipos que el juego: los
/// colores de cielo, sol y nubes son <c>uint16</c> y se truncan en cada mezcla; ambiente, distancias y agua son
/// <c>float</c>. Los tamaños (<see cref="SunSize"/>, <see cref="SpriteSize"/>…) quedan × 10, como los guarda el timecyc.
/// </summary>
public sealed class ColourSet
{
	public float AmbientRed, AmbientGreen, AmbientBlue;
	public float AmbientRedObj, AmbientGreenObj, AmbientBlueObj;
	public float AmbientBeforeBrightnessRed, AmbientBeforeBrightnessGreen, AmbientBeforeBrightnessBlue;
	public ushort SkyTopRed, SkyTopGreen, SkyTopBlue;
	public ushort SkyBottomRed, SkyBottomGreen, SkyBottomBlue;
	public ushort SunCoreRed, SunCoreGreen, SunCoreBlue;
	public ushort SunCoronaRed, SunCoronaGreen, SunCoronaBlue;
	public float SunSize, SpriteSize, SpriteBrightness;
	public short ShadowStrength, LightShadowStrength, PoleShadowStrength;
	public float FarClip, FogStart;
	public float LightsOnGroundBrightness;
	public ushort LowCloudsRed, LowCloudsGreen, LowCloudsBlue;
	public ushort FluffyCloudsBottomRed, FluffyCloudsBottomGreen, FluffyCloudsBottomBlue;
	public float WaterRed, WaterGreen, WaterBlue, WaterAlpha;
	public float PostFx1Red, PostFx1Green, PostFx1Blue, PostFx1Alpha;
	public float PostFx2Red, PostFx2Green, PostFx2Blue, PostFx2Alpha;
	public float CloudAlpha;
	public int HighLightMinIntensity;
	public ushort WaterFogAlpha;
	/// <summary><c>m_nDirectionalMult / 100</c>: intensidad de la luz direccional.</summary>
	public float Illumination;
	public float LodDistMult;

	public ColourSet() { }

	/// <summary>
	/// <c>CColourSet(timeId, weatherId)</c>. <paramref name="defaultIllumination"/> se usa cuando el archivo no trae
	/// <c>DirectionalMult</c> (el <c>timecyc.dat</c> de PC; ver <see cref="TimeCycFile"/>).
	/// </summary>
	public ColourSet( TimeCycFile tc, int timeId, int weatherId, float defaultIllumination )
	{
		ref readonly var e = ref tc.Entries[timeId, weatherId];
		AmbientRed = e.AmbR; AmbientGreen = e.AmbG; AmbientBlue = e.AmbB;
		AmbientRedObj = e.AmbObjR; AmbientGreenObj = e.AmbObjG; AmbientBlueObj = e.AmbObjB;
		SkyTopRed = e.SkyTopR; SkyTopGreen = e.SkyTopG; SkyTopBlue = e.SkyTopB;
		SkyBottomRed = e.SkyBotR; SkyBottomGreen = e.SkyBotG; SkyBottomBlue = e.SkyBotB;
		SunCoreRed = e.SunCoreR; SunCoreGreen = e.SunCoreG; SunCoreBlue = e.SunCoreB;
		SunCoronaRed = e.SunCoronaR; SunCoronaGreen = e.SunCoronaG; SunCoronaBlue = e.SunCoronaB;
		SunSize = e.SunSize; SpriteSize = e.SpriteSize; SpriteBrightness = e.SpriteBrightness;
		ShadowStrength = e.ShadowStrength; LightShadowStrength = e.LightShadowStrength; PoleShadowStrength = e.PoleShadowStrength;
		FarClip = e.FarClip; FogStart = e.FogStart;
		LightsOnGroundBrightness = e.LightsOnGroundBrightness;
		LowCloudsRed = e.LowCloudsR; LowCloudsGreen = e.LowCloudsG; LowCloudsBlue = e.LowCloudsB;
		FluffyCloudsBottomRed = e.FluffyCloudsBottomR; FluffyCloudsBottomGreen = e.FluffyCloudsBottomG; FluffyCloudsBottomBlue = e.FluffyCloudsBottomB;
		WaterRed = e.WaterR; WaterGreen = e.WaterG; WaterBlue = e.WaterB; WaterAlpha = e.WaterA;
		PostFx1Red = e.PostFx1R; PostFx1Green = e.PostFx1G; PostFx1Blue = e.PostFx1B; PostFx1Alpha = e.PostFx1A;
		PostFx2Red = e.PostFx2R; PostFx2Green = e.PostFx2G; PostFx2Blue = e.PostFx2B; PostFx2Alpha = e.PostFx2A;
		CloudAlpha = e.CloudAlpha;
		HighLightMinIntensity = e.HighLightMinIntensity;
		WaterFogAlpha = e.WaterFogAlpha;
		LodDistMult = 1f;
		Illumination = e.HasDirectionalMult ? e.DirectionalMult / 100f : defaultIllumination;
	}

	static ushort U16( ushort a, float ma, ushort b, float mb ) => unchecked( (ushort)(int)(a * ma + b * mb) );

	/// <summary><c>CColourSet::Interpolate</c>: this = a·multA + b·multB (<paramref name="ignoreSky"/> deja cielo, sol y nubes).</summary>
	public void Interpolate( ColourSet a, ColourSet b, float multA, float multB, bool ignoreSky )
	{
		if ( !ignoreSky )
		{
			SkyTopRed = U16( a.SkyTopRed, multA, b.SkyTopRed, multB );
			SkyTopGreen = U16( a.SkyTopGreen, multA, b.SkyTopGreen, multB );
			SkyTopBlue = U16( a.SkyTopBlue, multA, b.SkyTopBlue, multB );
			SkyBottomRed = U16( a.SkyBottomRed, multA, b.SkyBottomRed, multB );
			SkyBottomGreen = U16( a.SkyBottomGreen, multA, b.SkyBottomGreen, multB );
			SkyBottomBlue = U16( a.SkyBottomBlue, multA, b.SkyBottomBlue, multB );
			SunCoreRed = U16( a.SunCoreRed, multA, b.SunCoreRed, multB );
			SunCoreGreen = U16( a.SunCoreGreen, multA, b.SunCoreGreen, multB );
			SunCoreBlue = U16( a.SunCoreBlue, multA, b.SunCoreBlue, multB );
			SunCoronaRed = U16( a.SunCoronaRed, multA, b.SunCoronaRed, multB );
			SunCoronaGreen = U16( a.SunCoronaGreen, multA, b.SunCoronaGreen, multB );
			SunCoronaBlue = U16( a.SunCoronaBlue, multA, b.SunCoronaBlue, multB );
			SunSize = multA * a.SunSize + multB * b.SunSize;
			LowCloudsRed = U16( a.LowCloudsRed, multA, b.LowCloudsRed, multB );
			LowCloudsGreen = U16( a.LowCloudsGreen, multA, b.LowCloudsGreen, multB );
			LowCloudsBlue = U16( a.LowCloudsBlue, multA, b.LowCloudsBlue, multB );
			FluffyCloudsBottomRed = U16( a.FluffyCloudsBottomRed, multA, b.FluffyCloudsBottomRed, multB );
			FluffyCloudsBottomGreen = U16( a.FluffyCloudsBottomGreen, multA, b.FluffyCloudsBottomGreen, multB );
			FluffyCloudsBottomBlue = U16( a.FluffyCloudsBottomBlue, multA, b.FluffyCloudsBottomBlue, multB );
		}
		AmbientRed = multA * a.AmbientRed + multB * b.AmbientRed;
		AmbientGreen = multA * a.AmbientGreen + multB * b.AmbientGreen;
		AmbientBlue = multA * a.AmbientBlue + multB * b.AmbientBlue;
		AmbientRedObj = multA * a.AmbientRedObj + multB * b.AmbientRedObj;
		AmbientGreenObj = multA * a.AmbientGreenObj + multB * b.AmbientGreenObj;
		AmbientBlueObj = multA * a.AmbientBlueObj + multB * b.AmbientBlueObj;
		SpriteSize = multA * a.SpriteSize + multB * b.SpriteSize;
		SpriteBrightness = multA * a.SpriteBrightness + multB * b.SpriteBrightness;
		ShadowStrength = unchecked( (short)(int)(a.ShadowStrength * multA + b.ShadowStrength * multB) );
		LightShadowStrength = unchecked( (short)(int)(a.LightShadowStrength * multA + b.LightShadowStrength * multB) );
		PoleShadowStrength = unchecked( (short)(int)(a.PoleShadowStrength * multA + b.PoleShadowStrength * multB) );
		FarClip = multA * a.FarClip + multB * b.FarClip;
		FogStart = multA * a.FogStart + multB * b.FogStart;
		PostFx1Red = multA * a.PostFx1Red + multB * b.PostFx1Red;
		PostFx1Green = multA * a.PostFx1Green + multB * b.PostFx1Green;
		PostFx1Blue = multA * a.PostFx1Blue + multB * b.PostFx1Blue;
		PostFx1Alpha = multA * a.PostFx1Alpha + multB * b.PostFx1Alpha;
		PostFx2Red = multA * a.PostFx2Red + multB * b.PostFx2Red;
		PostFx2Green = multA * a.PostFx2Green + multB * b.PostFx2Green;
		PostFx2Blue = multA * a.PostFx2Blue + multB * b.PostFx2Blue;
		PostFx2Alpha = multA * a.PostFx2Alpha + multB * b.PostFx2Alpha;
		LightsOnGroundBrightness = multA * a.LightsOnGroundBrightness + multB * b.LightsOnGroundBrightness;
		CloudAlpha = multA * a.CloudAlpha + multB * b.CloudAlpha;
		HighLightMinIntensity = unchecked( (ushort)(int)(a.HighLightMinIntensity * multA + b.HighLightMinIntensity * multB) );
		WaterFogAlpha = unchecked( (ushort)(int)(a.WaterFogAlpha * multA + b.WaterFogAlpha * multB) );
		Illumination = multA * a.Illumination + multB * b.Illumination;
		LodDistMult = multA * a.LodDistMult + multB * b.LodDistMult;
		WaterRed = multA * a.WaterRed + multB * b.WaterRed;
		WaterGreen = multA * a.WaterGreen + multB * b.WaterGreen;
		WaterBlue = multA * a.WaterBlue + multB * b.WaterBlue;
		WaterAlpha = multA * a.WaterAlpha + multB * b.WaterAlpha;
	}

	/// <summary>Copia exacta (la mezcla 1·s + 0·s no cambia ningún valor). Sin <c>MemberwiseClone</c>: lista blanca de s&amp;box.</summary>
	public void CopyFrom( ColourSet s )
	{
		Interpolate( s, s, 1f, 0f, false );
		AmbientBeforeBrightnessRed = s.AmbientBeforeBrightnessRed;
		AmbientBeforeBrightnessGreen = s.AmbientBeforeBrightnessGreen;
		AmbientBeforeBrightnessBlue = s.AmbientBeforeBrightnessBlue;
	}
}
