using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;
using GtaSa.Formats.World;

namespace GtaSa.Mount;

/// <summary>
/// El mundo abierto de San Andreas con el streaming y los LOD del juego (tarea 02e, paso 2). Cada cuadro hace lo que
/// <c>CRenderer::ConstructRenderList</c> + <c>CStreaming::Update</c> con <see cref="WorldScanner"/> (port en la biblioteca,
/// validado sin editor con <c>GtaSaTool world-stream</c>) y aplica el resultado:
/// <list type="bullet">
/// <item><b>Objetos</b>: uno por instancia (<c>CEntity</c> con <c>RwObject</c>), en su posición, con el modelo del mount en un
/// <c>ModelRenderer</c> y, si no es un edificio grande (LOD), un <c>ModelCollider</c> estático. Se crean cuando el juego crearía
/// su <c>RwObject</c> (modelo cargado y cerca) y se destruyen cuando deja de recorrerlas; el renderer se prende solo si
/// el juego la dibuja en el cuadro (detalle ↔ LOD).</item>
/// <item><b>Modelos</b>: un cargador asíncrono, un modelo a la vez, el pedido más cercano primero, con presupuesto en el hilo
/// principal (<see cref="MainThreadBudgetMs"/>, <c>LECCIONES_NFSC.md</c> §4.1). Caché por modelo con LRU y el tope de memoria
/// del juego (<see cref="StreamingMemory"/>, 50 MB de tamaños del IMG).</item>
/// <item><b>Carga de la escena</b>: como <c>CStreaming::LoadScene</c>, durante la pantalla de carga
/// (<see cref="ISceneLoadingEvents.OnLoad(Scene, SceneLoadOptions, LoadingContext)"/>, que Sandbox espera) se cargan los
/// edificios grandes que se ven desde el punto de aparición y los modelos de alrededor, y se crean sus objetos: el suelo con
/// colisión está antes de soltar al jugador.</item>
/// <item>Sigue a la cámara de la escena (<c>TheCamera</c>). La distancia de dibujo sale del timecyc de
/// <see cref="GtaTimeOfDay"/> (<c>FarClip</c>, <c>LodDistMult</c>) y del campo de visión de la cámara.</item>
/// </list>
/// Objetos locales a cada cliente: no se guardan ni van por red. Etiqueta <c>world</c>.
/// </summary>
[Title( "GTA SA: mundo (streaming)" ), Category( "GTA SA" ), Icon( "public" )]
public sealed class GtaWorldStreamer : Component, ISceneLoadingEvents
{
	/// <summary>Punto de <c>LoadScene</c> (el de aparición) en metros del juego.</summary>
	[Property] public Vector3 SpawnGta { get; set; }

	/// <summary>Distancia de dibujo del menú del juego (0,925 a 1,8; por defecto 1,2).</summary>
	[Property, Range( 0.925f, 1.8f )] public float MenuDrawDistance { get; set; } = WorldVisibility.DefaultMenuDrawDistance;

	/// <summary>Tiempo del hilo principal por cuadro para armar modelos (ms) antes de ceder.</summary>
	[Property] public float MainThreadBudgetMs { get; set; } = 6f;

	/// <summary>Tiempo del hilo principal por cuadro para crear objetos (ms).</summary>
	[Property] public float CreateBudgetMs { get; set; } = 3f;

	// --- Estado (solo lectura: pruebas, log, Borealis) ---
	public bool SceneLoaded { get; private set; }
	public int Drawn { get; private set; }
	public int LodsDrawn { get; private set; }
	public int Objects => _objects.Count;
	public int ModelsLoaded => _models.Count;
	public int Pending => _pending.Count;
	public float MemoryMegabytes => (_memory?.Used ?? 0) / 1048576f;
	public float ScanMilliseconds { get; private set; }
	public float ApplyMilliseconds { get; private set; }
	/// <summary>El modelo que más tardó en cargarse (ms de reloj, desde que se pide hasta que está) y cuál.</summary>
	public float SlowestModelMilliseconds { get; private set; }
	public string SlowestModel { get; private set; }
	public WorldLayout Layout => _layout;
	/// <summary>¿Ya sigue a la cámara de la escena? Hasta que llega al punto de aparición sigue en él (ver <see cref="CameraState"/>).</summary>
	public bool FollowingCamera { get; private set; }
	/// <summary>El recorrido del último cuadro (pruebas: <see cref="WorldScanner.CountHoles"/>).</summary>
	public WorldScanner Scanner => _scanner;
	/// <summary>Área actual (<c>CGame::currArea</c>): 0 = San Andreas, otro = un interior (02j, <see cref="SwitchAreaAsync"/>).</summary>
	public int Area { get; private set; }
	/// <summary>Mapa leído (02j: las entradas/salidas salen de sus IPL), o null hasta que cargue la escena.</summary>
	public MapData Map => _map;

	Task _scene, _loader;
	RealTimeSince _sinceLoaded;
	LoadingContext _loading;
	MapData _map;
	WorldLayout _layout;
	WorldScanner _scanner;
	StreamingMemory _memory;
	GameObject _root;
	readonly Dictionary<int, Model> _models = new();      // id del IDE → modelo (null: no cargó)
	readonly Dictionary<int, int> _modelRefs = new();     // m_nRefCount: objetos vivos por modelo
	readonly Dictionary<int, float> _pending = new();     // pedidos sin cargar → prioridad
	readonly Dictionary<int, Entity> _objects = new();    // instancia → objeto
	readonly List<int> _toCreate = new(), _toDestroy = new();
	readonly HashSet<int> _drawSet = new();
	int _frame;
	Func<int, bool> _isLoaded;
	// 02j: un WorldLayout por área (el del mundo abierto y los de los interiores que se visitaron) y la cámara forzada tras un cambio.
	readonly Dictionary<int, WorldLayout> _layouts = new();
	RwV3 _forceGta;
	float _forceUntil;

	sealed class Entity
	{
		public GameObject Go;
		public ModelRenderer Renderer;
		public int Model;
		public int Wanted;
		public bool Drawn;
	}

	Task ISceneLoadingEvents.OnLoad( Scene scene, SceneLoadOptions options, LoadingContext context )
	{
		if ( scene.IsEditor ) return Task.CompletedTask;
		_loading = context;
		return EnsureScene();
	}

	protected override void OnStart()
	{
		// También si el componente se agregó a una escena ya cargada (sin OnLoad).
		EnsureScene();
	}

	protected override void OnDestroy()
	{
		// Carga cancelada o escena descargada a mitad: que no quede una compilación de shader colgando (MountShader).
		if ( !SceneLoaded )
		{
			WorldShader.CancelPending();
			SkyShader.CancelPending();
			WaterShader.CancelPending();
		}
		if ( _root.IsValid() ) _root.Destroy();
		_root = null;
		_objects.Clear();
		_models.Clear();
	}

	protected override void OnUpdate()
	{
		if ( !SceneLoaded || _scanner == null ) return;
		var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		_scanner.Scan( CameraState(), _isLoaded );
		var t1 = System.Diagnostics.Stopwatch.GetTimestamp();
		Apply( CreateBudgetMs );
		ScanMilliseconds = (float)System.Diagnostics.Stopwatch.GetElapsedTime( t0, t1 ).TotalMilliseconds;
		ApplyMilliseconds = (float)System.Diagnostics.Stopwatch.GetElapsedTime( t1 ).TotalMilliseconds;
	}

	/// <summary>
	/// API para la 02i (<see cref="GtaCoronas"/>): recorre las entidades que el juego dibuja este cuadro (la lista de render, donde
	/// el juego llama a <c>CEntity::PreRender</c> → <c>ProcessLightsForEntity</c>) con su índice de instancia, el nombre de su modelo y su
	/// transformación de s&amp;box.
	/// </summary>
	public void ForEachDrawn( Action<int, string, Transform> visit )
	{
		if ( _scanner == null || _map == null ) return;
		foreach ( var i in _scanner.Render )
			if ( _objects.TryGetValue( i, out var e ) && e.Go.IsValid() ) visit( i, _map.Instances[i].Def.Model, e.Go.WorldTransform );
	}

	Task EnsureScene() => _scene ??= LoadSceneAsync();

	// ------------------------------------------------------------------ LoadScene

	async Task LoadSceneAsync()
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();
		// OnLoad llega mientras la escena aún se está deserializando: las propiedades todavía tienen sus valores por defecto
		// (visto en el editor 26.12.11). Se cede una vez antes de leerlas.
		await GameTask.DelayRealtime( 1 );
		await GameTask.MainThread();
		SetTitle( "San Andreas: leyendo el mapa" );
		_map = await GtaMap.LoadAsync();
		await GameTask.MainThread();
		if ( _map == null || !this.IsValid() ) return;

		await GameTask.WorkerThread();
		var layout = new WorldLayout( _map, WorldRules.AreaNormalWorld, ColIndex.Bounds );
		await GameTask.MainThread();
		if ( !this.IsValid() ) return;
		_layout = layout;
		_layouts[WorldRules.AreaNormalWorld] = layout;
		_scanner = new WorldScanner( layout );
		_memory = new StreamingMemory();
		_isLoaded = _models.ContainsKey;
		Log.Info( $"[gtasa] mundo: {layout.BigBuildings} edificios grandes, LinkLods desenganchó {layout.UnlinkedTextChildren} y puso {layout.ModelsTo400} modelos a 400, " +
			$"{layout.ColFromChild} LOD con la colisión del hijo, {layout.WithoutBounds} sin COL; en {sw.ElapsedMilliseconds} ms" );

		_root = new GameObject( GameObject, true, "Mundo (02e)" );
		_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;

		// Los modelos esperan al shader del mundo (DffModelLoader): se dice en la pantalla de carga, la primera vez tarda.
		if ( WorldShader.Current == null )
		{
			SetTitle( "San Andreas: compilando el shader del mundo (la primera vez tarda)" );
			var shaderSw = System.Diagnostics.Stopwatch.StartNew();
			await WorldShader.LoadAsync();
			await GameTask.MainThread();
			if ( !this.IsValid() ) return;
			Log.Info( $"[gtasa] mundo: esperó {shaderSw.ElapsedMilliseconds} ms al shader del mundo" );
		}

		// CStreaming::LoadScene: RequestBigBuildings + AddModelsToRequestList, LoadAllRequestedModels, InstanceLoadedModels.
		var cam = CameraState( SpawnGta );
		_scanner.LoadSceneRequests( cam, _isLoaded );
		var requests = _scanner.Requests.OrderBy( r => r.Value ).Select( r => r.Key ).ToList();
		var loadSw = System.Diagnostics.Stopwatch.StartNew();
		var slice = System.Diagnostics.Stopwatch.StartNew();
		for ( var k = 0; k < requests.Count; k++ )
		{
			await LoadModel( requests[k] );
			if ( !this.IsValid() ) return;
			if ( slice.Elapsed.TotalMilliseconds >= MainThreadBudgetMs )
			{
				SetTitle( $"San Andreas: cargando el mundo ({k + 1}/{requests.Count} modelos)" );
				await GameTask.DelayRealtime( 1 );
				await GameTask.MainThread();
				slice.Restart();
			}
		}
		var loadMs = loadSw.ElapsedMilliseconds;

		// Primer cuadro con la cámara en el spawn y todos los objetos creados (sin presupuesto: es la pantalla de carga).
		_scanner.Scan( cam, _isLoaded );
		Apply( float.MaxValue );
		SceneLoaded = true;
		_sinceLoaded = 0;
		Log.Info( $"[gtasa] mundo: LoadScene con {requests.Count} modelos en {loadMs} ms ({MemoryMegabytes:0.0} MB del juego), " +
			$"{_objects.Count} objetos, {Drawn} dibujados ({LodsDrawn} LOD); listo en {sw.ElapsedMilliseconds} ms" );
		_loader = LoaderLoop();
	}

	void SetTitle( string title )
	{
		if ( _loading != null ) _loading.Title = title;
	}

	// ------------------------------------------------------------------ cámara

	/// <summary>Distancia (horizontal, m) a la que la cámara tiene que llegar del punto de aparición para que se la siga.</summary>
	const float CameraArrivedRadius = 100f;
	/// <summary>Si la cámara no llega al punto de aparición en este tiempo (s), se la sigue igual (otro juego, otro spawn).</summary>
	const float CameraArrivedTimeout = 20f;

	/// <summary>
	/// <c>TheCamera</c> de este cuadro: la cámara de la escena (o el punto de aparición). En el juego la cámara está sobre el
	/// jugador desde el primer cuadro; en el cliente de s&amp;box, la de Sandbox se queda en otro lado hasta que aparece el
	/// jugador (unos segundos después de terminar la carga): mientras no llegue a menos de 100 m del punto de aparición (o
	/// pasen 20 s), se sigue usando el punto, para no tirar lo que cargó <c>LoadScene</c> (con la colisión bajo el jugador)
	/// justo antes de soltarlo. APROXIMACIÓN: <c>CDraw::ms_fFOV</c> es
	/// el campo de visión horizontal de una imagen 4:3 (el juego estira la imagen en panorámica); se saca del vertical de la
	/// cámara de s&amp;box (<c>FieldOfView</c> es horizontal) para que el multiplicador de LOD no cambie con la relación de aspecto.
	/// </summary>
	ScanCamera CameraState( Vector3? fixedGta = null )
	{
		var camera = Scene?.Camera;
		RwV3 posGta, forward;
		float fov = WorldVisibility.ReferenceFov;
		// 02j: justo después de cambiar de área la cámara de Sandbox sigue donde estaba unos cuadros: se usa el punto de destino.
		if ( fixedGta == null && Time.Now < _forceUntil ) fixedGta = new Vector3( _forceGta.X, _forceGta.Y, _forceGta.Z - 1.6f );
		if ( fixedGta == null && camera.IsValid() && !FollowingCamera )
		{
			var c = GtaSpaceSbox.ToGta( camera.WorldPosition );
			float dx = c.X - SpawnGta.x, dy = c.Y - SpawnGta.y;
			if ( dx * dx + dy * dy < CameraArrivedRadius * CameraArrivedRadius || _sinceLoaded > CameraArrivedTimeout )
			{
				FollowingCamera = true;
				Log.Info( $"[gtasa] mundo: la cámara llegó a ({c.X:0}, {c.Y:0}, {c.Z:0}) a los {(float)_sinceLoaded:0.0} s de cargar; desde ahora se la sigue" );
			}
		}
		if ( fixedGta == null && camera.IsValid() && FollowingCamera )
		{
			posGta = GtaSpaceSbox.ToGta( camera.WorldPosition );
			var f = camera.WorldRotation.Forward;
			forward = new RwV3( f.x, f.y, f.z );
			var aspect = Screen.Height > 0 ? Screen.Width / Screen.Height : 16f / 9f;
			var tanV = MathF.Tan( camera.FieldOfView.DegreeToRadian() * 0.5f ) / aspect;
			fov = (2f * MathF.Atan( tanV * 4f / 3f )).RadianToDegree();
		}
		else
		{
			var p = fixedGta ?? SpawnGta;
			posGta = new RwV3( p.x, p.y, p.z + 1.6f );
			forward = new RwV3( 1f, 0f, 0f );
		}

		// Antes del primer cuadro de GtaTimeOfDay (la carga de la escena) sus colores valen 0: como el juego antes de LoadScene,
		// FindFarClipForCoors en el punto; LodDistMult queda en 1 (ColourSet::ColourSet).
		var time = GtaTimeOfDay.Current;
		var ready = time != null && time.HasColours;
		var timecycLod = ready ? time.LodDistMult : 1f;
		var farClip = ready ? time.FarClipMeters : time?.FindFarClipForCoors( posGta ) ?? 800f;
		return new ScanCamera
		{
			Position = posGta,
			Forward = forward,
			FarClip = farClip,
			LodDistMultiplier = WorldVisibility.LodDistMultiplier( fov, MenuDrawDistance ),
			LowLodDistScale = WorldVisibility.LowLodDistScale( posGta.Z, timecycLod ),
			Hour = time?.Clock?.Hours ?? 12,
			NearGround = fixedGta != null || NearGround( posGta ),
		};
	}

	/// <summary><c>CStreaming::Update</c>: ¿está la cámara a menos de 50 m del suelo (lo estático con colisión)?</summary>
	bool NearGround( RwV3 posGta )
	{
		var from = GtaSpaceSbox.ToSbox( posGta );
		var to = from + Vector3.Down * GtaSpaceSbox.ToSbox( WorldVisibility.LodsOnlyAboveGround );
		return Scene.Trace.Ray( from, to ).WithTag( "world" ).Run().Hit;
	}

	// ------------------------------------------------------------------ interiores (02j)

	/// <summary>Segundos que, tras cambiar de área, se sigue el punto de destino en vez de la cámara (que Sandbox acerca al jugador).</summary>
	const float AreaSwitchHold = 1.5f;

	/// <summary>
	/// Cambia de área (<c>CGame::currArea</c>, <c>CEntryExit::TransitionFinished</c>): arma el <see cref="WorldLayout"/> del área
	/// (solo sus instancias y las del área 13), carga lo que pide <c>LoadScene</c> en <paramref name="posGta"/> con el mundo
	/// anterior todavía en pie y, en un solo paso, destruye los objetos de antes y crea los nuevos (la colisión del destino ya
	/// está cuando termina, para teletransportar al jugador sin que caiga). Los modelos cargados se conservan (LRU).
	/// </summary>
	public async Task<bool> SwitchAreaAsync( int area, Vector3 posGta )
	{
		if ( !SceneLoaded || _map == null || !this.IsValid() ) return false;
		await GameTask.MainThread();
		if ( !_layouts.TryGetValue( area, out var layout ) )
		{
			var map = _map;
			await GameTask.WorkerThread();
			layout = new WorldLayout( map, area, ColIndex.Bounds );
			await GameTask.MainThread();
			if ( !this.IsValid() ) return false;
			_layouts[area] = layout;
		}

		var scanner = new WorldScanner( layout );
		var cam = CameraState( posGta );
		scanner.LoadSceneRequests( cam, _isLoaded );
		var requests = scanner.Requests.OrderBy( r => r.Value ).Select( r => r.Key ).ToList();
		var slice = System.Diagnostics.Stopwatch.StartNew();
		foreach ( var id in requests )
		{
			await LoadModel( id );
			if ( !this.IsValid() ) return false;
			if ( slice.Elapsed.TotalMilliseconds >= MainThreadBudgetMs ) { await GameTask.DelayRealtime( 1 ); await GameTask.MainThread(); slice.Restart(); }
		}

		// El cambio: sin ceder el hilo entre destruir y crear.
		foreach ( var i in _objects.Keys.ToList() ) DestroyObject( i );
		_layout = layout;
		_scanner = scanner;
		Area = area;
		_pending.Clear();
		_forceGta = new RwV3( posGta.x, posGta.y, posGta.z + 1.6f );
		_forceUntil = Time.Now + AreaSwitchHold;
		scanner.Scan( cam, _isLoaded );
		Apply( float.MaxValue );
		Log.Info( $"[gtasa] mundo: área {area}: {layout.Count} instancias en el mapa, {requests.Count} modelos pedidos, {_objects.Count} objetos, {Drawn} dibujados" );
		return true;
	}

	// ------------------------------------------------------------------ objetos

	/// <summary>Aplica el último recorrido: crea y destruye objetos, prende y apaga renderers y deja los pedidos.</summary>
	void Apply( float createBudgetMs )
	{
		_frame++;
		var map = _map;
		_toCreate.Clear();
		foreach ( var i in _scanner.Instantiate )
		{
			if ( _objects.TryGetValue( i, out var e ) ) e.Wanted = _frame;
			else _toCreate.Add( i );
		}

		var render = _scanner.Render;
		foreach ( var i in render )
			if ( _objects.TryGetValue( i, out var e ) ) e.Drawn = true;

		_toDestroy.Clear();
		foreach ( var (i, e) in _objects )
		{
			if ( e.Wanted != _frame || !e.Go.IsValid() ) { _toDestroy.Add( i ); continue; }
			if ( e.Renderer.Enabled != e.Drawn ) e.Renderer.Enabled = e.Drawn;
			e.Drawn = false;
		}
		foreach ( var i in _toDestroy ) DestroyObject( i );

		// Los nuevos: primero los que se dibujan (el render sale en orden de recorrido), con presupuesto.
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var drawSet = _drawSet;
		drawSet.Clear();
		foreach ( var i in render ) drawSet.Add( i );
		_toCreate.Sort( ( a, b ) => drawSet.Contains( b ).CompareTo( drawSet.Contains( a ) ) );
		foreach ( var i in _toCreate )
		{
			if ( sw.Elapsed.TotalMilliseconds >= createBudgetMs ) break;
			CreateObject( i, drawSet.Contains( i ) );
		}

		// Pedidos: los cargados pasan al frente de la lista (RequestModel); el resto queda para el cargador.
		_pending.Clear();
		foreach ( var (id, priority) in _scanner.Requests )
		{
			if ( _models.ContainsKey( id ) ) _memory.Touch( id );
			else _pending[id] = priority;
		}

		Drawn = render.Count;
		LodsDrawn = _scanner.LodsDrawn;
	}

	void CreateObject( int i, bool drawn )
	{
		var mi = _map.Instances[i];
		var id = mi.Def.Id;
		if ( !_models.TryGetValue( id, out var model ) || model == null || !_root.IsValid() ) return;

		var go = new GameObject( _root, true, mi.Def.Model );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.Tags.Add( "world" );
		go.WorldTransform = GtaMap.InstanceTransform( mi );
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = model;
		renderer.Enabled = drawn;
		// SetupBigBuilding: los edificios grandes (LOD) no tienen colisión.
		if ( !_layout.BigBuilding[i] && model.Physics != null )
		{
			var collider = go.AddComponent<ModelCollider>();
			collider.Model = model;
			collider.Static = true;
		}
		_objects[i] = new Entity { Go = go, Renderer = renderer, Model = id, Wanted = _frame };
		_modelRefs[id] = _modelRefs.GetValueOrDefault( id ) + 1;
	}

	void DestroyObject( int i )
	{
		if ( !_objects.Remove( i, out var e ) ) return;
		if ( e.Go.IsValid() ) e.Go.Destroy();
		var refs = _modelRefs.GetValueOrDefault( e.Model ) - 1;
		if ( refs > 0 ) _modelRefs[e.Model] = refs; else _modelRefs.Remove( e.Model );
	}

	// ------------------------------------------------------------------ modelos

	/// <summary>Cargador: un modelo a la vez, el pedido de menor prioridad (el más cercano, delante) primero, con presupuesto.</summary>
	async Task LoaderLoop()
	{
		var slice = System.Diagnostics.Stopwatch.StartNew();
		while ( this.IsValid() )
		{
			var best = -1;
			var bestPriority = float.MaxValue;
			foreach ( var (id, priority) in _pending )
				if ( priority < bestPriority && !_models.ContainsKey( id ) ) { best = id; bestPriority = priority; }

			if ( best < 0 || slice.Elapsed.TotalMilliseconds >= MainThreadBudgetMs )
			{
				await GameTask.DelayRealtime( 1 );
				await GameTask.MainThread();
				slice.Restart();
				continue;
			}
			_pending.Remove( best );
			await LoadModel( best );
		}
	}

	/// <summary><c>CStreaming::RequestModel</c> + carga: el modelo del mount, con <c>MakeSpaceFor</c> antes de contarlo.</summary>
	async Task LoadModel( int id )
	{
		if ( _models.ContainsKey( id ) || !_map.Objects.TryGetValue( id, out var def ) ) return;
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var model = await Model.LoadAsync( GtaMap.ModelPath( def.Model ) );
		await GameTask.MainThread();
		if ( sw.Elapsed.TotalMilliseconds > SlowestModelMilliseconds )
		{
			SlowestModelMilliseconds = (float)sw.Elapsed.TotalMilliseconds;
			SlowestModel = def.Model;
		}
		if ( !this.IsValid() ) return;
		if ( model == null || model.IsError )
		{
			Log.Warning( $"[gtasa] mundo: no cargó {GtaMap.ModelPath( def.Model )}" );
			_models[id] = null; // no se vuelve a pedir
			return;
		}
		var dff = GtaMap.ImgEntrySize( def.Model + ".dff" );
		var txd = GtaMap.ImgEntrySize( def.Txd + ".txd" );
		foreach ( var old in _memory.MakeSpaceFor( dff + txd, m => _modelRefs.ContainsKey( m ) ) )
			_models.Remove( old );
		_memory.Add( id, dff, def.Txd, txd );
		_models[id] = model;
	}
}
