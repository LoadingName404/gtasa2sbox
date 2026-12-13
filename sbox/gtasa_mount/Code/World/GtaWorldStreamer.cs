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
/// <see cref="GtaTimeOfDay"/> (<c>FarClip</c>, <c>LodDistMult</c>), del campo de visión de la cámara y del deslizador del menú
/// (<see cref="MenuDrawDistance"/>, al máximo del juego por defecto).</item>
/// <item><b>LOD sin huecos</b> (tarea 02k): el recorrido sabe qué instancias ya tienen objeto (<see cref="LodWaitsForObject"/>), así
/// que un LOD sigue prendido hasta que el detalle que lo reemplaza existe, y al revés; y quien se apaga espera
/// <see cref="HideDelayFrames"/> cuadros con el reemplazo ya prendido.</item>
/// </list>
/// Objetos locales a cada cliente: no se guardan ni van por red. Etiqueta <c>world</c>.
/// </summary>
[Title( "GTA SA: mundo (streaming)" ), Category( "GTA SA" ), Icon( "public" )]
public sealed class GtaWorldStreamer : Component, ISceneLoadingEvents
{
	/// <summary>Punto de <c>LoadScene</c> (el de aparición) en metros del juego.</summary>
	[Property] public Vector3 SpawnGta { get; set; }

	/// <summary>
	/// Deslizador "Distancia de dibujo" del menú del juego (<c>CRenderer::ms_lodDistScale</c>, 0,925 a 1,8). Decisión del usuario
	/// (02k): al máximo que permite el juego, 1,8 (el juego trae 1,2). Solo agranda la distancia de los modelos; la niebla y el
	/// far clip siguen siendo los del timecyc, como en el juego.
	/// </summary>
	[Property, Range( WorldVisibility.MinMenuDrawDistance, WorldVisibility.MaxMenuDrawDistance ), Group( "Distancia de dibujo" )]
	public float MenuDrawDistance { get; set; } = WorldVisibility.MaxMenuDrawDistance;

	/// <summary>
	/// Memoria de streaming en MB (tamaños del IMG). El juego la fija en 50 (<c>CStreaming::Init2</c>) y con la distancia al
	/// máximo alcanza (medido en la 02k); subirla deja más modelos en caché.
	/// </summary>
	[Property, Range( 50, 1024 ), Group( "Distancia de dibujo" )] public int StreamingMemoryMegabytes { get; set; } = (int)(WorldVisibility.StreamingMemoryBytes / 1048576);

	/// <summary>
	/// 02k: un LOD sigue prendido hasta que el detalle que lo reemplaza tiene objeto (y al revés). Apagado = como antes de la 02k
	/// (el recorrido apaga el LOD en cuanto carga el modelo del detalle, aunque su objeto se cree cuadros después): solo para comparar.
	/// </summary>
	[Property, Group( "LOD" )] public bool LodWaitsForObject { get; set; } = true;

	/// <summary>
	/// 02k: cuadros que un objeto que deja de dibujarse sigue prendido (el LOD al aparecer su detalle, el detalle al volver al LOD),
	/// para que el reemplazo ya se esté dibujando. APROXIMACIÓN: el juego los cruza con alfa en la banda de 20 m.
	/// </summary>
	[Property, Range( 0, 4 ), Group( "LOD" )] public int HideDelayFrames { get; set; } = 2;

	/// <summary>Tiempo del hilo principal por cuadro para armar modelos (ms) antes de ceder.</summary>
	[Property] public float MainThreadBudgetMs { get; set; } = 6f;

	/// <summary>
	/// 02k: modelos que se cargan a la vez. El DFF y sus texturas se leen en un hilo de trabajo (<c>DffModelLoader</c>) y en el
	/// principal solo se crean los recursos, así que varios en vuelo no suman picos y mantienen el ritmo a 30 m/s.
	/// </summary>
	[Property, Range( 1, 16 )] public int MaxConcurrentLoads { get; set; } = 4;

	/// <summary>Tiempo del hilo principal por cuadro para crear objetos (ms).</summary>
	[Property] public float CreateBudgetMs { get; set; } = 3f;

	/// <summary>02o: los modelos de <c>object.dat</c> son objetos dinámicos (física, daño). Apagado = estáticos, para comparar.</summary>
	[Property] public bool DynamicObjects { get; set; } = true;

	/// <summary>
	/// 02k: tiempo del hilo principal por cuadro para destruir objetos (ms). Lo que deja de hacer falta se apaga en el acto y se
	/// destruye de a poco (dejar atrás una zona destruía cientos en un cuadro: 39 ms); si vuelve a hacer falta antes, se reusa.
	/// </summary>
	[Property] public float DestroyBudgetMs { get; set; } = 1.5f;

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
	/// <summary>Objetos creados en el último cuadro y los que quedaron esperando por el presupuesto (<see cref="CreateBudgetMs"/>).</summary>
	public int CreatedLastFrame { get; private set; }
	public int CreateBacklog { get; private set; }
	/// <summary>¿Se ve la instancia (objeto creado con el renderer prendido)? Para las pruebas: <c>Scanner.CountHoles( IsInstanceVisible )</c>.</summary>
	public bool IsInstanceVisible( int instance ) => _objects.TryGetValue( instance, out var e ) && e.Go.IsValid() && e.Renderer.Enabled;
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
	Func<int, bool> _isLoaded, _isReady;
	RwV3 _camGta;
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
		public int HiddenFrames;
		/// <summary>02o: el <c>CObject</c> si el modelo está en object.dat, o null.</summary>
		public GtaDynamicObject Dynamic;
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
		_memory.Budget = StreamingMemoryMegabytes * 1048576L;
		Scan( CameraState() );
		var t1 = System.Diagnostics.Stopwatch.GetTimestamp();
		Apply( CreateBudgetMs, DestroyBudgetMs );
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

	/// <summary>El recorrido del juego con lo que ya existe en la escena (02k: un LOD espera a que exista el objeto de su detalle).</summary>
	void Scan( in ScanCamera cam )
	{
		_camGta = cam.Position;
		_scanner.Scan( cam, _isLoaded, LodWaitsForObject ? _isReady : null );
	}

	/// <summary>
	/// Recorrido y aplicación sin presupuesto (pantalla de carga, cambio de área), dos veces: los objetos recién creados recién
	/// cuentan como listos en el segundo recorrido, y ese deja prendidos los detalles y apagados sus LOD.
	/// </summary>
	void ScanAndApplyAll( in ScanCamera cam )
	{
		Scan( cam );
		Apply( float.MaxValue, float.MaxValue );
		Scan( cam );
		Apply( float.MaxValue, float.MaxValue );
	}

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
		GtaObjectData.Get( _map ); // 02o: object.dat
		var layout = new WorldLayout( _map, WorldRules.AreaNormalWorld, ColIndex.Bounds );
		await GameTask.MainThread();
		if ( !this.IsValid() ) return;
		_layout = layout;
		_layouts[WorldRules.AreaNormalWorld] = layout;
		_scanner = new WorldScanner( layout );
		_memory = new StreamingMemory { Budget = StreamingMemoryMegabytes * 1048576L };
		_isLoaded = _models.ContainsKey;
		_isReady = i => _objects.TryGetValue( i, out var e ) && e.Go.IsValid();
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
		Log.Info( $"[gtasa] mundo: distancia de dibujo del menú {MenuDrawDistance:0.###} (×{cam.LodDistMultiplier:0.00} con el FOV), far clip {cam.FarClip:0} m, " +
			$"memoria {StreamingMemoryMegabytes} MB, LOD espera al objeto: {LodWaitsForObject}" );
		var requests = _scanner.Requests.OrderBy( r => r.Value ).Select( r => r.Key ).ToList();
		var loadSw = System.Diagnostics.Stopwatch.StartNew();
		await LoadModelsAsync( requests, done => SetTitle( $"San Andreas: cargando el mundo ({done}/{requests.Count} modelos)" ) );
		if ( !this.IsValid() ) return;
		var loadMs = loadSw.ElapsedMilliseconds;

		// Primer cuadro con la cámara en el spawn y todos los objetos creados (sin presupuesto: es la pantalla de carga).
		ScanAndApplyAll( cam );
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
		await LoadModelsAsync( requests, null );
		if ( !this.IsValid() ) return false;

		// El cambio: sin ceder el hilo entre destruir y crear.
		foreach ( var i in _objects.Keys.ToList() ) DestroyObject( i );
		_layout = layout;
		_scanner = scanner;
		Area = area;
		_pending.Clear();
		_forceGta = new RwV3( posGta.x, posGta.y, posGta.z + 1.6f );
		_forceUntil = Time.Now + AreaSwitchHold;
		ScanAndApplyAll( cam );
		Log.Info( $"[gtasa] mundo: área {area}: {layout.Count} instancias en el mapa, {requests.Count} modelos pedidos, {_objects.Count} objetos, {Drawn} dibujados" );
		return true;
	}

	// ------------------------------------------------------------------ objetos

	/// <summary>Aplica el último recorrido: crea y destruye objetos, prende y apaga renderers y deja los pedidos.</summary>
	void Apply( float createBudgetMs, float destroyBudgetMs )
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
		var hideDelay = Math.Max( HideDelayFrames, 0 );
		foreach ( var (i, e) in _objects )
		{
			if ( !e.Go.IsValid() ) { _toDestroy.Add( i ); continue; }
			if ( e.Wanted != _frame )
			{
				// Ya no hace falta: se apaga ahora y se destruye con presupuesto (abajo).
				if ( e.Renderer.Enabled ) e.Renderer.Enabled = false;
				e.Drawn = false;
				_toDestroy.Add( i );
				continue;
			}
			// 02k: el que deja de dibujarse sigue prendido unos cuadros (su reemplazo ya está prendido desde este cuadro).
			if ( e.Drawn ) e.HiddenFrames = 0;
			else if ( e.Renderer.Enabled ) e.HiddenFrames++;
			var show = e.Drawn || (e.Renderer.Enabled && e.HiddenFrames <= hideDelay);
			if ( e.Dynamic != null && e.Dynamic.Removed ) show = false; // 02o: destrozado o roto
			if ( e.Renderer.Enabled != show ) e.Renderer.Enabled = show;
			e.Drawn = false;
		}
		var dsw = System.Diagnostics.Stopwatch.StartNew();
		foreach ( var i in _toDestroy )
		{
			if ( dsw.Elapsed.TotalMilliseconds >= destroyBudgetMs && _objects[i].Go.IsValid() ) continue;
			DestroyObject( i );
		}

		// Los nuevos, con presupuesto: primero los que ya se dibujan (sin la regla de la 02k) y después los más cercanos.
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var drawSet = _drawSet;
		drawSet.Clear();
		foreach ( var i in render ) drawSet.Add( i );
		var cam = _camGta;
		var pos = _layout.Position;
		_toCreate.Sort( ( a, b ) =>
		{
			var c = drawSet.Contains( b ).CompareTo( drawSet.Contains( a ) );
			return c != 0 ? c : (pos[a] - cam).Length.CompareTo( (pos[b] - cam).Length );
		} );
		var created = 0;
		foreach ( var i in _toCreate )
		{
			if ( sw.Elapsed.TotalMilliseconds >= createBudgetMs ) break;
			CreateObject( i, drawSet.Contains( i ) );
			created++;
		}
		CreatedLastFrame = created;
		CreateBacklog = _toCreate.Count - created;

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
		ModelCollider collider = null;
		if ( !_layout.BigBuilding[i] && model.Physics != null )
		{
			collider = go.AddComponent<ModelCollider>();
			collider.Model = model;
			collider.Static = true;
		}
		// 02o: con datos en object.dat es un CDummyObject → CObject (quieto hasta que algo lo suelta).
		GtaDynamicObject dynamic = null;
		var info = _layout.BigBuilding[i] || !DynamicObjects ? null : GtaObjectData.InfoFor( mi.Def.Model );
		if ( info != null )
		{
			dynamic = go.AddComponent<GtaDynamicObject>();
			dynamic.Setup( mi.Def, info, renderer, collider );
		}
		_objects[i] = new Entity { Go = go, Renderer = renderer, Model = id, Wanted = _frame, Dynamic = dynamic };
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

	readonly HashSet<int> _inFlight = new();

	/// <summary>
	/// Cargador: hasta <see cref="MaxConcurrentLoads"/> modelos en vuelo, el pedido de menor prioridad (el más cercano, delante)
	/// primero. Se empieza uno nuevo por cuadro mientras quede presupuesto de hilo principal (<see cref="MainThreadBudgetMs"/>).
	/// </summary>
	async Task LoaderLoop()
	{
		while ( this.IsValid() )
		{
			var slice = System.Diagnostics.Stopwatch.StartNew();
			while ( _inFlight.Count < MaxConcurrentLoads && slice.Elapsed.TotalMilliseconds < MainThreadBudgetMs )
			{
				var best = -1;
				var bestPriority = float.MaxValue;
				foreach ( var (id, priority) in _pending )
					if ( priority < bestPriority && !_models.ContainsKey( id ) && !_inFlight.Contains( id ) ) { best = id; bestPriority = priority; }
				if ( best < 0 ) break;
				_pending.Remove( best );
				_ = LoadTracked( best );
			}
			await GameTask.DelayRealtime( 1 );
			await GameTask.MainThread();
		}
	}

	async Task LoadTracked( int id )
	{
		_inFlight.Add( id );
		try { await LoadModel( id ); }
		catch ( Exception e ) { Log.Warning( $"[gtasa] mundo: cargando el modelo {id}: {e.Message}" ); _models[id] = null; }
		finally { _inFlight.Remove( id ); }
	}

	/// <summary>Carga una lista (pantalla de carga, cambio de área) con varios en vuelo, en orden; <paramref name="progress"/> recibe los terminados.</summary>
	async Task LoadModelsAsync( List<int> ids, Action<int> progress )
	{
		var running = new List<Task>();
		var done = 0;
		foreach ( var id in ids )
		{
			if ( !this.IsValid() ) return;
			running.Add( LoadTracked( id ) );
			if ( running.Count < MaxConcurrentLoads * 2 ) continue;
			var finished = await Task.WhenAny( running );
			await GameTask.MainThread();
			running.Remove( finished );
			progress?.Invoke( ++done );
		}
		await Task.WhenAll( running );
		await GameTask.MainThread();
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
