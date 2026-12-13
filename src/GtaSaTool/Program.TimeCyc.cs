using System.Globalization;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Weather;

/// <summary>
/// timecyc-dump (tarea 02g): lee <c>data/timecyc.dat</c> (o <c>timecycp.dat</c>) con el lector de la biblioteca y
/// muestra los avisos, un resumen por clima y, con <c>--tsv</c>, los 52 valores que dejó el <c>sscanf</c> en cada fila
/// (los compara <c>_scripts/timecyc_validate.py</c> contra el <c>sscanf</c> real de la CRT).
/// </summary>
static class TimeCycCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	/// <summary>timecyc-dump [carpeta del juego] [--archivo timecycp.dat] [--tsv extracted/..] [--fila clima,hora]</summary>
	public static int Dump( string[] a )
	{
		string Opt( string name ) { var i = Array.IndexOf( a, name ); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
		var opts = new HashSet<string> { Opt( "--archivo" ), Opt( "--tsv" ), Opt( "--fila" ) };
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) && !opts.Contains( x ) ) ?? DefaultGameDir;
		var name = Opt( "--archivo" ) ?? "timecyc.dat";
		var tsv = Opt( "--tsv" );
		if ( tsv != null && !Path.GetFullPath( tsv ).Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
		{
			Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." );
			return 1;
		}

		var path = Path.Combine( dir, "data", name );
		var tc = TimeCycFile.Parse( File.ReadAllBytes( path ) );
		Console.WriteLine( $"{path}: {TimeCycFile.Weathers} climas × {TimeCycFile.Hours} horas" );
		foreach ( var w in tc.Warnings ) Console.WriteLine( $"  aviso: {w}" );

		var withDirMult = 0;
		foreach ( var e in tc.Entries ) if ( e.HasDirectionalMult ) withDirMult++;
		Console.WriteLine( $"  filas con DirectionalMult: {withDirMult}/{tc.Entries.Length}" );

		Console.WriteLine( $"  {"clima",-22} {"hora",4} {"amb",-11} {"cieloArriba",-11} {"cieloAbajo",-11} {"sol",4} {"lejos",5} {"niebla",6} {"nubesBajas",-11}" );
		for ( int w = 0; w < TimeCycFile.Weathers; w++ )
			for ( int h = 0; h < TimeCycFile.Hours; h++ )
			{
				var e = tc.Entries[h, w];
				if ( h != 0 && h != 4 ) continue; // resumen: medianoche y mediodía
				Console.WriteLine( $"  {(WeatherType)w,-22} {TimeCycFile.HourSamples[h],4} {Rgb( e.AmbR, e.AmbG, e.AmbB ),-11} {Rgb( e.SkyTopR, e.SkyTopG, e.SkyTopB ),-11} " +
					$"{Rgb( e.SkyBotR, e.SkyBotG, e.SkyBotB ),-11} {e.SunSize,4} {e.FarClip,5} {e.FogStart,6} {Rgb( e.LowCloudsR, e.LowCloudsG, e.LowCloudsB ),-11}" );
			}

		var fila = Opt( "--fila" );
		if ( fila != null )
		{
			var p = fila.Split( ',' );
			var e = tc.Entries[int.Parse( p[1] ), int.Parse( p[0] )];
			foreach ( var f in typeof( TimeCycEntry ).GetFields() ) Console.WriteLine( $"    {f.Name,-26} {f.GetValue( e )}" );
		}

		if ( tsv != null )
		{
			Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) ) );
			using var o = new StreamWriter( tsv );
			for ( int w = 0; w < TimeCycFile.Weathers; w++ )
				for ( int h = 0; h < TimeCycFile.Hours; h++ )
				{
					var e = tc.Entries[h, w];
					var vals = tc.Scanned[h, w].Select( v => v.ToString( "R", CultureInfo.InvariantCulture ) );
					o.WriteLine( $"{w}\t{h}\t{e.Line}\t{e.FieldsRead}\t{string.Join( "\t", vals )}" );
				}
			Console.WriteLine( $"  TSV: {tsv}" );
		}
		return 0;
	}

	/// <summary>
	/// timecyc-sim [carpeta del juego] [--clima N] [--pos x,y,z] [--cada minutos]: simula un día (reloj, clima, timecyc,
	/// cielo) a 50 cuadros por segundo de juego con el port de la biblioteca y muestra los valores que recibe s&amp;box.
	/// Sin --clima sigue la lista de la región de --pos (por defecto Los Santos, Grove Street).
	/// </summary>
	public static int Sim( string[] a )
	{
		string Opt( string name ) { var i = Array.IndexOf( a, name ); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
		var opts = new HashSet<string> { Opt( "--clima" ), Opt( "--pos" ), Opt( "--cada" ) };
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) && !opts.Contains( x ) ) ?? DefaultGameDir;
		var p = (Opt( "--pos" ) ?? "2495,-1687,14").Split( ',' ).Select( x => float.Parse( x, CultureInfo.InvariantCulture ) ).ToArray();
		var cam = new RwV3( p[0], p[1], p[2] );
		var every = int.Parse( Opt( "--cada" ) ?? "60" );

		using var files = new DiskGameFiles( dir );
		var tc = new GameTimeCycle( TimeCycFile.Parse( files.ReadFile( "data/timecyc.dat" ) ) );
		var dat = GtaDat.Combine( GtaDat.Parse( files.ReadFile( "data/default.dat" ) ), GtaDat.Parse( files.ReadFile( "data/gta.dat" ) ) );
		var boxes = tc.AddBoxesFromDat( dat, files.ReadFile );
		Console.WriteLine( $"cajas tcyc: {boxes} (con farClip: {tc.Boxes.Count( b => b.FarClip != 0 )}, con LOD: {tc.Boxes.Count( b => b.LodDistMult != 32 )}, con colores extra: {tc.Boxes.Count( b => b.ExtraColor >= 0 )})" );

		var clock = new GameClock();
		var weather = new GameWeather();
		var sky = new GameSky();
		var rng = new Random( 1 );
		uint now = 0;
		clock.Initialise( 1000, now );
		weather.Init();
		weather.SetWeatherToAppropriateTypeNow( cam );
		if ( Opt( "--clima" ) is { } w ) weather.ForceWeatherNow( (WeatherType)int.Parse( w ) );
		clock.SetGameClock( 0, 0, 0, now );
		Console.WriteLine( $"región {weather.Region}, clima {weather.NewWeatherType}, cámara {cam}" );
		Console.WriteLine( "hora  viejo→nuevo                    interp cieloArriba  cieloAbajo   grisAbajo    amb         ambObj      lejos niebla sol(z)  luna        estr nubesBajas  arco lod  ilum" );

		int lastPrinted = -1;
		for ( uint frame = 0; frame < 24 * 60 * 50 + 1; frame++ )
		{
			now += 20;
			clock.Update( now );
			weather.Update( clock, cam, now, 1f, frame, tc.VectorToSun.Z, rng );
			tc.Update( clock, weather, cam, 0f, sky.LightsMult, 1f );
			sky.UpdateCoronas( tc.VectorToSun, 1f, true, true, false );
			sky.Update( clock, weather, tc, tc.VectorToSun, cam.Z, now, rng );
			var m = clock.Hours * 60 + clock.Minutes;
			if ( m % every != 0 || m == lastPrinted ) continue;
			lastPrinted = m;
			var c = tc.CurrentColours;
			string Rgb( float r, float g, float b ) => $"{r,3:0},{g,3:0},{b,3:0}";
			Console.WriteLine( $"{clock.Hours:00}:{clock.Minutes:00} {weather.OldWeatherType + "→" + weather.NewWeatherType,-32} {weather.InterpolationValue,5:0.00} " +
				$"{Rgb( sky.SkyTopR, sky.SkyTopG, sky.SkyTopB )} {Rgb( sky.SkyBottomR, sky.SkyBottomG, sky.SkyBottomB )} {Rgb( sky.BelowHorizonR, sky.BelowHorizonG, sky.BelowHorizonB )} " +
				$"{c.AmbientRed,3:0.00},{c.AmbientGreen:0.00},{c.AmbientBlue:0.00} {c.AmbientRedObj,3:0.00},{c.AmbientGreenObj:0.00},{c.AmbientBlueObj:0.00} " +
				$"{c.FarClip,5:0} {c.FogStart,6:0} {tc.VectorToSun.Z,6:0.00}  {Rgb( sky.MoonR, sky.MoonG, sky.MoonB )} {sky.StarColour.Max(),4:0} {Rgb( sky.LowCloudsR, sky.LowCloudsG, sky.LowCloudsB )} {sky.Rainbow,4:0.00} {c.LodDistMult,4:0.00} {c.Illumination,4:0.00}" );
		}
		return 0;
	}

	static string Rgb( byte r, byte g, byte b ) => $"{r},{g},{b}";
}
