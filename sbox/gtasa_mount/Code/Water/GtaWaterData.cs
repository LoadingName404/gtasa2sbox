using GtaSa.Formats.Data;
using GtaSa.Formats.Water;

namespace GtaSa.Mount;

/// <summary>
/// Datos del agua (tarea 02h), leídos una vez al montar: <c>data/water.dat</c> (el juego carga <c>water.dat</c> o
/// <c>water1.dat</c> según <c>m_nWaterConfiguration</c>, que arranca en 0 y solo cambia el script de misiones) como
/// <see cref="GameWater"/>, el port de <c>CWaterLevel</c> de la biblioteca.
/// </summary>
public static class GtaWaterData
{
	/// <summary>El agua del juego; null si no se pudo leer.</summary>
	public static GameWater Water { get; private set; }

	/// <summary>Lee los datos; devuelve cuántos polígonos hay (−1 si falta o falla).</summary>
	public static int Load( MountContext context, BaseFileSystem fs )
	{
		Water = null;
		try
		{
			if ( !fs.FileExists( "data/water.dat" ) )
			{
				context.AddError( "falta data/water.dat: sin agua" );
				return -1;
			}
			var dat = WaterDatFile.Parse( fs.ReadAllBytes( "data/water.dat" ).ToArray() );
			foreach ( var w in dat.Warnings ) Log.Info( $"[gtasa] water.dat: {w}" );
			var water = GameWater.Create( dat );
			foreach ( var w in water.Warnings ) Log.Info( $"[gtasa] water.dat: {w}" );
			Water = water;
			return water.Quads.Count + water.Triangles.Count;
		}
		catch ( Exception e )
		{
			context.AddError( $"water.dat: {e.Message}" );
			return -1;
		}
	}
}
