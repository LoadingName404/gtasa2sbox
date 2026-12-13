using System.Globalization;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Img;
using GtaSa.Formats.World;

/// <summary>
/// fx2d-census (tarea 02i): recorre todos los DFF, cuenta las luces 2DFX por tipo de destello, banderas y textura de corona, y
/// evalúa <see cref="Light2dLogic"/> a una hora (día y noche) para ver cuántas prenden. Con <c>--tsv</c> vuelca una fila por luz.
/// </summary>
static class Fx2dCommands
{
	const string DefaultGameDir = @"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas";

	public static int Census( string[] a )
	{
		string Opt( string name ) { var i = Array.IndexOf( a, name ); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
		var opts = new HashSet<string> { Opt( "--hora" ), Opt( "--tsv" ) };
		var dir = a.FirstOrDefault( x => !x.StartsWith( "--" ) && !opts.Contains( x ) ) ?? DefaultGameDir;
		var tsv = Opt( "--tsv" );
		if ( tsv != null && !Path.GetFullPath( tsv ).Contains( $"{Path.DirectorySeparatorChar}extracted{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase ) )
		{
			Console.Error.WriteLine( "La salida debe estar dentro de una carpeta extracted/." );
			return 1;
		}
		var hour = float.Parse( Opt( "--hora" ) ?? "22", CultureInfo.InvariantCulture );
		var flash = new SortedDictionary<int, int>();
		var textures = new SortedDictionary<string, int>();
		var flags = new SortedDictionary<string, int>();
		var kinds = new SortedDictionary<string, int>();
		int files = 0, withLights = 0, lights = 0, errors = 0, pointLights = 0, noCorona = 0, nonObjectLights = 0;
		float maxSize = 0, maxRange = 0, maxFar = 0;
		var rows = tsv != null ? new List<string> { "modelo\ti\tcolor\tfar\tpunto\ttam\tdestello\tflags\ttextura\tpos" } : null;
		var rng = new Random( 1 );
		var states = new SortedDictionary<string, int>();
		var dayNight = GtaSaDayNight( hour * 60f );

		foreach ( var (label, read) in DffCommands.AllDffs( dir ) )
		{
			files++;
			DffFile dff;
			try { dff = DffFile.Parse( read() ); }
			catch ( Exception e ) when ( e is InvalidDataException or ArgumentException or IndexOutOfRangeException ) { errors++; continue; }
			var all = dff.Geometries.SelectMany( g => g.Effects2d ).Count( f => f.Type == Dff2dEffectType.Light );
			var fx = dff.ObjectEffects();
			var n = 0;
			for ( var i = 0; i < fx.Count; i++ )
			{
				if ( fx[i].Type != Dff2dEffectType.Light || fx[i].Light == null ) continue;
				var l = fx[i].Light;
				n++;
				lights++;
				flash[l.CoronaFlashType] = flash.GetValueOrDefault( l.CoronaFlashType ) + 1;
				textures[l.CoronaTexture] = textures.GetValueOrDefault( l.CoronaTexture ) + 1;
				var fl = $"{(l.AtDay() ? "día " : "")}{(l.AtNight() ? "noche " : "")}{(l.CheckObstacles() ? "LOS " : "")}{(l.CheckDirection() ? "dir " : "")}{(l.OnlyLongDistance() ? "neón " : "")}{(l.Blinking1() ? "b1 " : "")}{(l.Blinking2() ? "b2 " : "")}{(l.Blinking3() ? "b3 " : "")}".Trim();
				flags[fl] = flags.GetValueOrDefault( fl ) + 1;
				if ( l.PointLightRange != 0 ) pointLights++;
				if ( l.WithoutCorona() ) noCorona++;
				maxSize = MathF.Max( maxSize, l.CoronaSize ); maxRange = MathF.Max( maxRange, l.PointLightRange ); maxFar = MathF.Max( maxFar, l.CoronaFarClip );
				var st = Light2dLogic.Process( l, i, 1234, 100000, 1000, dayNight, 0f, 0f, 0f, 0f, 1f, 10f, rng );
				var key = st.On ? "prendida" : st.OffVersion ? "apagada (versión off)" : st.UpdateCoords ? "solo posición" : "nada";
				states[key] = states.GetValueOrDefault( key ) + 1;
				rows?.Add( string.Join( '\t', label, i, $"{l.Color}", l.CoronaFarClip.ToString( CultureInfo.InvariantCulture ), l.PointLightRange.ToString( CultureInfo.InvariantCulture ),
					l.CoronaSize.ToString( CultureInfo.InvariantCulture ), l.CoronaFlashType, fl, l.CoronaTexture, fx[i].Position ) );
			}
			if ( n > 0 ) withLights++;
			nonObjectLights += all - n;
		}
		Console.WriteLine( $"{files} DFF ({errors} errores), {withLights} con luces en el modelo de objeto, {lights} luces ({nonObjectLights} en otras geometrías, que el juego no usa)" );
		Console.WriteLine( $"luces con luz puntual: {pointLights}; sin corona: {noCorona}; tamaño máx. {maxSize:0.##} m, luz puntual máx. {maxRange:0.#} m, distancia de corona máx. {maxFar:0.#} m" );
		Console.WriteLine( "destello (e2dCoronaFlashType): " + string.Join( ", ", flash.Select( kv => $"{(CoronaFlashType)kv.Key}={kv.Value}" ) ) );
		Console.WriteLine( "texturas de corona: " + string.Join( ", ", textures.Select( kv => $"{kv.Key}={kv.Value}" ) ) );
		Console.WriteLine( "banderas:" );
		foreach ( var kv in flags.OrderByDescending( k => k.Value ).Take( 15 ) ) Console.WriteLine( $"  {kv.Value,6}  {kv.Key}" );
		Console.WriteLine( $"a las {hour:0.#} h (balance día/noche {dayNight:0.00}), evaluando una vez: " + string.Join( ", ", states.Select( kv => $"{kv.Key}={kv.Value}" ) ) );
		if ( tsv != null ) { Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( tsv ) )! ); File.WriteAllLines( tsv, rows ); Console.WriteLine( $"→ {tsv}" ); }
		return errors == 0 ? 0 : 1;
	}

	/// <summary><c>GetDayNightBalance</c> (igual que <c>GtaWorldLighting.DayNightBalance</c> del mount).</summary>
	static float GtaSaDayNight( float m )
	{
		if ( m < 360f ) return 1f;
		if ( m < 420f ) return (420f - m) / 60f;
		if ( m < 1200f ) return 0f;
		if ( m >= 1260f ) return 1f;
		return 1f - (1260f - m) / 60f;
	}
}
