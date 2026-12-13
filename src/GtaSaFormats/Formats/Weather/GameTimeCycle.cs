using System;
using System.Collections.Generic;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.Weather;

/// <summary>Caja <c>tcyc</c> de un IPL (<c>CTimeCycleBox</c>): cambia colores, distancia y LOD dentro de una zona.</summary>
public sealed class TimeCycleBox
{
	public RwV3 Min, Max;
	public short FarClip;
	public int ExtraColor;
	/// <summary>Intensidad del IPL / 100.</summary>
	public float Strength;
	public float Falloff;
	/// <summary><c>(uint8)(min(lodDistMult, 4) · 32)</c>; 32 = sin cambio.</summary>
	public byte LodDistMult;
	public float Width => Max.X - Min.X;
}

/// <summary>
/// Ciclo de colores: port de <c>CTimeCycle</c> (gta-reversed <c>TimeCycle.cpp</c>; <c>CalcColoursForPoint</c> 0x5603D0).
/// Mezcla las 8 horas del <c>timecyc.dat</c> entre el clima viejo y el nuevo, aplica las cajas <c>tcyc</c> de los IPL y
/// calcula la dirección al sol (<see cref="VectorToSun"/>), el gris bajo el horizonte y la reducción de niebla.
/// Las coordenadas son del juego (metros, Z arriba).
/// </summary>
public sealed class GameTimeCycle
{
	/// <summary><c>TimeSamples</c> (0x8CDECC).</summary>
	static readonly int[] TimeSamples = TimeCycFile.HourSamples;
	/// <summary><c>GreyValuesDuringDay</c> (0x8CDED8): gris del cielo bajo el horizonte por hora.</summary>
	static readonly int[] GreyValuesDuringDay = { 30, 30, 30, 50, 60, 60, 50, 35 };

	public readonly TimeCycFile Data;
	public readonly List<TimeCycleBox> Boxes = new List<TimeCycleBox>();

	/// <summary>
	/// Iluminación de la direccional cuando el archivo no trae <c>DirectionalMult</c>. APROXIMACIÓN: el ejecutable de PC
	/// lee esa columna con el mismo <c>sscanf</c>, pero el <c>timecyc.dat</c> de PC no la tiene y el valor sale de la pila
	/// sin inicializar; se usa 1,0 (el valor de 180 de las 184 filas de <c>timecycp.dat</c>).
	/// </summary>
	public float DefaultIllumination = 1f;

	/// <summary><c>CTimeCycle::m_CurrentColours</c>: el resultado del cuadro.</summary>
	public readonly ColourSet CurrentColours = new ColourSet();
	/// <summary><c>GetVectorToSun()</c>: dirección normalizada hacia el sol (o la luna: es la misma), ejes del juego.</summary>
	public RwV3 VectorToSun = new RwV3( 0, 0, 1 );
	/// <summary><c>m_BelowHorizonGrey</c>.</summary>
	public byte BelowHorizonGreyRed, BelowHorizonGreyGreen, BelowHorizonGreyBlue;
	/// <summary><c>m_FogReduction</c> (0–64): sube mirando hacia abajo (<c>forward.z &lt; -0,9</c>).</summary>
	public int FogReduction;

	/// <summary>Colores extra (interiores, <c>StartExtraColour</c>). Hoy sin uso: no hay interiores.</summary>
	public bool ExtraColourOn;
	public int ExtraColour;
	public int ExtraColourWeatherType = (int)WeatherType.ExtraColours1;
	public float ExtraColourInter;

	public GameTimeCycle( TimeCycFile data )
	{
		Data = data ?? throw new ArgumentNullException( nameof( data ) );
	}

	/// <summary><c>CTimeCycle::StartExtraColour</c> (0x55FEC0): <paramref name="color"/> = (tipo de clima extra − 21) · 8 + hora.
	/// Con <paramref name="fadeIn"/> (<c>bNoExtraColorInterior</c>) sube en 2 s; sin él se aplica ya (lo que hace el juego al cruzar un ENEX).</summary>
	public void StartExtraColour( int color, bool fadeIn )
	{
		var hours = Data.Entries.GetLength( 0 );
		ExtraColourWeatherType = color / hours + (int)WeatherType.ExtraColours1;
		ExtraColour = color % hours;
		ExtraColourOn = true;
		ExtraColourInter = fadeIn ? 0f : 1f;
	}

	/// <summary><c>CTimeCycle::StopExtraColour</c> (0x55FF20).</summary>
	public void StopExtraColour( bool fadeOut )
	{
		ExtraColourOn = false;
		if ( !fadeOut ) ExtraColourInter = 0f;
	}

	/// <summary><c>CTimeCycle::AddOne</c> (0x55FF40).</summary>
	public void AddOne( RwV3 min, RwV3 max, int farClip, int extraColor, float strength, float falloff, float lodDistMult )
	{
		Boxes.Add( new TimeCycleBox
		{
			Min = min,
			Max = max,
			FarClip = unchecked( (short)farClip ),
			ExtraColor = extraColor,
			Strength = strength / 100f,
			Falloff = falloff,
			LodDistMult = unchecked( (byte)(int)(MathF.Min( lodDistMult, 4f ) * 32f) ),
		} );
	}

	/// <summary>Las cajas <c>tcyc</c> de un IPL de texto (<c>CFileLoader::LoadTimeCyclesModifier</c>).</summary>
	public void AddBoxes( IplFile ipl )
	{
		foreach ( var t in ipl.TimeCycleMods )
			AddOne( t.Min, t.Max, t.FarClip, t.ExtraColor, t.ExtraColorIntensity, t.FalloffDist, t.LodDistMult );
	}

	/// <summary>
	/// Cajas <c>tcyc</c> de los IPL de texto de <paramref name="dat"/> (<c>default.dat</c> + <c>gta.dat</c>), en el orden
	/// del juego. <paramref name="readFile"/> devuelve el archivo por ruta normalizada o null si no está. Devuelve cuántas.
	/// </summary>
	public int AddBoxesFromDat( GtaDat dat, Func<string, byte[]> readFile )
	{
		var before = Boxes.Count;
		foreach ( var path in dat.Paths( DatKind.Ipl ) )
		{
			var data = readFile( path );
			if ( data == null || IplFile.IsBinaryIpl( data ) ) continue;
			AddBoxes( IplFile.Parse( data, path ) );
		}
		return Boxes.Count - before;
	}

	ColourSet Set( int time, int weather ) => new ColourSet( Data, time, weather, DefaultIllumination );

	/// <summary><c>CTimeCycle::FindTimeCycleBox</c> (0x55FFD0).</summary>
	TimeCycleBox FindBox( RwV3 pos, out float interpolation, bool isLod, bool isFarClip, TimeCycleBox ignored )
	{
		TimeCycleBox curr = null;
		interpolation = 0f;
		foreach ( var v in Boxes )
		{
			if ( isLod && v.LodDistMult == 32 ) continue;
			if ( isFarClip && v.FarClip == 0 ) continue;
			if ( ReferenceEquals( v, ignored ) ) continue;
			if ( v.Min.X - v.Falloff > pos.X || v.Max.X + v.Falloff < pos.X ) continue;
			if ( v.Min.Y - v.Falloff > pos.Y || v.Max.Y + v.Falloff < pos.Y ) continue;
			var fz = v.Falloff / 3f;
			if ( v.Min.Z - fz > pos.Z || v.Max.Z + fz < pos.Z ) continue;

			// CBox::GetShortestVectorDistToPt, con la Z × 3.
			float dx = Axis( pos.X, v.Min.X, v.Max.X ), dy = Axis( pos.Y, v.Min.Y, v.Max.Y ), dz = Axis( pos.Z, v.Min.Z, v.Max.Z ) * 3f;
			var dist = MathF.Sqrt( dx * dx + dy * dy + dz * dz );
			if ( dist > 0f )
			{
				var t = 1f - dist / v.Falloff;
				if ( t > interpolation ) { curr = v; interpolation = t; }
			}
			else { curr = v; interpolation = 1f; }
		}
		return curr;
	}

	static float Axis( float p, float min, float max ) => p < min ? min - p : (p > max ? p - max : 0f);

	static ushort LerpU16( ushort a, float b, float t ) => unchecked( (ushort)(int)(a + (b - a) * t) );

	/// <summary>
	/// <c>CTimeCycle::Update</c> = <c>CalcColoursForPoint(cámara, &amp;m_CurrentColours)</c>. <paramref name="lightsMult"/>
	/// = <c>CCoronas::LightsMult</c>; <paramref name="cameraForwardZ"/> = componente Z del frente de la cámara;
	/// <paramref name="timeStep"/> = <c>CTimer::ms_fTimeStep</c>.
	/// </summary>
	public void Update( GameClock clock, GameWeather weather, RwV3 camPos, float cameraForwardZ, float lightsMult, float timeStep )
		=> CalcColoursForPoint( camPos, CurrentColours, clock, weather, camPos, cameraForwardZ, lightsMult, timeStep, true );

	/// <summary><c>CTimeCycle::FindFarClipForCoors</c>: distancia lejana en un punto sin colores extra ni efectos de estado.</summary>
	public float FindFarClipForCoors( RwV3 pos, GameClock clock, GameWeather weather, float lightsMult )
	{
		var set = new ColourSet();
		bool on = ExtraColourOn; float inter = ExtraColourInter;
		ExtraColourOn = false; ExtraColourInter = 0f;
		CalcColoursForPoint( pos, set, clock, weather, pos, 0f, lightsMult, 0f, false );
		ExtraColourOn = on; ExtraColourInter = inter;
		return set.FarClip;
	}

	void CalcColoursForPoint( RwV3 point, ColourSet set, GameClock clock, GameWeather weather, RwV3 camPos, float cameraForwardZ,
		float lightsMult, float timeStep, bool updateState )
	{
		var lodBoxA = FindBox( point, out var lodBoxAT, true, false, null );
		var farBoxA = FindBox( point, out var farBoxAT, false, true, null );
		TimeCycleBox farBoxB = null;
		float farBoxBT = 0f;
		if ( farBoxA != null )
		{
			farBoxB = FindBox( point, out farBoxBT, false, true, farBoxA );
			if ( farBoxB != null && farBoxB.Width > farBoxA.Width )
			{
				(farBoxA, farBoxB) = (farBoxB, farBoxA);
				(farBoxAT, farBoxBT) = (farBoxBT, farBoxAT);
			}
		}
		var weatherBox = FindBox( point, out var weatherBoxT, false, false, null );

		var hours = MathF.Min( 23.999f, clock.HoursToday );
		var curr = 0;
		while ( hours >= TimeSamples[curr + 1] ) curr++;
		var next = (curr + 1) % TimeCycFile.Hours;
		var timeT = (hours - TimeSamples[curr]) / (TimeSamples[curr + 1] - TimeSamples[curr]);
		var invTimeT = 1f - timeT;
		var t = weather.InterpolationValue;

		int boxHour = 0, boxWeather = -1;
		if ( weatherBox != null )
		{
			boxHour = weatherBox.ExtraColor % 8;
			boxWeather = weatherBox.ExtraColor >= 8 ? (int)WeatherType.ExtraColours2 : (int)WeatherType.ExtraColours1;
		}

		var f = Math.Clamp( (camPos.Z - 20f) / 200f, 0f, 1f );
		{
			int oldW = (int)weather.OldWeatherType, newW = (int)weather.NewWeatherType;
			ColourSet currentOld = Set( curr, oldW ), nextOld = Set( next, oldW );
			ColourSet currentNew = Set( curr, newW ), nextNew = Set( next, newW );
			// El esmog de LA se mezcla con su clima limpio según la altura de la cámara.
			void Smog( int w, ColourSet c, ColourSet n )
			{
				int clean = w == (int)WeatherType.ExtraSunnySmogLA ? (int)WeatherType.ExtraSunnyLA : w == (int)WeatherType.SunnySmogLA ? (int)WeatherType.SunnyLA : -1;
				if ( clean < 0 ) return;
				c.Interpolate( c, Set( curr, clean ), 1f - f, f, false );
				n.Interpolate( n, Set( next, clean ), 1f - f, f, false );
			}
			Smog( oldW, currentOld, nextOld );
			Smog( newW, currentNew, nextNew );

			ColourSet a = new ColourSet(), b = new ColourSet();
			a.Interpolate( currentOld, nextOld, invTimeT, timeT, false );
			b.Interpolate( currentNew, nextNew, invTimeT, timeT, false );
			set.Interpolate( a, b, 1f - t, t, false );
		}

		// 0x5608E0: el cielo se aclara cuando el sol deslumbra (LightsMult < 1).
		{
			var lightMult = (1f / lightsMult + 3f) * 0.25f;
			ushort Sky( ushort c ) => (ushort)Math.Min( unchecked( (ushort)(int)(c * lightMult) ), (ushort)255 );
			set.SkyTopRed = Sky( set.SkyTopRed ); set.SkyTopGreen = Sky( set.SkyTopGreen ); set.SkyTopBlue = Sky( set.SkyTopBlue );
			set.SkyBottomRed = Sky( set.SkyBottomRed ); set.SkyBottomGreen = Sky( set.SkyBottomGreen ); set.SkyBottomBlue = Sky( set.SkyBottomBlue );
		}

		if ( FogReduction != 0 ) set.FarClip = MathF.Max( set.FarClip, FogReduction * 10.15625f );

		// 0x560A67
		if ( updateState )
		{
			var sunAngle = clock.MinutesToday * MathF.PI / 720f;
			var v = new RwV3( 0.7f + MathF.Sin( sunAngle ), -0.7f, 0.2f - MathF.Cos( sunAngle ) );
			VectorToSun = v * (1f / v.Length);
		}

		// 0x560AAE: caja de colores extra.
		if ( weatherBox != null && weatherBox.ExtraColor >= 0 )
		{
			var boxf = weatherBoxT * weatherBox.Strength;
			var invboxf = 1f - boxf;
			ref readonly var e = ref Data.Entries[boxHour, boxWeather];
			set.SkyTopRed = LerpU16( set.SkyTopRed, e.SkyTopR, boxf );
			set.SkyTopGreen = LerpU16( set.SkyTopGreen, e.SkyTopG, boxf );
			set.SkyTopBlue = LerpU16( set.SkyTopBlue, e.SkyTopB, boxf );
			if ( e.SkyBotR != 255 )
			{
				set.SkyBottomRed = LerpU16( set.SkyBottomRed, e.SkyBotR, boxf );
				set.SkyBottomGreen = LerpU16( set.SkyBottomGreen, e.SkyBotG, boxf );
				set.SkyBottomBlue = LerpU16( set.SkyBottomBlue, e.SkyBotB, boxf );
			}
			if ( e.WaterR != 255 )
			{
				set.WaterRed += (e.WaterR - set.WaterRed) * boxf;
				set.WaterGreen += (e.WaterG - set.WaterGreen) * boxf;
				set.WaterBlue += (e.WaterB - set.WaterBlue) * boxf;
				set.WaterAlpha += (e.WaterA - set.WaterAlpha) * boxf;
			}
			if ( e.AmbR != 255 )
			{
				set.AmbientRed += (e.AmbR - set.AmbientRed) * boxf;
				set.AmbientGreen += (e.AmbG - set.AmbientGreen) * boxf;
				set.AmbientBlue += (e.AmbB - set.AmbientBlue) * boxf;
			}
			if ( e.AmbObjR != 255 )
			{
				set.AmbientRedObj += (e.AmbObjR - set.AmbientRedObj) * boxf;
				set.AmbientGreenObj += (e.AmbObjG - set.AmbientGreenObj) * boxf;
				set.AmbientBlueObj += (e.AmbObjB - set.AmbientBlueObj) * boxf;
			}
			if ( e.FarClip != -1 && e.FarClip < set.FarClip )
				set.FarClip = set.FarClip * invboxf + e.FarClip * boxf;
			if ( e.FogStart != -1 )
				set.FogStart += (e.FogStart - set.FogStart) * boxf;
			if ( e.PostFx1R != 255 )
			{
				set.PostFx1Red += (e.PostFx1R - set.PostFx1Red) * boxf;
				set.PostFx1Green += (e.PostFx1G - set.PostFx1Green) * boxf;
				set.PostFx1Blue += (e.PostFx1B - set.PostFx1Blue) * boxf;
				set.PostFx1Alpha += (e.PostFx1A - set.PostFx1Alpha) * boxf;
			}
			if ( e.PostFx2R != 255 )
			{
				set.PostFx2Red += (e.PostFx2R - set.PostFx2Red) * boxf;
				set.PostFx2Green += (e.PostFx2G - set.PostFx2Green) * boxf;
				set.PostFx2Blue += (e.PostFx2B - set.PostFx2Blue) * boxf;
				set.PostFx2Alpha += (e.PostFx2A - set.PostFx2Alpha) * boxf;
			}
		}

		if ( lodBoxA != null ) set.LodDistMult += (lodBoxA.LodDistMult / 32f - set.LodDistMult) * lodBoxAT;
		if ( farBoxA != null ) set.FarClip += (MathF.Min( set.FarClip, farBoxA.FarClip ) - set.FarClip) * farBoxAT;
		if ( farBoxB != null ) set.FarClip += (MathF.Min( set.FarClip, farBoxB.FarClip ) - set.FarClip) * farBoxBT;

		if ( updateState )
		{
			var inc = timeStep / 120f;
			ExtraColourInter = Math.Clamp( ExtraColourInter + (ExtraColourOn ? inc : -inc ), 0f, 1f );
		}
		if ( ExtraColourInter > 0f )
		{
			var extra = Set( ExtraColour, ExtraColourWeatherType );
			ref readonly var e = ref Data.Entries[ExtraColour, ExtraColourWeatherType];
			var ignoreSky = e.SkyTopR == 0 && e.SkyTopG == 0 && e.SkyTopB == 0; // ShouldIgnoreSky
			set.Interpolate( set, extra, 1f - ExtraColourInter, ExtraColourInter, ignoreSky );
		}

		if ( weather.UnderWaterness > 0f )
		{
			var tmp = new ColourSet();
			tmp.Interpolate( Set( curr, (int)WeatherType.Underwater ), Set( next, (int)WeatherType.Underwater ), invTimeT, timeT, false );
			set.Interpolate( set, tmp, 1f - weather.UnderWaterness, weather.UnderWaterness, false );
		}
		// InTunnelness (TunnelWeather): pendiente, CWeather::InTunnelness siempre es 0 sin cull zones.

		set.AmbientRed /= 255f; set.AmbientGreen /= 255f; set.AmbientBlue /= 255f;
		set.AmbientRedObj /= 255f; set.AmbientGreenObj /= 255f; set.AmbientBlueObj /= 255f;

		if ( updateState )
		{
			// Sin cull zones ni cinemáticas: solo cuenta mirar hacia abajo.
			FogReduction = cameraForwardZ < -0.9f ? Math.Min( FogReduction + 1, 64 ) : Math.Max( FogReduction - 1, 0 );
		}

		if ( camPos.Z > 200f && set.FarClip > 1000f )
			set.FarClip = camPos.Z <= 500f ? set.FarClip + (1000f - set.FarClip) * ((camPos.Z - 200f) / 300f) : 1000f;

		if ( updateState )
		{
			var horizon = GreyValuesDuringDay[curr] + (GreyValuesDuringDay[next] - GreyValuesDuringDay[curr]) * timeT;
			var uw = weather.UnderWaterness;
			BelowHorizonGreyRed = unchecked( (byte)(int)(horizon + (set.SkyBottomRed - horizon) * uw) );
			BelowHorizonGreyGreen = unchecked( (byte)(int)(horizon + (set.SkyBottomGreen - horizon) * uw) );
			BelowHorizonGreyBlue = unchecked( (byte)(int)(horizon + (set.SkyBottomBlue - horizon) * uw) );
		}

		set.AmbientBeforeBrightnessRed = set.AmbientRed;
		set.AmbientBeforeBrightnessGreen = set.AmbientGreen;
		set.AmbientBeforeBrightnessBlue = set.AmbientBlue;
		// Brillo del menú (m_PrefsBrightness): con el valor por defecto (256) el juego no cambia el ambiente; no se porta.

		// LOD más lejano fuera de los límites del mundo (±3000).
		f = 0f;
		if ( point.X < -3000f ) f = -(point.X + 3000f); else if ( point.X > 3000f ) f = point.X - 3000f;
		if ( point.Y < -3000f ) f += -(point.Y + 3000f); else if ( point.Y > 3000f ) f += point.Y - 3000f;
		if ( f >= 1000f ) set.LodDistMult *= 2f;
		else if ( f > 0f ) set.LodDistMult *= f / 1000f + 1f;
	}
}
