using System;
using System.Collections.Generic;

namespace GtaSa.Formats.Dff;

/// <summary>Tipos de 2DFX (gta-reversed <c>e2dEffectType</c>).</summary>
public enum Dff2dEffectType
{
	Light = 0,
	Particle = 1,
	Unknown2 = 2,
	PedAttractor = 3,
	SunGlare = 4,
	Interior = 5,
	EnEx = 6,
	RoadSign = 7,
	TriggerPoint = 8,
	CoverPoint = 9,
	Escalator = 10,
}

/// <summary>
/// Una entrada del plugin 2DFX (0x0253F2F8, en la geometría): posición (metros, espacio del modelo), tipo, tamaño y
/// datos. Se guardan los datos crudos y, para los tipos conocidos, la versión decodificada según los
/// <c>t2dEffect*StreamData</c> de gta-reversed (<c>Plugins/TwoDEffectPlugin/2dEffectStream.h</c>). Lo usa la 02i.
/// </summary>
public sealed class Dff2dEffect
{
	public RwV3 Position { get; internal set; }
	public Dff2dEffectType Type { get; internal set; }
	public byte[] Data { get; internal set; }

	public Dff2dLight Light { get; internal set; }
	/// <summary>Partícula: nombre del efecto (char[24]).</summary>
	public string ParticleName { get; internal set; }
	public Dff2dEnEx EnEx { get; internal set; }
	public Dff2dRoadSign RoadSign { get; internal set; }
	public Dff2dPedAttractor PedAttractor { get; internal set; }
	public Dff2dEscalator Escalator { get; internal set; }
	/// <summary>Punto de cobertura: dirección (x, y) y uso.</summary>
	public RwV2 CoverDirection { get; internal set; }
	public int CoverUsage { get; internal set; }
	/// <summary>Trigger point (rueda de tragamonedas): id.</summary>
	public int TriggerId { get; internal set; }

	/// <summary>
	/// Lee el plugin: <c>u32 n</c> y n × (<c>RwV3d pos, u32 tipo, u32 tamaño, datos</c>). Los tamaños que no coinciden con
	/// el struct del juego se guardan solo crudos (el juego los salta).
	/// </summary>
	internal static List<Dff2dEffect> ReadAll( byte[] data, int body, int end )
	{
		var list = new List<Dff2dEffect>();
		var r = new RwReader( data, body, end );
		var n = r.U32();
		for ( uint i = 0; i < n; i++ )
		{
			var fx = new Dff2dEffect { Position = r.V3(), Type = (Dff2dEffectType)r.U32() };
			var size = (int)r.U32();
			fx.Data = r.Bytes( size );
			fx.Decode();
			list.Add( fx );
		}
		return list;
	}

	void Decode()
	{
		var r = new RwReader( Data, 0, Data.Length );
		switch ( Type )
		{
			case Dff2dEffectType.Light when Data.Length == 76 || Data.Length == 80:
				Light = new Dff2dLight
				{
					Color = r.Rgba(), CoronaFarClip = r.F32(), PointLightRange = r.F32(), CoronaSize = r.F32(), ShadowSize = r.F32(),
					CoronaFlashType = r.U8(), CoronaEnableReflection = r.U8() != 0, CoronaFlareType = r.U8(), ShadowColorMultiplier = r.U8(),
					Flags1 = r.U8(), CoronaTexture = r.FixedString( 24 ), ShadowTexture = r.FixedString( 24 ), ShadowZDistance = r.U8(), Flags2 = r.U8(),
				};
				// Las luces de 76 B no traen dirección; el juego pone (0, 0, 100) (gta-reversed 2dEffect.cpp).
				if ( Data.Length == 80 ) { Light.OffsetX = (sbyte)r.U8(); Light.OffsetY = (sbyte)r.U8(); Light.OffsetZ = (sbyte)r.U8(); }
				else Light.OffsetZ = 100;
				break;
			case Dff2dEffectType.Particle when Data.Length == 24:
				ParticleName = r.FixedString( 24 );
				break;
			case Dff2dEffectType.EnEx when Data.Length == 40 || Data.Length == 44:
				EnEx = new Dff2dEnEx
				{
					EnterAngle = r.F32(), RadiusX = r.F32(), RadiusY = r.F32(), ExitPosition = r.V3(), ExitAngle = r.F32(),
					InteriorId = r.I16(), Flags1 = r.U8(), SkyColor = r.U8(), InteriorName = r.FixedString( 8 ),
				};
				if ( Data.Length == 44 ) { EnEx.TimeOn = r.U8(); EnEx.TimeOff = r.U8(); EnEx.Flags2 = r.U8(); }
				else { EnEx.TimeOn = 0; EnEx.TimeOff = 24; }
				break;
			case Dff2dEffectType.RoadSign when Data.Length == 88:
				RoadSign = new Dff2dRoadSign { SizeX = r.F32(), SizeY = r.F32(), Rotation = r.V3(), Flags = r.U16() };
				// El texto va justo tras los flags (offset 22); los 2 B de relleno del struct están al final (88 = 22 + 64 + 2).
				for ( var l = 0; l < 4; l++ ) RoadSign.Lines[l] = r.FixedString( 16 );
				break;
			case Dff2dEffectType.PedAttractor when Data.Length == 56:
				PedAttractor = new Dff2dPedAttractor
				{
					AttractorType = r.I32(), QueueDirection = r.V3(), UseDirection = r.V3(), ForwardDirection = r.V3(),
					ScriptName = r.FixedString( 8 ), PedExistingProbability = r.I32(), Unknown1 = r.U8(),
				};
				r.U8();
				PedAttractor.Flags = r.U8();
				break;
			case Dff2dEffectType.Escalator when Data.Length == 40:
				Escalator = new Dff2dEscalator { Bottom = r.V3(), Top = r.V3(), End = r.V3(), GoesUp = r.U8() != 0 };
				break;
			case Dff2dEffectType.CoverPoint when Data.Length == 12:
				CoverDirection = r.V2();
				CoverUsage = r.I32();
				break;
			case Dff2dEffectType.TriggerPoint when Data.Length == 4:
				TriggerId = r.I32();
				break;
		}
	}
}

/// <summary>Luz 2DFX (<c>t2dEffectLightStreamData</c>, 80 B o 76 sin la dirección).</summary>
public sealed class Dff2dLight
{
	public RwRgba Color { get; internal set; }
	public float CoronaFarClip { get; internal set; }
	public float PointLightRange { get; internal set; }
	public float CoronaSize { get; internal set; }
	public float ShadowSize { get; internal set; }
	/// <summary><c>e2dCoronaFlashType</c>.</summary>
	public byte CoronaFlashType { get; internal set; }
	public bool CoronaEnableReflection { get; internal set; }
	public byte CoronaFlareType { get; internal set; }
	public byte ShadowColorMultiplier { get; internal set; }
	public byte Flags1 { get; internal set; }
	public string CoronaTexture { get; internal set; }
	public string ShadowTexture { get; internal set; }
	public byte ShadowZDistance { get; internal set; }
	public byte Flags2 { get; internal set; }
	public int OffsetX { get; internal set; }
	public int OffsetY { get; internal set; }
	public int OffsetZ { get; internal set; }
	/// <summary>Como el juego: <c>(Flags2 &lt;&lt; 8) | Flags1</c>.</summary>
	public int Flags => (Flags2 << 8) | Flags1;
}

/// <summary>Entrada/salida de interior (<c>t2dEffectEnExStreamData</c>, 44 B o 40 sin horas).</summary>
public sealed class Dff2dEnEx
{
	public float EnterAngle { get; internal set; }
	public float RadiusX { get; internal set; }
	public float RadiusY { get; internal set; }
	public RwV3 ExitPosition { get; internal set; }
	public float ExitAngle { get; internal set; }
	public short InteriorId { get; internal set; }
	public byte Flags1 { get; internal set; }
	public byte SkyColor { get; internal set; }
	public string InteriorName { get; internal set; }
	public byte TimeOn { get; internal set; }
	public byte TimeOff { get; internal set; }
	public byte Flags2 { get; internal set; }
}

/// <summary>Cartel de ruta (<c>t2dEffectRoadsignStreamData</c>, 88 B).</summary>
public sealed class Dff2dRoadSign
{
	public float SizeX { get; internal set; }
	public float SizeY { get; internal set; }
	public RwV3 Rotation { get; internal set; }
	/// <summary><c>CRoadsignAttrFlags</c>: líneas, símbolos por línea, color.</summary>
	public ushort Flags { get; internal set; }
	public string[] Lines { get; } = new string[4];
}

/// <summary>Atractor de peatones (<c>t2dEffectPedAttractorStreamData</c>, 56 B).</summary>
public sealed class Dff2dPedAttractor
{
	public int AttractorType { get; internal set; }
	public RwV3 QueueDirection { get; internal set; }
	public RwV3 UseDirection { get; internal set; }
	public RwV3 ForwardDirection { get; internal set; }
	public string ScriptName { get; internal set; }
	public int PedExistingProbability { get; internal set; }
	public byte Unknown1 { get; internal set; }
	public byte Flags { get; internal set; }
}

/// <summary>Escalera mecánica (<c>t2dEffectEscalatorStreamData</c>, 40 B).</summary>
public sealed class Dff2dEscalator
{
	public RwV3 Bottom { get; internal set; }
	public RwV3 Top { get; internal set; }
	public RwV3 End { get; internal set; }
	public bool GoesUp { get; internal set; }
}
