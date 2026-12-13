using GtaSa.Formats.Data;
using GtaSa.Formats.Weather;

namespace GtaSa.Mount;

/// <summary>
/// Datos de la hora y el clima (tarea 02g), leídos una vez al montar: <c>data/timecyc.dat</c> (el ejecutable de PC solo
/// abre ese; <c>timecycp.dat</c> es el de PS2) y las cajas <c>tcyc</c> de los IPL de texto de <c>default.dat</c> +
/// <c>gta.dat</c>. Cada <see cref="GtaTimeOfDay"/> arma su propio <see cref="GameTimeCycle"/> con ellos.
/// </summary>
public static class GtaWeatherData
{
	public static TimeCycFile TimeCyc { get; private set; }
	public static IReadOnlyList<TimeCycleBox> Boxes { get; private set; } = Array.Empty<TimeCycleBox>();

	/// <summary>Lee los datos; devuelve cuántas cajas <c>tcyc</c> hay (−1 si falta el timecyc).</summary>
	public static int Load( MountContext context, BaseFileSystem fs )
	{
		try
		{
			if ( !fs.FileExists( "data/timecyc.dat" ) )
			{
				context.AddError( "falta data/timecyc.dat: sin hora ni clima" );
				return -1;
			}
			var tc = TimeCycFile.Parse( fs.ReadAllBytes( "data/timecyc.dat" ).ToArray() );
			foreach ( var w in tc.Warnings ) Log.Info( $"[gtasa] timecyc.dat: {w}" );

			var dats = new List<GtaDat>();
			foreach ( var d in new[] { "data/default.dat", "data/gta.dat" } )
				if ( fs.FileExists( d ) ) dats.Add( GtaDat.Parse( fs.ReadAllBytes( d ).ToArray() ) );
			var cycle = new GameTimeCycle( tc );
			cycle.AddBoxesFromDat( GtaDat.Combine( dats.ToArray() ), p => fs.FileExists( p ) ? fs.ReadAllBytes( p ).ToArray() : null );

			TimeCyc = tc;
			Boxes = cycle.Boxes.ToArray();
			return Boxes.Count;
		}
		catch ( Exception e )
		{
			context.AddError( $"timecyc.dat: {e.Message}" );
			return -1;
		}
	}

	/// <summary>Un ciclo de colores nuevo con los datos montados, o null si no hay datos.</summary>
	public static GameTimeCycle CreateCycle()
	{
		if ( TimeCyc == null ) return null;
		var c = new GameTimeCycle( TimeCyc );
		c.Boxes.AddRange( Boxes );
		return c;
	}
}
