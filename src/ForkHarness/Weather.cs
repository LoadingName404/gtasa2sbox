using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Fork = Renderware;

/// <summary>
/// Tarea 03e: <c>timecyc-sim</c> de <c>GtaSaTool</c> (02g) con el port del fork (<c>RenderWare/Code/GTA/Game/Weather/</c>,
/// enlazado desde el clon) sobre el <c>TimeCycle</c> y las cajas <c>tcyc</c> que lee el fork. Misma salida que
/// <c>GtaSaTool timecyc-sim</c>, para compararlas línea a línea.
/// </summary>
public static partial class Program
{
	/// <summary>timecyc-sim [carpeta] [--clima N] [--pos x,y,z] [--cada minutos]: mismas opciones que <c>GtaSaTool timecyc-sim</c>.</summary>
	static int TimeCycSim( string[] a )
	{
		var p = (Opt( a, "--pos" ) ?? "2495,-1687,14").Split( ',' ).Select( x => float.Parse( x, CultureInfo.InvariantCulture ) ).ToArray();
		var cam = new Vector3( p[0], p[1], p[2] );
		var every = int.Parse( Opt( a, "--cada" ) ?? "60" );

		Fork.TimeCycle data;
		using ( var s = File.OpenRead( Path.Combine( Dir, "data/timecyc.dat" ) ) )
			data = Fork.TimeCycle.Read( s, Fork.GameVersion.SanAndreas );

		// Las cajas tcyc de los IPL de texto, en el orden del .dat (como GTAMount.TimeCycleBoxes).
		var dat = Fork.GameDat.Combine( ReadDat( "data/default.dat" ), ReadDat( "data/gta.dat" ) );
		var tc = new Fork.GameTimeCycle( data );
		foreach ( var path in dat.Paths( Fork.GameDatKind.Ipl ) )
		{
			var full = Path.Combine( Dir, path );
			if ( !File.Exists( full ) ) continue;
			using var s = File.OpenRead( full );
			tc.AddBoxes( Fork.MapSections.Read( s ).TimeCycleBoxes );
		}
		Console.WriteLine( $"cajas tcyc: {tc.Boxes.Count} (con farClip: {tc.Boxes.Count( b => b.FarClip != 0 )}, con LOD: {tc.Boxes.Count( b => b.LodDistMult != 32 )}, con colores extra: {tc.Boxes.Count( b => b.ExtraColor >= 0 )})" );

		var clock = new Fork.GameClock();
		var weather = new Fork.GameWeather();
		var sky = new Fork.GameSky();
		var rng = new Random( 1 );
		uint now = 0;
		clock.Initialise( 1000, now );
		weather.Init();
		weather.SetWeatherToAppropriateTypeNow( cam );
		if ( Opt( a, "--clima" ) is { } w ) weather.ForceWeatherNow( (Fork.WeatherType)int.Parse( w ) );
		clock.SetGameClock( 0, 0, 0, now );
		Console.WriteLine( $"región {weather.Region}, clima {weather.NewWeatherType}, cámara ({cam.x:0.####}, {cam.y:0.####}, {cam.z:0.####})" );
		Console.WriteLine( "hora  viejo→nuevo                    interp cieloArriba  cieloAbajo   grisAbajo    amb         ambObj      lejos niebla sol(z)  luna        estr nubesBajas  arco lod  ilum" );

		int lastPrinted = -1;
		for ( uint frame = 0; frame < 24 * 60 * 50 + 1; frame++ )
		{
			now += 20;
			clock.Update( now );
			weather.Update( clock, cam, now, 1f, frame, tc.VectorToSun.z, rng );
			tc.Update( clock, weather, cam, 0f, sky.LightsMult, 1f );
			sky.UpdateCoronas( tc.VectorToSun, 1f, true, true, false );
			sky.Update( clock, weather, tc, tc.VectorToSun, cam.z, now, rng );
			var m = clock.Hours * 60 + clock.Minutes;
			if ( m % every != 0 || m == lastPrinted ) continue;
			lastPrinted = m;
			var c = tc.CurrentColours;
			string Rgb( float r, float g, float b ) => $"{r,3:0},{g,3:0},{b,3:0}";
			Console.WriteLine( $"{clock.Hours:00}:{clock.Minutes:00} {weather.OldWeatherType + "→" + weather.NewWeatherType,-32} {weather.InterpolationValue,5:0.00} " +
				$"{Rgb( sky.SkyTopR, sky.SkyTopG, sky.SkyTopB )} {Rgb( sky.SkyBottomR, sky.SkyBottomG, sky.SkyBottomB )} {Rgb( sky.BelowHorizonR, sky.BelowHorizonG, sky.BelowHorizonB )} " +
				$"{c.AmbientRed,3:0.00},{c.AmbientGreen:0.00},{c.AmbientBlue:0.00} {c.AmbientRedObj,3:0.00},{c.AmbientGreenObj:0.00},{c.AmbientBlueObj:0.00} " +
				$"{c.FarClip,5:0} {c.FogStart,6:0} {tc.VectorToSun.z,6:0.00}  {Rgb( sky.MoonR, sky.MoonG, sky.MoonB )} {sky.StarColour.Max(),4:0} {Rgb( sky.LowCloudsR, sky.LowCloudsG, sky.LowCloudsB )} {sky.Rainbow,4:0.00} {c.LodDistMult,4:0.00} {c.Illumination,4:0.00}" );
		}
		return 0;
	}

	static Fork.GameDat ReadDat( string path )
	{
		var full = Path.Combine( Dir, path );
		if ( !File.Exists( full ) ) return null;
		using var s = File.OpenRead( full );
		return Fork.GameDat.Read( s );
	}
}
