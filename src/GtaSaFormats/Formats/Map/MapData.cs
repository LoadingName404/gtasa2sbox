using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Data;

namespace GtaSa.Formats.Map;

/// <summary>
/// Acceso a los archivos de la instalación para cargar el mapa. Lo implementan la consola (disco + IMG) y el mount.
/// Las rutas son relativas a la carpeta del juego, con <c>/</c> y sin importar mayúsculas (<c>data/maps/LA/LAn.ide</c>).
/// </summary>
public interface IGameFiles
{
	/// <summary>Contenido de un archivo suelto, o null si no existe.</summary>
	byte[] ReadFile( string path );
	/// <summary>Nombres de todas las entradas de los IMG que el juego abre siempre (<c>gta3.img</c>, <c>gta_int.img</c>).</summary>
	IEnumerable<string> ImgEntryNames { get; }
	/// <summary>Contenido de una entrada de IMG por nombre (sin importar mayúsculas), o null.</summary>
	byte[] ReadImgEntry( string name );
}

/// <summary>Un IPL cargado: de <c>gta.dat</c> (texto) o un <c>*_stream*.ipl</c> binario de <c>gta3.img</c> que cuelga de uno de texto.</summary>
public sealed class LoadedIpl
{
	/// <summary>Ruta de <c>gta.dat</c> o nombre de la entrada del IMG.</summary>
	public string Name;
	public IplFile Ipl;
	/// <summary>Posición en <see cref="MapData.Ipls"/> del IPL de texto del que cuelga (los streams); -1 en los de texto.</summary>
	public int StaticIpl = -1;
	/// <summary>Índice global de su primera instancia en <see cref="MapData.Instances"/>.</summary>
	public int FirstInstance;
}

/// <summary>Instancia del mapa con su origen y su LOD ya resuelto a índices globales.</summary>
public sealed class MapInstance
{
	public IplInstance Inst;
	/// <summary>Índice en <see cref="MapData.Ipls"/>.</summary>
	public int Ipl;
	/// <summary>Posición dentro de su IPL.</summary>
	public int IndexInIpl;
	/// <summary>Índice global (en <see cref="MapData.Instances"/>) del modelo LOD de esta instancia, o -1.</summary>
	public int Lod = -1;
	/// <summary>Definición del IDE (null si el id no existe: instancia sin modelo).</summary>
	public IdeObject Def;
}

/// <summary>
/// Todo lo que declaran <c>default.dat</c> y <c>gta.dat</c> del mapa: definiciones de objetos (IDE) e instancias (IPL de texto
/// y binarios en streaming). Lee en el orden del juego (<c>CGame::Init2</c> → <c>LoadLevel</c>): IDE primero, luego los IPL;
/// cada IPL de texto va seguido de sus <c>nombre_stream*.ipl</c> (<c>CIplStore::SetupRelatedIpls</c>).
/// </summary>
public sealed class MapData
{
	public GtaDat Dat;
	public List<(string Path, IdeFile Ide)> Ides = new List<(string, IdeFile)>();
	/// <summary>Definiciones por id. Si un id se repite gana la última (como el juego, que la sobrescribe) y queda en <see cref="DuplicateIds"/>.</summary>
	public Dictionary<int, IdeObject> Objects = new Dictionary<int, IdeObject>();
	public List<int> DuplicateIds = new List<int>();
	/// <summary>Padres de TXD (<c>txdp</c>), nombre en minúsculas.</summary>
	public Dictionary<string, string> TxdParents = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
	public List<LoadedIpl> Ipls = new List<LoadedIpl>();
	/// <summary>Todas las instancias en orden de carga (IPL de texto, sus streams, el siguiente texto…).</summary>
	public List<MapInstance> Instances = new List<MapInstance>();
	/// <summary>IPL de <c>gta.dat</c> que no están en el disco ni en el IMG.</summary>
	public List<string> MissingFiles = new List<string>();
	/// <summary>IPL sueltos del IMG que no cuelgan de ningún texto (<c>crack.ipl</c>, <c>carter.ipl</c>…): los pide el script, no se cargan.</summary>
	public List<string> UnreferencedImgIpls = new List<string>();

	public static MapData Load( IGameFiles files )
	{
		var m = new MapData();
		var dat = new[] { "data/default.dat", "data/gta.dat" };
		var parts = new List<GtaDat>();
		foreach ( var d in dat )
		{
			var bytes = files.ReadFile( d );
			if ( bytes == null ) throw new FileNotFoundException( $"No existe {d} en la instalación." );
			parts.Add( GtaDat.Parse( bytes ) );
		}
		m.Dat = GtaDat.Combine( parts.ToArray() );

		foreach ( var path in m.Dat.Paths( DatKind.Ide ) )
		{
			var bytes = files.ReadFile( path );
			if ( bytes == null ) { m.MissingFiles.Add( path ); continue; }
			var ide = IdeFile.Parse( bytes, path );
			m.Ides.Add( (path, ide) );
			foreach ( var o in ide.Objects )
			{
				if ( m.Objects.ContainsKey( o.Id ) ) m.DuplicateIds.Add( o.Id );
				m.Objects[o.Id] = o;
			}
			foreach ( var p in ide.TxdParents ) m.TxdParents[p.Name] = p.Parent;
		}

		var imgIpls = new List<string>();
		foreach ( var n in files.ImgEntryNames )
			if ( n.EndsWith( ".ipl", StringComparison.OrdinalIgnoreCase ) ) imgIpls.Add( n );
		var usedImg = new HashSet<string>( StringComparer.OrdinalIgnoreCase );

		foreach ( var path in m.Dat.Paths( DatKind.Ipl ) )
		{
			var bytes = files.ReadFile( path );
			if ( bytes == null ) { m.MissingFiles.Add( path ); continue; }
			var staticIdx = m.AddIpl( path, IplFile.Parse( bytes, path ), -1 );

			// nombre sin carpeta ni extensión + "_stream" (CIplStore::ExtractIPLNameFromPath / SetupRelatedIpls)
			var name = System.IO.Path.GetFileNameWithoutExtension( path ) + "_stream";
			var streams = new List<string>();
			foreach ( var n in imgIpls )
				if ( n.StartsWith( name, StringComparison.OrdinalIgnoreCase ) ) streams.Add( n );
			streams.Sort( CompareStreams );
			foreach ( var s in streams )
			{
				usedImg.Add( s );
				m.AddIpl( s, IplFile.Parse( files.ReadImgEntry( s ), s ), staticIdx );
			}
		}
		foreach ( var n in imgIpls )
			if ( !usedImg.Contains( n ) ) m.UnreferencedImgIpls.Add( n );

		m.LinkLods();
		return m;
	}

	/// <summary>Orden natural: <c>x_stream2</c> antes que <c>x_stream10</c>.</summary>
	static int CompareStreams( string a, string b )
	{
		if ( a.Length != b.Length ) return a.Length.CompareTo( b.Length );
		return string.Compare( a, b, StringComparison.OrdinalIgnoreCase );
	}

	int AddIpl( string name, IplFile ipl, int staticIdx )
	{
		var li = new LoadedIpl { Name = name, Ipl = ipl, StaticIpl = staticIdx, FirstInstance = Instances.Count };
		Ipls.Add( li );
		var idx = Ipls.Count - 1;
		for ( var i = 0; i < ipl.Instances.Count; i++ )
		{
			var inst = ipl.Instances[i];
			Objects.TryGetValue( inst.ModelId, out var def );
			Instances.Add( new MapInstance { Inst = inst, Ipl = idx, IndexInIpl = i, Def = def } );
		}
		return idx;
	}

	/// <summary>
	/// El <c>lodIndex</c> de una instancia apunta a la lista de <c>inst</c> del IPL de texto (el propio, o del que cuelga el stream):
	/// <c>LoadIpl</c> usa <c>IplEntityIndexArrays[def.staticIdx][lodIndex]</c>. Índices fuera de rango o sin IPL de texto se dejan en -1
	/// (los cuenta <c>map-census</c> con <see cref="BrokenLods"/>).
	/// </summary>
	void LinkLods()
	{
		foreach ( var mi in Instances )
		{
			var lod = mi.Inst.LodIndex;
			if ( lod < 0 ) continue;
			var li = Ipls[mi.Ipl];
			var staticIdx = li.StaticIpl >= 0 ? li.StaticIpl : mi.Ipl;
			var st = Ipls[staticIdx];
			if ( lod >= st.Ipl.Instances.Count ) { BrokenLods.Add( mi ); continue; }
			mi.Lod = st.FirstInstance + lod;
		}
	}

	/// <summary>Instancias con <c>lodIndex</c> fuera de la lista de su IPL de texto.</summary>
	public List<MapInstance> BrokenLods = new List<MapInstance>();
}
