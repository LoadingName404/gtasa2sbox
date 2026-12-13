using GtaSa.Formats.Dff;
using GtaSa.Formats.Plants;
using GtaSa.Formats.Txd;

namespace GtaSa.Mount;

/// <summary>
/// Datos de la vegetación procedural (tarea 02l), leídos de la instalación al primer uso: <c>plants.dat</c>, <c>procobj.dat</c>, los modelos
/// de hierba de <c>models/grass/</c> y las texturas de <c>plant1.txd</c>. Detalle en docs/vegetacion.md.
/// </summary>
public static class GtaPlantsData
{
	/// <summary>Un modelo de hierba (<c>grassN_M.dff</c>): vértices en metros del juego (ejes del juego) con su UV y los triángulos.</summary>
	public sealed class GrassModel
	{
		public RwV3[] Positions;
		public RwV2[] Uvs;
		/// <summary>Índices de tres en tres, ya en el sentido de cara de s&amp;box.</summary>
		public int[] Indices;
	}

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static object _gate = new();
	static BaseFileSystem _fs, _attempted;
	static PlantsFile _plants;
	static ProcObjFile _procObjs;
	static GrassModel[][] _modelTabs;
	static Dictionary<string, Material> _materials = new();

	public static PlantsFile Plants { get { Ensure(); return _plants; } }
	public static ProcObjFile ProcObjs { get { Ensure(); return _procObjs; } }

	/// <summary>
	/// Los 4 modelos de una ranura de <c>plants.dat</c>, como <c>CPlantMgr::Initialise</c> (0x5DD910): la ranura 0 usa <c>grass0_1..4</c> y las
	/// ranuras 1–3 el arreglo <c>grassModelsPtr</c> = { grass0_1, grass1_1, grass0_1, grass1_1 } (el ejecutable pasa ese arreglo, no un juego completo).
	/// </summary>
	public static GrassModel[] ModelsForSlot( int slot )
	{
		Ensure();
		return _modelTabs?[slot <= 0 ? 0 : 1];
	}

	/// <summary>Material de <c>txgrass{set}_{uv}</c> (<c>grassTexturesPtr</c>: las ranuras 0 y 2 usan el juego 0; la 1 y la 3, el 1).</summary>
	public static Material MaterialFor( int slot, int uvOffset )
	{
		Ensure();
		var set = slot & 1;
		var name = $"txgrass{set}_{uvOffset & 3}";
		lock ( _gate )
		{
			if ( _materials.TryGetValue( name, out var m ) ) return m;
			Texture tex = Texture.White;
			try
			{
				var path = "models/grass/plant1.txd";
				var found = _fs != null && _fs.FileExists( path ) ? TxdFile.Parse( _fs.ReadAllBytes( path ).ToArray() ).Find( name ) : null;
				if ( found != null ) tex = TxdTextureLoader.Create( found, $"gtasa/plants/{name}" );
				else Log.Warning( $"[gtasa] plantas: plant1.txd no tiene {name}" );
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				Log.Warning( $"[gtasa] plantas: {name}: {e.Message}" );
			}
			return _materials[name] = ModelMaterials.ForPlants( name, tex );
		}
	}

	/// <summary>Olvida lo leído y los materiales (otro sistema de archivos tras un hotload, o el shader del mundo recompilado).</summary>
	public static void Reset()
	{
		lock ( _gate ) { _fs = null; _attempted = null; _plants = null; _procObjs = null; _modelTabs = null; _materials = new(); }
	}

	static void Ensure()
	{
		var fs = GtaSaMount.Current?.FileSystem;
		if ( fs == null ) return;
		lock ( _gate )
		{
			if ( _attempted == fs ) return; // una sola vez por sistema de archivos (un fallo queda en el log)
			_attempted = fs;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			_fs = fs;
			_materials = new();
			_plants = null;
			_procObjs = null;
			_modelTabs = null;
			try
			{
				_plants = PlantsFile.Parse( fs.ReadAllBytes( "data/plants.dat" ).ToArray() );
				_procObjs = fs.FileExists( "data/procobj.dat" ) ? ProcObjFile.Parse( fs.ReadAllBytes( "data/procobj.dat" ).ToArray() ) : new ProcObjFile();

				GrassModel Load( string file )
				{
					var dff = DffFile.Parse( fs.ReadAllBytes( $"models/grass/{file}" ).ToArray() );
					var atomic = dff.Atomics.Count > 0 ? dff.Atomics[0] : throw new InvalidDataException( $"{file}: sin atómicos" );
					var g = dff.Geometries[atomic.GeometryIndex];
					var tris = g.RenderTriangles();
					var uv = g.TexCoords.Count > 0 ? g.TexCoords[0] : new RwV2[g.VertexCount];
					var idx = new List<int>();
					foreach ( var t in tris )
					{
						idx.Add( t.V0 );
						idx.Add( GtaSpaceSbox.FlipWinding ? t.V2 : t.V1 );
						idx.Add( GtaSpaceSbox.FlipWinding ? t.V1 : t.V2 );
					}
					return new GrassModel { Positions = g.Positions.ToArray(), Uvs = uv.ToArray(), Indices = idx.ToArray() };
				}

				var g01 = Load( "grass0_1.dff" );
				var g02 = Load( "grass0_2.dff" );
				var g03 = Load( "grass0_3.dff" );
				var g04 = Load( "grass0_4.dff" );
				var g11 = Load( "grass1_1.dff" );
				_modelTabs = new[] { new[] { g01, g02, g03, g04 }, new[] { g01, g11, g01, g11 } };
				Log.Info( $"[gtasa] plantas: {_plants.Rows} filas de plants.dat ({_plants.Surfaces.Count} superficies), {_procObjs.Defs.Count} de procobj.dat; {sw.ElapsedMilliseconds} ms" );
			}
			catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException )
			{
				Log.Warning( $"[gtasa] plantas: no se pudieron leer los datos: {e.Message}" );
				_plants = null;
				_modelTabs = null;
			}
		}
	}
}
