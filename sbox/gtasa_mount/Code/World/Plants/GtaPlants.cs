using GtaSa.Formats;
using GtaSa.Formats.Col;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;
using GtaSa.Formats.Plants;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// Vegetación procedural de San Andreas (tarea 02l): hierba y plantas por la superficie de la colisión (<c>plants.dat</c>, <c>CPlantMgr</c> +
/// <c>CGrassRenderer</c>) y objetos procedurales (<c>procobj.dat</c>, <c>ProcObjectMan_c</c>: cactus, arbustos, rocas). Detalle y diferencias
/// con el juego en docs/vegetacion.md.
/// <list type="bullet">
/// <item><b>Qué hace el juego:</b> cada cuadro recorre los triángulos de colisión de los edificios cercanos (hasta 40 entidades a 340 m, hasta 256
/// triángulos a 100 m) cuya superficie crea plantas u objetos, y dibuja sobre cada triángulo <c>área × densidad</c> copias de modelos de hierba
/// (<c>models/grass/</c>) con la textura y el color de <c>plants.dat</c>, con el alfa desvanecido entre 60 y 80 m.</item>
/// <item><b>Aquí:</b> un hilo de trabajo mantiene las fuentes (COL de las instancias cercanas, <see cref="PlantField"/>), junta los triángulos y arma
/// los vértices de todas las plantas; el hilo principal los sube a 8 mallas (ranura × textura). Se rearma al moverse la cámara
/// <see cref="RebuildDistance"/> metros. El color lleva la luz de la superficie (<c>tColLighting</c> día/noche) y el shader del mundo mezcla con el
/// balance día/noche. El viento (<c>CalculateWindBending</c>) inclina las plantas con una actualización de vértices a baja frecuencia.</item>
/// <item><b>Objetos:</b> los de <c>procobj.dat</c> salen en un anillo de 80–100 m (la distancia mínima del juego) como entidades reales con su
/// colisión, y se quitan cuando su triángulo sale de los 100 m.</item>
/// </list>
/// Todo local a cada cliente (no se guarda ni va por red).
/// </summary>
[Title( "GTA SA: vegetación procedural" ), Category( "GTA SA" ), Icon( "grass" )]
public sealed class GtaPlants : Component
{
	/// <summary>Calidad de efectos del juego (<c>Fx_c::GetFxQuality</c>): Low = sin plantas; Medium = la mitad de distancia. La 02k la enlaza con el menú de opciones.</summary>
	[Property] public PlantScatter.FxQuality Quality { get; set; } = PlantScatter.FxQuality.High;

	[Property] public bool Grass { get; set; } = true;
	[Property] public bool Objects { get; set; } = true;
	[Property] public bool AnimateWind { get; set; } = true;

	/// <summary>Multiplica el alfa de <c>plants.dat</c> (1 = el del juego). Solo para depurar y comparar con el juego.</summary>
	[Property, Range( 0f, 8f )] public float AlphaScale { get; set; } = 1f;

	/// <summary>Cuánto se mueve la cámara (m) antes de armar de nuevo las plantas.</summary>
	[Property, Range( 1f, 30f )] public float RebuildDistance { get; set; } = 4f;

	/// <summary>Tiempo mínimo entre dos armados (s).</summary>
	[Property] public float MinRebuildInterval { get; set; } = 0.25f;

	/// <summary>Objetos procedurales que se crean por cuadro.</summary>
	[Property] public int ObjectsPerFrame { get; set; } = 4;

	// --- Estado (solo lectura: pruebas, log) ---
	public int PlantCount { get; private set; }
	public int TriangleCount { get; private set; }
	public int SourceCount { get; private set; }
	public int ObjectCount => _objectGos.Count;
	public int PendingObjects => _pendingObjects.Count;
	public int Builds { get; private set; }
	public float BuildMilliseconds { get; private set; }
	public float ApplyMilliseconds { get; private set; }
	public float WindBending { get; private set; }
	/// <summary>La planta más cercana a la cámara del último armado (s&amp;box, pulgadas): para pruebas y capturas. <c>Vector3.Zero</c> si no hay.</summary>
	public Vector3 NearestPlantSbox { get; private set; }

	const int MaxPlants = 14000;
	const int MaxObjects = 300;
	/// <summary>Las 8 mallas: ranura (juego de texturas 0/1) × textura (0..3).</summary>
	const int GroupCount = 8;

	GtaWorldStreamer _world;
	GameObject _root;
	readonly PlantGroup[] _groups = new PlantGroup[GroupCount];
	Task _building;
	RwV3 _lastBuildCam;
	bool _hasBuilt;
	TimeSince _sinceBuild;
	TimeSince _sinceWind;
	float _lastWind = float.NaN;
	int _lastArea = -1;
	PlantScatter.FxQuality _lastQuality;
	float _lastAlphaScale = 1f;
	ushort _windSeed;
	int _windCalls;
	System.Random _random = new( 12345 );

	// Fuentes (solo las toca el hilo de trabajo del armado, uno a la vez).
	readonly Dictionary<int, PlantSource> _sources = new();
	readonly Dictionary<string, ColModel> _friendlyCols = new( StringComparer.OrdinalIgnoreCase );
	readonly HashSet<string> _notFriendly = new( StringComparer.OrdinalIgnoreCase );
	Dictionary<string, int> _modelIds;

	// Objetos procedurales (hilo principal).
	sealed class TriState { public List<GameObject> Objects = new(); public bool Created; }
	readonly Dictionary<long, TriState> _procTris = new();
	readonly List<(long Key, ProcPlacement P, int ModelId)> _pendingObjects = new();
	readonly List<GameObject> _objectGos = new();
	readonly Dictionary<string, Model> _procModels = new( StringComparer.OrdinalIgnoreCase );
	readonly HashSet<string> _procModelLoading = new( StringComparer.OrdinalIgnoreCase );

	sealed class Build
	{
		public readonly PlantGroupData[] Groups = new PlantGroupData[GroupCount];
		public List<PlantTri> Tris;
		public int Sources, Plants;
		public Vector3 Nearest;
		public float NearestDist = float.MaxValue;
		public float Ms;
	}

	protected override void OnDestroy()
	{
		if ( _root.IsValid() ) _root.Destroy();
		_root = null;
		_objectGos.Clear();
		_procTris.Clear();
	}

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor ) return;
		_world ??= Scene.GetAllComponents<GtaWorldStreamer>().FirstOrDefault();
		if ( _world == null || !_world.SceneLoaded || _world.Layout == null || _world.Map == null ) return;
		var data = GtaPlantsData.Plants;
		if ( data == null ) return;

		if ( !_root.IsValid() )
		{
			_root = new GameObject( GameObject, true, "Plantas (02l)" );
			_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			for ( var i = 0; i < GroupCount; i++ ) _groups[i] = new PlantGroup( _root, i );
		}

		// Interiores: el juego no recorre plantas allí (sin superficies que las creen); se apagan.
		if ( _world.Area != 0 )
		{
			ClearAll();
			_lastArea = _world.Area;
			return;
		}
		if ( _lastArea != 0 ) { _lastArea = 0; _hasBuilt = false; }

		var cam = CameraGta();
		if ( _building == null || _building.IsCompleted )
		{
			var due = !_hasBuilt || Quality != _lastQuality || AlphaScale != _lastAlphaScale || Distance( cam, _lastBuildCam ) >= RebuildDistance;
			if ( due && (!_hasBuilt || _sinceBuild >= MinRebuildInterval) )
			{
				_lastQuality = Quality;
				_lastAlphaScale = AlphaScale;
				_lastBuildCam = cam;
				_hasBuilt = true;
				_sinceBuild = 0;
				_building = BuildAsync( cam, Quality, Grass && Quality != PlantScatter.FxQuality.Low, Objects, AlphaScale );
			}
		}

		if ( Objects ) SpawnPending();
		UpdateWind();
	}

	RwV3 CameraGta()
	{
		var camera = Scene.Camera;
		if ( camera.IsValid() && _world.FollowingCamera ) return GtaSpaceSbox.ToGta( camera.WorldPosition );
		var s = _world.SpawnGta;
		return new RwV3( s.x, s.y, s.z + 1.6f );
	}

	static float Distance( RwV3 a, RwV3 b ) => MathF.Sqrt( (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) );

	void ClearAll()
	{
		foreach ( var g in _groups ) g?.Clear();
		foreach ( var key in _procTris.Keys.ToList() ) RemoveTri( key );
		_pendingObjects.Clear();
		PlantCount = 0;
		TriangleCount = 0;
	}

	// ------------------------------------------------------------------ armado (hilo de trabajo)

	async Task BuildAsync( RwV3 cam, PlantScatter.FxQuality quality, bool grass, bool objects, float alphaScale )
	{
		Build result = null;
		try
		{
			var layout = _world.Layout;
			var map = _world.Map;
			var fs = GtaSaMount.Current?.FileSystem;
			var table = GtaSurfaces.Table;
			var plants = GtaPlantsData.Plants;
			if ( fs == null || table == null || plants == null ) return;
			await GameTask.WorkerThread();
			var sw = System.Diagnostics.Stopwatch.StartNew();
			result = new Build();

			RefreshSources( cam, layout, map, fs, table );
			var near = PlantField.NearSources( _sources.Values.Where( s => s != null ), cam );
			result.Sources = near.Count;
			var tris = PlantField.Collect( near, cam, table, plants );
			result.Tris = tris;
			if ( grass ) FillGroups( result, tris, cam, quality, alphaScale );
			result.Ms = (float)sw.Elapsed.TotalMilliseconds;
		}
		catch ( Exception e ) when ( e is IOException or InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException )
		{
			Log.Warning( $"[gtasa] plantas: {e.Message}" );
			result = null;
		}
		await GameTask.MainThread();
		if ( result == null || !this.IsValid() || _world == null || _world.Area != 0 ) return;
		Apply( result, objects );
	}

	void RefreshSources( RwV3 cam, WorldLayout layout, MapData map, BaseFileSystem fs, SurfaceTable table )
	{
		// Quita lo que quedó lejos (la caché del juego cambia sus 40 entradas igual).
		const float keep = PlantScatter.ProcObjectsMaxDistance * 2f;
		foreach ( var key in _sources.Keys.ToList() )
		{
			var p = layout.Position[key];
			if ( MathF.Abs( p.X - cam.X ) > keep + 300f || MathF.Abs( p.Y - cam.Y ) > keep + 300f ) _sources.Remove( key );
		}

		// Instancias cuyo sector toca el cuadro de 340 m alrededor de la cámara.
		var r = PlantScatter.ProcObjectsMaxDistance;
		int sx0 = Math.Clamp( WorldLayout.SectorX( cam.X - r ), 0, WorldLayout.Sectors - 1 ), sx1 = Math.Clamp( WorldLayout.SectorX( cam.X + r ), 0, WorldLayout.Sectors - 1 );
		int sy0 = Math.Clamp( WorldLayout.SectorX( cam.Y - r ), 0, WorldLayout.Sectors - 1 ), sy1 = Math.Clamp( WorldLayout.SectorX( cam.Y + r ), 0, WorldLayout.Sectors - 1 );
		var items = layout.SectorItems;
		for ( var sy = sy0; sy <= sy1; sy++ )
			for ( var sx = sx0; sx <= sx1; sx++ )
			{
				layout.SectorRange( sx, sy, out var start, out var end );
				for ( var k = start; k < end; k++ )
				{
					var i = items[k];
					if ( _sources.ContainsKey( i ) || !layout.Included[i] || layout.BigBuilding[i] ) continue;
					var mi = map.Instances[i];
					// Solo edificios con modelo de objeto "atómico" (CBuilding con CAtomicModelInfo): no tobj ni anim.
					if ( mi.Def == null || mi.Def.Kind != IdeObjectKind.Object ) { _sources[i] = null; continue; }
					var model = mi.Def.Model;
					if ( _notFriendly.Contains( model ) ) { _sources[i] = null; continue; }
					if ( !_friendlyCols.TryGetValue( model, out var col ) )
					{
						col = ColIndex.Read( fs, model );
						if ( col == null || !PlantField.IsPlantFriendly( table, col.Triangles.Select( t => t.Material ) ) ) { _notFriendly.Add( model ); _sources[i] = null; continue; }
						_friendlyCols[model] = col;
					}
					_sources[i] = PlantField.BuildSource( i, col, table, mi.Inst.Pos, WorldRules.EntityRotation( mi.Inst ) );
				}
			}
	}

	void FillGroups( Build b, List<PlantTri> tris, RwV3 cam, PlantScatter.FxQuality quality, float alphaScale )
	{
		var farDist = PlantScatter.FarDistFor( quality );
		var scratch = new List<PlantInstance>();
		var wind = float.IsNaN( _lastWind ) ? 0f : _lastWind;
		var inches = GtaSpace.MetersToInches;
		foreach ( var tri in tris )
		{
			if ( !tri.CreatesPlants || tri.Prop == null ) continue;
			var camDist = (cam - tri.Center).Length;
			if ( camDist > farDist + 20f ) continue;
			var models = GtaPlantsData.ModelsForSlot( tri.Prop.SlotId );
			if ( models == null ) continue;
			for ( var k = 0; k < 3; k++ )
			{
				var d = tri.Prop.Plants[k];
				if ( d.ModelId == PlantData.NoModel || d.ModelId >= models.Length || tri.Num( k ) == 0 ) continue;
				PlantScatter.BaseColor( d, camDist, farDist, out var r, out var g, out var bl, out var a );
				if ( a == 0 ) continue;
				if ( alphaScale != 1f ) a = (byte)Math.Clamp( a * alphaScale, 0f, 255f );
				scratch.Clear();
				PlantScatter.Generate( tri, k, cam, scratch );
				var model = models[d.ModelId];
				var gi = ((tri.Prop.SlotId & 1) << 2) | (d.UvOffset & 3);
				var gd = b.Groups[gi] ??= new PlantGroupData();
				// APROXIMACIÓN: el juego mezcla con alfa 40-50 y la luz de la superficie (5-7/15) oscurece el verde sobre un suelo claro; aquí se
				// recorta por alfa (opaco), así que la luz se levanta hacia 1 para que no salga casi negra.
				float day = 0.5f + 0.5f * tri.DayLight, night = 0.5f + 0.5f * tri.NightLight;
				var dayColor = new Color32( (byte)(r * day), (byte)(g * day), (byte)(bl * day), a );
				var nightColor = new Vector4( r * night / 255f, g * night / 255f, bl * night / 255f, a / 255f );
				foreach ( var p in scratch )
				{
					if ( b.Plants >= MaxPlants ) return;
					b.Plants++;
					var pd = (p.Pos - cam).Length;
					if ( pd < b.NearestDist ) { b.NearestDist = pd; b.Nearest = GtaSpaceSbox.ToSbox( p.Pos ); }
					var baseIndex = gd.Verts.Count;
					for ( var v = 0; v < model.Positions.Length; v++ )
					{
						var lp = model.Positions[v];
						// RwFrame: right = (sxy,0,0), up = (0,sxy,0), at = (bend,bend,sz).
						var pos = GtaSpaceSbox.ToSbox( new RwV3( p.Pos.X + lp.X * p.ScaleXY, p.Pos.Y + lp.Y * p.ScaleXY, p.Pos.Z + lp.Z * p.ScaleZ ) );
						var k2 = lp.Z * p.WindFactor * inches;
						gd.BaseX.Add( pos.x );
						gd.BaseY.Add( pos.y );
						gd.WindK.Add( k2 );
						gd.Verts.Add( new GtaModelVertex
						{
							Position = new Vector3( pos.x + wind * k2, pos.y + wind * k2, pos.z ),
							Normal = Vector3.Up,
							Tangent = new Vector4( 1, 0, 0, 1 ),
							TexCoord = GtaSpaceSbox.UvToSbox( model.Uvs[v] ),
							Color = dayColor,
							Night = nightColor,
						} );
					}
					foreach ( var idx in model.Indices ) gd.Indices.Add( baseIndex + idx );
				}
			}
		}
	}

	// ------------------------------------------------------------------ aplicar (hilo principal)

	void Apply( Build b, bool objects )
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();
		for ( var i = 0; i < GroupCount; i++ )
		{
			var gd = b.Groups[i];
			if ( gd == null || gd.Verts.Count == 0 ) { _groups[i].Clear(); continue; }
			_groups[i].Update( gd, GtaPlantsData.MaterialFor( i >> 2, i & 3 ) );
		}
		PlantCount = b.Plants;
		NearestPlantSbox = b.NearestDist < float.MaxValue ? b.Nearest : Vector3.Zero;
		TriangleCount = b.Tris?.Count ?? 0;
		SourceCount = b.Sources;
		BuildMilliseconds = b.Ms;
		Builds++;
		if ( objects && b.Tris != null ) UpdateObjectTris( b.Tris );
		ApplyMilliseconds = (float)sw.Elapsed.TotalMilliseconds;
	}

	// ------------------------------------------------------------------ viento

	void UpdateWind()
	{
		if ( !AnimateWind || PlantCount == 0 || _sinceWind < 0.15f ) return;
		_sinceWind = 0;
		var weather = GtaTimeOfDay.Current?.GameWeather;
		var wind = weather?.Wind ?? 0f;
		// RandomSeed cambia cada dos llamadas (CPlantMgr::CalculateWindBending).
		if ( (_windCalls++ & 1) == 0 ) _windSeed = (ushort)_random.Next( 0, 0x8000 );
		var timeMs = (uint)(Time.Now * 1000.0);
		var bend = PlantScatter.WindBending( wind, timeMs, _windSeed );
		WindBending = bend;
		if ( !float.IsNaN( _lastWind ) && MathF.Abs( bend - _lastWind ) < 0.0004f ) return;
		_lastWind = bend;
		foreach ( var g in _groups ) g?.ApplyWind( bend );
	}

	// ------------------------------------------------------------------ objetos procedurales

	static long TriKey( PlantTri t ) => ((long)t.SourceKey << 32) | (uint)t.Index;

	void UpdateObjectTris( List<PlantTri> tris )
	{
		var data = GtaPlantsData.ProcObjs;
		if ( data == null || data.Defs.Count == 0 ) return;
		var cam = _lastBuildCam;
		_modelIds ??= BuildModelIds();

		var alive = new HashSet<long>();
		foreach ( var t in tris ) if ( t.CreatesObjects ) alive.Add( TriKey( t ) );
		foreach ( var key in _procTris.Keys.ToList() )
			if ( !alive.Contains( key ) ) RemoveTri( key );

		var placements = new List<ProcPlacement>();
		foreach ( var t in tris )
		{
			if ( !t.CreatesObjects ) continue;
			var key = TriKey( t );
			if ( !_procTris.TryGetValue( key, out var state ) ) _procTris[key] = state = new TriState();
			if ( state.Created ) continue;
			// ProcessTriangleAdded se reintenta en cada actualización hasta que algo se crea (RemoveLocTris).
			placements.Clear();
			foreach ( var def in data.Defs )
			{
				if ( def.SurfaceId != t.SurfaceId || !_modelIds.TryGetValue( def.Model, out var id ) ) continue;
				ProcObjects.Place( t, def, id, cam, placements );
			}
			if ( placements.Count == 0 ) continue;
			state.Created = true;
			foreach ( var p in placements ) _pendingObjects.Add( (key, p, _modelIds[p.Def.Model]) );
		}
	}

	Dictionary<string, int> BuildModelIds()
	{
		var d = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		foreach ( var o in _world.Map.Objects.Values ) d[o.Model] = o.Id;
		return d;
	}

	void RemoveTri( long key )
	{
		if ( !_procTris.Remove( key, out var state ) ) return;
		foreach ( var go in state.Objects )
		{
			_objectGos.Remove( go );
			if ( go.IsValid() ) go.Destroy();
		}
		_pendingObjects.RemoveAll( p => p.Key == key );
	}

	void SpawnPending()
	{
		var made = 0;
		for ( var i = 0; i < _pendingObjects.Count && made < ObjectsPerFrame; )
		{
			var (key, p, _) = _pendingObjects[i];
			if ( !_procTris.TryGetValue( key, out var state ) ) { _pendingObjects.RemoveAt( i ); continue; }
			var name = p.Def.Model;
			if ( !_procModels.TryGetValue( name, out var model ) )
			{
				if ( _procModelLoading.Add( name ) ) _ = LoadProcModel( name );
				i++;
				continue;
			}
			_pendingObjects.RemoveAt( i );
			if ( model == null || _objectGos.Count >= MaxObjects || !_root.IsValid() ) continue;

			// ProcSurfaceInfo_c::AddObject: pie del modelo (mínimo Z de la caja del COL) sobre la superficie + ZOffset.
			var minZ = ColIndex.Bounds( name )?.Min.Z ?? 0f;
			var posGta = p.Aligned ? p.Pos + p.Normal * (p.OffsetZ - minZ) : new RwV3( p.Pos.X, p.Pos.Y, p.Pos.Z + p.OffsetZ - minZ );
			if ( p.ScaleXY != 1f || p.ScaleZ != 1f ) posGta = new RwV3( posGta.X, posGta.Y, posGta.Z - (minZ * p.ScaleZ - minZ) );
			Rotation rot;
			if ( p.Aligned )
			{
				var rv = new RwV3( MathF.Cos( p.Rotation ), MathF.Sin( p.Rotation ), 0f );
				var fwd = RwV3.Cross( p.Normal, rv );
				var len = fwd.Length;
				var right = len > 1e-5f ? RwV3.Cross( fwd * (1f / len), p.Normal ) : new RwV3( 1, 0, 0 );
				rot = Rotation.LookAt( new Vector3( right.X, right.Y, right.Z ), new Vector3( p.Normal.X, p.Normal.Y, p.Normal.Z ) );
			}
			else rot = Rotation.FromYaw( p.Rotation * 180f / MathF.PI );

			var go = new GameObject( _root, true, name );
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.Tags.Add( "world" );
			go.WorldPosition = GtaSpaceSbox.ToSbox( posGta );
			go.WorldRotation = rot;
			go.WorldScale = new Vector3( p.ScaleXY, p.ScaleXY, p.ScaleZ );
			var renderer = go.AddComponent<ModelRenderer>();
			renderer.Model = model;
			if ( model.Physics != null )
			{
				var collider = go.AddComponent<ModelCollider>();
				collider.Model = model;
				collider.Static = true;
			}
			state.Objects.Add( go );
			_objectGos.Add( go );
			made++;
		}
	}

	async Task LoadProcModel( string name )
	{
		var model = await Model.LoadAsync( GtaMap.ModelPath( name ) );
		await GameTask.MainThread();
		if ( !this.IsValid() ) return;
		if ( model == null || model.IsError )
		{
			Log.Warning( $"[gtasa] plantas: no cargó {GtaMap.ModelPath( name )}" );
			_procModels[name] = null;
		}
		else _procModels[name] = model;
	}
}

/// <summary>Vértices de un grupo (ranura × textura) listos para subir, con lo que hace falta para el viento.</summary>
sealed class PlantGroupData
{
	public readonly List<GtaModelVertex> Verts = new();
	public readonly List<int> Indices = new();
	/// <summary>Posición base (sin viento) en X/Y y desplazamiento por unidad de viento (z local × factor, en pulgadas).</summary>
	public readonly List<float> BaseX = new(), BaseY = new(), WindK = new();
}

/// <summary>Una malla dinámica de plantas (como <c>DynamicMesh</c> del agua, con vértices de modelo del mundo).</summary>
sealed class PlantGroup
{
	readonly GameObject _go;
	readonly ModelRenderer _renderer;
	Mesh _mesh;
	int _vertexCapacity, _indexCapacity;
	PlantGroupData _data;
	Material _material;

	public PlantGroup( GameObject parent, int index )
	{
		_go = new GameObject( parent, true, $"Plantas {index >> 2}/{index & 3}" );
		_go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		_renderer = _go.AddComponent<ModelRenderer>();
		_renderer.Enabled = false;
	}

	public void Clear()
	{
		_data = null;
		if ( _renderer.IsValid() && _renderer.Enabled ) _renderer.Enabled = false;
	}

	public void Update( PlantGroupData data, Material material )
	{
		if ( !_renderer.IsValid() ) return;
		_data = data;
		var verts = data.Verts;
		var indices = data.Indices;
		BBox bounds = default;
		for ( var i = 0; i < verts.Count; i++ ) bounds = i == 0 ? new BBox( verts[i].Position, verts[i].Position ) : bounds.AddPoint( verts[i].Position );
		bounds = new BBox( bounds.Mins - Vector3.One * 40f, bounds.Maxs + Vector3.One * 40f );

		if ( _mesh == null || material != _material || verts.Count > _vertexCapacity || indices.Count > _indexCapacity )
		{
			_material = material;
			_vertexCapacity = Math.Max( 1024, verts.Count * 3 / 2 );
			_indexCapacity = Math.Max( 3072, indices.Count * 3 / 2 );
			var pad = new List<GtaModelVertex>( verts );
			while ( pad.Count < _vertexCapacity ) pad.Add( default );
			var idx = new List<int>( indices );
			while ( idx.Count < _indexCapacity ) idx.Add( 0 );
			_mesh = new Mesh( material );
			_mesh.CreateVertexBuffer( pad.Count, pad );
			_mesh.CreateIndexBuffer( idx.Count, idx );
			_mesh.SetIndexRange( 0, indices.Count );
			_mesh.Bounds = bounds;
			_renderer.Model = Model.Builder.WithName( $"gtasa/plants/{_go.Name}" ).AddMesh( _mesh ).Create();
		}
		else
		{
			_mesh.SetVertexBufferData( verts, 0 );
			_mesh.SetIndexBufferData( indices, 0 );
			_mesh.SetIndexRange( 0, indices.Count );
			_mesh.Bounds = bounds;
		}
		if ( !_renderer.Enabled ) _renderer.Enabled = true;
	}

	/// <summary>Inclina las plantas con el viento actual: <c>x, y += viento · z · factor</c> (la matriz de frame del juego tiene <c>at = (viento, viento, sz)</c>).</summary>
	public void ApplyWind( float bend )
	{
		var d = _data;
		if ( d == null || _mesh == null || d.Verts.Count == 0 ) return;
		var verts = d.Verts;
		for ( var i = 0; i < verts.Count; i++ )
		{
			var v = verts[i];
			var s = bend * d.WindK[i];
			v.Position = new Vector3( d.BaseX[i] + s, d.BaseY[i] + s, v.Position.z );
			verts[i] = v;
		}
		_mesh.SetVertexBufferData( verts, 0 );
	}
}
