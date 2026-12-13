using GtaSa.Formats.Data;
using GtaSa.Formats.Map;

namespace GtaSa.Mount;

/// <summary>
/// Lo que el render necesita del IDE por nombre de modelo: flags de <c>objs</c>/<c>tobj</c>/<c>anim</c> (DrawLast, aditivo,
/// sin escribir profundidad, sin culling de caras traseras) y el TXD, más los padres de TXD (<c>txdp</c>). Se lee al
/// montar desde <c>default.dat</c> + <c>gta.dat</c> (los IDE son archivos sueltos; 0,1 s). API mínima de la 02f: cuando
/// la 02e tenga el <c>MapData</c> del mount puede rellenar esto desde ahí. Si un nombre se repite gana la última
/// definición (como <c>CModelInfo</c> con los ids repetidos).
/// </summary>
public static class IdeModelInfo
{
	/// <summary>Definición de un modelo para el render.</summary>
	public readonly record struct Def( uint Flags, string Txd )
	{
		public bool Has( IdeFlags f ) => (Flags & (uint)f) != 0;
	}

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static Dictionary<string, Def> _defs = new( StringComparer.OrdinalIgnoreCase );
	static Dictionary<string, string> _txdParents = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>La definición del IDE de un modelo (sin extensión), o false si ningún IDE lo declara.</summary>
	public static bool TryGet( string model, out Def def ) => _defs.TryGetValue( model, out def );

	/// <summary>Padre de un TXD (<c>txdp</c>), o null.</summary>
	public static string TxdParent( string txd ) => txd != null ? _txdParents.GetValueOrDefault( txd ) : null;

	/// <summary>Lee los IDE de <c>default.dat</c> y <c>gta.dat</c>. Devuelve cuántos modelos quedaron.</summary>
	public static int Load( MountContext context, BaseFileSystem fs )
	{
		var defs = new Dictionary<string, Def>( StringComparer.OrdinalIgnoreCase );
		var parents = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		try
		{
			var dats = new List<GtaDat>();
			foreach ( var d in new[] { "data/default.dat", "data/gta.dat" } )
				if ( fs.FileExists( d ) ) dats.Add( GtaDat.Parse( fs.ReadAllBytes( d ).ToArray() ) );
			foreach ( var path in GtaDat.Combine( dats.ToArray() ).Paths( DatKind.Ide ) )
			{
				if ( !fs.FileExists( path ) ) { context.AddError( $"IDE de gta.dat que no está: {path}" ); continue; }
				var ide = IdeFile.Parse( fs.ReadAllBytes( path ).ToArray(), path );
				foreach ( var o in ide.Objects ) defs[o.Model] = new Def( o.FlagBits, o.Txd );
				// cars, peds, weap, hier: solo el TXD (sus flags no son de render del mapa)
				foreach ( var r in ide.Raw )
					if ( !string.IsNullOrEmpty( r.Model ) && !string.IsNullOrEmpty( r.Txd ) ) defs.TryAdd( r.Model, new Def( 0, r.Txd ) );
				foreach ( var p in ide.TxdParents ) parents[p.Name] = p.Parent;
			}
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
		{
			context.AddError( $"IDE: {e.Message}" );
		}
		_defs = defs;
		_txdParents = parents;
		return defs.Count;
	}
}
