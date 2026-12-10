using GtaSa.Formats.Data;

namespace GtaSa.Mount;

/// <summary>
/// Tabla de superficies del juego (<c>surfinfo.dat</c>, <c>surfaud.dat</c>, <c>surface.dat</c>): lo que el juego sabe de cada
/// material de colisión (agarre, agua, cristal, pasos, efectos de bala…). Se lee una vez al montar. El material de cada
/// triángulo de un COL es un índice de esta tabla (<c>eSurfaceType</c>).
/// </summary>
public static class GtaSurfaces
{
	// No readonly: el hotload conserva los readonly viejos (LECCIONES_NFSC.md §5.4).
	static SurfaceTable _table;

	/// <summary>La tabla leída al montar; null si el mount no se montó o falta <c>surfinfo.dat</c>.</summary>
	public static SurfaceTable Table => _table;

	/// <summary>Datos de una superficie por id; null si aún no se cargó la tabla.</summary>
	public static SurfaceInfo Info( int id ) => _table?.Get( id );

	/// <summary>Nombre de la superficie (<c>GRASS_SHORT_LUSH</c>…), o "?" si el id no existe.</summary>
	public static string Name( int id ) => id >= 0 && id < SurfaceTable.Count ? SurfaceTable.Names[id] : "?";

	internal static int Load( MountContext context, BaseFileSystem fs )
	{
		_table = null;
		const string info = "data/surfinfo.dat";
		if ( !fs.FileExists( info ) )
		{
			context.AddError( $"Falta {info}: no hay tabla de superficies." );
			return 0;
		}
		try
		{
			byte[] Opt( string path ) => fs.FileExists( path ) ? fs.ReadAllBytes( path ).ToArray() : null;
			_table = SurfaceTable.Parse( fs.ReadAllBytes( info ).ToArray(), Opt( "data/surfaud.dat" ), Opt( "data/surface.dat" ) );
			if ( _table.UnknownNames.Count > 0 )
				context.AddError( $"surfinfo.dat: superficies desconocidas: {string.Join( ", ", _table.UnknownNames )}" );
			return SurfaceTable.Count;
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			context.AddError( $"surfinfo.dat: {e.Message}" );
			return 0;
		}
	}
}
