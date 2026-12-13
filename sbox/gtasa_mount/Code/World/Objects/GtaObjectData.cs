using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Mount;

/// <summary>
/// Datos de los objetos dinámicos del mapa (tarea 02o): <c>object.dat</c> (<see cref="ObjectDatFile"/>, como
/// <c>CObjectData::Initialise</c>, que el juego lee con los IDE ya cargados) y, por modelo y solo cuando hace falta (el
/// primer golpe), lo que sale de su DFF y su COL: el Breakable PLG, el modelo <c>_dam</c> y las formas convexas para el
/// cuerpo físico. Caché por modelo; se vuelve a leer si cambia el mapa (hotload del mount).
/// </summary>
public static class GtaObjectData
{
	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static object _gate = new();
	static MapData _for;
	static ObjectDatFile _dat;
	static Dictionary<string, Kit> _kits = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Lo que el mount necesita de un modelo dinámico más allá de object.dat (se arma al primer golpe).</summary>
	public sealed class Kit
	{
		public string Model;
		/// <summary>Breakable PLG del atómico del objeto, o null si no tiene (el objeto igual desaparece al romperse).</summary>
		public DffBreakable Breakable;
		/// <summary>¿Tiene el DFF un atómico <c>_dam</c>?</summary>
		public bool HasDamagedAtomic;
		/// <summary>Colisión del juego (para las formas convexas del cuerpo suelto), o null.</summary>
		public ColModel Col;
		/// <summary>TXD del IDE (texturas de los pedazos).</summary>
		public string Txd;
		DffFile _dff;
		Model _damaged;
		bool _damagedTried;

		internal Kit( string model, DffFile dff, ColModel col, string txd )
		{
			Model = model; _dff = dff; Col = col; Txd = txd;
			var atomic = dff?.ObjectAtomic( false );
			if ( atomic != null )
			{
				try { Breakable = dff.Geometries[atomic.GeometryIndex].ReadBreakable(); }
				catch ( InvalidDataException e ) { Log.Warning( $"[gtasa] objetos: {model}: Breakable PLG: {e.Message}" ); }
			}
			HasDamagedAtomic = dff?.ObjectAtomic( true ) != null;
		}

		/// <summary>El modelo <c>_dam</c> (sin colisión propia: el juego usa la del objeto), o null si no tiene.</summary>
		public Model Damaged()
		{
			if ( _damagedTried ) return _damaged;
			_damagedTried = true;
			if ( HasDamagedAtomic ) _damaged = DffModelLoader.Build( _dff, Model, Txd, damaged: true );
			return _damaged;
		}
	}

	/// <summary>object.dat del mapa <paramref name="map"/> (se lee una vez; null si falta o no se pudo leer, queda en el log).</summary>
	public static ObjectDatFile Get( MapData map )
	{
		if ( map == null ) return null;
		lock ( _gate )
		{
			if ( _for == map ) return _dat;
			_for = map;
			_dat = null;
			_kits = new( StringComparer.OrdinalIgnoreCase );
			var data = GtaMap.ReadFile( "data/object.dat" );
			if ( data == null )
			{
				Log.Warning( "[gtasa] objetos: falta data/object.dat; el mapa queda sin objetos dinámicos" );
				return null;
			}
			// CModelInfo::GetModelInfo( nombre ): objs/tobj/anim y las demás secciones del IDE (cars, peds, weap, hier).
			var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			foreach ( var o in map.Objects.Values ) names.Add( o.Model );
			foreach ( var (_, ide) in map.Ides ) foreach ( var r in ide.Raw ) if ( r.Model != null ) names.Add( r.Model );
			try
			{
				_dat = ObjectDatFile.Parse( data, names.Contains );
				Log.Info( $"[gtasa] objetos: object.dat con {_dat.Count} entradas y {_dat.ModelIndex.Count} modelos dinámicos" );
			}
			catch ( InvalidDataException e )
			{
				Log.Warning( $"[gtasa] objetos: object.dat: {e.Message}" );
			}
			return _dat;
		}
	}

	/// <summary>Datos de object.dat del modelo, o null si no es dinámico (o no se leyó object.dat).</summary>
	public static ObjectInfo InfoFor( string model ) => _dat?.Get( model );

	/// <summary>DFF, Breakable PLG y COL del modelo (lectura síncrona la primera vez: un DFF chico del IMG y su COL).</summary>
	public static Kit KitFor( string model, string txd )
	{
		lock ( _gate )
		{
			if ( _kits.TryGetValue( model, out var kit ) ) return kit;
			DffFile dff = null;
			try
			{
				var bytes = GtaMap.ReadImgEntry( model + ".dff" );
				if ( bytes != null ) dff = DffFile.Parse( bytes );
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				Log.Warning( $"[gtasa] objetos: {model}.dff: {e.Message}" );
			}
			ColModel col = null;
			var fs = GtaSaMount.Current?.FileSystem;
			if ( fs != null ) col = ColIndex.Read( fs, model );
			return _kits[model] = new Kit( model, dff, col, txd );
		}
	}
}
