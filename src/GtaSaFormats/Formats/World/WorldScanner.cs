using System;
using System.Collections.Generic;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Formats.World;

/// <summary>Cámara de un cuadro para <see cref="WorldScanner"/>, en metros y ejes del juego.</summary>
public struct ScanCamera
{
	public RwV3 Position;
	/// <summary>Dirección de la vista (solo para ordenar los pedidos: lo que está delante primero).</summary>
	public RwV3 Forward;
	/// <summary><c>ms_fFarClipPlane</c>: el <c>FarClip</c> del timecyc.</summary>
	public float FarClip;
	/// <summary><c>TheCamera.m_fLODDistMultiplier</c> (<see cref="WorldVisibility.LodDistMultiplier"/>).</summary>
	public float LodDistMultiplier;
	/// <summary><c>CRenderer::ms_lowLodDistScale</c> (<see cref="WorldVisibility.LowLodDistScale"/>).</summary>
	public float LowLodDistScale;
	/// <summary>Hora del reloj del juego (para los <c>tobj</c>).</summary>
	public int Hour;
	/// <summary>Cámara a menos de 50 m del suelo (<c>CStreaming::Update</c>): pide los modelos de alrededor; si no, solo LOD.</summary>
	public bool NearGround;
}

/// <summary>Constantes y fórmulas de <c>CRenderer</c> y <c>CCamera</c> que no dependen del estado del mundo.</summary>
public static class WorldVisibility
{
	// constants.h de gta-reversed.
	public const float MaxLodDistance = 300f, MaxLowLodDistance = 150f, MaxFadingDistance = 20f, MaxStreamingDistance = 50f;
	public const float LowLodCameraHeightThreshold = 80f;
	/// <summary><c>CCamera::Process</c> (0x52B730): <c>m_fLODDistMultiplier = 70 / CDraw::ms_fFOV · ms_lodDistScale</c>.</summary>
	public const float ReferenceFov = 70f;
	/// <summary>Distancia de dibujo del menú por defecto (<c>CMenuManager::SetDefaultPreferences</c>: 1,2; el menú va de 0,925 a 1,8).</summary>
	public const float DefaultMenuDrawDistance = 1.2f;
	/// <summary>
	/// Límites del deslizador "Distancia de dibujo" del menú (<c>CMenuManager::CheckSliderMovement</c>, 0x573440:
	/// <c>clamp( m_fDrawDistance ± paso, 0,925, 1,8 )</c>, que va a <c>CRenderer::ms_lodDistScale</c>). Solo escala las distancias
	/// de los modelos: el far clip y la niebla salen del timecyc (<c>RenderScene</c> en <c>app_game</c>; <c>CCamera::Process</c>
	/// solo redondea el far clip a centímetros).
	/// </summary>
	public const float MinMenuDrawDistance = 0.925f, MaxMenuDrawDistance = 1.8f;
	/// <summary><c>CStreaming::AddModelsToRequestList</c>: radio alrededor de la cámara (80 m si se ve el exterior, 40 m en interiores).</summary>
	public const float RequestRadiusOutside = 80f;
	/// <summary>Altura sobre el suelo a partir de la cual <c>CStreaming::Update</c> deja de pedir modelos y pide solo LOD.</summary>
	public const float LodsOnlyAboveGround = 50f;
	/// <summary><c>CStreaming::Init2</c> (0x5B8AD0) deja <c>ms_memoryAvailable</c> en 50 MB después de leer <c>stream.ini</c>.</summary>
	public const long StreamingMemoryBytes = 50L * 1024 * 1024;

	/// <summary><c>m_fLODDistMultiplier</c> (<c>CCamera::Process</c>): 70 / campo de visión · distancia de dibujo del menú.</summary>
	public static float LodDistMultiplier( float fovDegrees, float menuDrawDistance = DefaultMenuDrawDistance ) =>
		ReferenceFov / MathF.Max( fovDegrees, 1f ) * menuDrawDistance;

	/// <summary>
	/// <c>CRenderer::ConstructRenderList</c> (0x5556E0): por encima de 80 m de altura la distancia de los LOD crece hasta ×2,2 a los
	/// 250 m; luego se multiplica por el <c>LodDistMult</c> del timecyc.
	/// </summary>
	public static float LowLodDistScale( float cameraZ, float timecycLodDistMult )
	{
		var scale = 1f;
		if ( cameraZ > LowLodCameraHeightThreshold )
			scale = MathF.Min( 1f, (cameraZ - LowLodCameraHeightThreshold) / (250f - LowLodCameraHeightThreshold) ) * (2.2f - 1f) + 1f;
		return scale * timecycLodDistMult;
	}
}

/// <summary>
/// Qué instancias del mundo se dibujan y qué modelos se piden en un cuadro (tarea 02e, paso 2). Port de
/// <c>CRenderer::ScanWorld</c> (0x554FE0) con <c>ScanSectorList</c>, <c>ScanBigBuildingList</c>,
/// <c>SetupEntityVisibility</c> (0x554230), <c>SetupMapEntityVisibility</c> (0x553F60),
/// <c>SetupBigBuildingVisibility</c> (0x554650) y <c>ProcessLodRenderLists</c> (0x553770, leído en Ghidra: el bucle del
/// medio es un do-while), más <c>CStreaming::AddModelsToRequestList</c> (0x40D3F0) de <c>CStreaming::Update</c>.
/// <para>Diferencias con el juego, todas marcadas <c>APROXIMACIÓN</c>:</para>
/// <list type="bullet">
/// <item>Sin frustum: el juego recorre los sectores dentro del frustum (hasta 300 m los normales, hasta el far clip los de
/// LOD) y s&amp;box ya descarta lo que no está en pantalla; aquí se recorren los que caen en un círculo de ese radio, para
/// que girar la cámara no deje huecos. Lo que está detrás se pide después.</item>
/// <item>Sin fundido: los modelos aparecen con alfa 255 (el juego los funde al cargar y en la banda de 20 m del borde). En
/// esa banda un modelo con LOD no se dibuja (se ve el LOD, que el juego también dibuja ahí); uno sin LOD se dibuja hasta
/// el final de la banda.</item>
/// <item>Los <c>tobj</c> fuera de hora no se dibujan (el juego espera a que esté cargado el modelo de la otra hora).</item>
/// <item>Sin túneles (<c>CCullZones</c>), oclusores ni el caso del cielo (<c>ms_bInTheSky</c>).</item>
/// <item>Los objetos invisibles (distancia &lt; 2) tienen colisión en el juego por <c>CColStore</c>; aquí la colisión sale del
/// modelo, así que se piden y se crean (sin dibujar) dentro del radio de <c>AddModelsToRequestList</c>.</item>
/// <item>Tarea 02k, <b>LOD sin huecos</b>. En el juego <c>CreateRwObject</c> es inmediato: el modelo cargado ya es la entidad
/// dibujable. En s&amp;box el objeto se crea después, con presupuesto, así que el recorrido separa "modelo cargado" (para pedir
/// y crear, <c>modelLoaded</c>) de "instancia lista" (su objeto existe, <c>instanceReady</c>): solo una instancia lista
/// cuenta para apagar su LOD, y un LOD sigue prendido hasta que el detalle que lo reemplaza está listo. Al revés, un detalle
/// cuyo LOD no está listo se sigue dibujando en la banda de fundido y hasta <c>MAX_STREAMING_DISTANCE</c> más allá (en el
/// juego quedaría el hueco hasta que cargue el LOD).</item>
/// </list>
/// </summary>
public sealed class WorldScanner
{
	/// <summary>Resultado de <c>SetupEntityVisibility</c> (<c>RENDERER_*</c>).</summary>
	public enum Visibility { Invisible, Visible, Culled, StreamMe }

	const int CannotRender = -128; // m_nNumLodChildrenRendered = 0x80

	readonly WorldLayout _w;
	readonly MapData _map;
	readonly int[] _scanCode, _instanceFrame, _renderFrame;
	readonly int[] _rendered;      // m_nNumLodChildrenRendered
	readonly bool[] _superLowLod;  // m_bDisplayedSuperLowLOD
	readonly List<LodEntry> _lodList = new();
	readonly List<int> _counters = new();
	readonly HashSet<int> _holesDrawn = new();
	int _code, _frame; // código de recorrido (IsScanCodeCurrent) y de cuadro (salidas sin repetir)
	ScanCamera _cam;
	Func<int, bool> _loaded, _ready;

	struct LodEntry { public int Instance; public float Distance; public bool Fading; }

	/// <summary>Instancias que se dibujan en este cuadro.</summary>
	public List<int> Render { get; } = new();
	/// <summary>Instancias que deben tener objeto (<c>CreateRwObject</c>: modelo cargado y cerca), se dibujen o no.</summary>
	public List<int> Instantiate { get; } = new();
	/// <summary>Modelos que pedir (id del IDE) y su prioridad: menor primero.</summary>
	public Dictionary<int, float> Requests { get; } = new();
	/// <summary>Cuentas del último cuadro.</summary>
	public int Visited { get; private set; }
	public int LodsDrawn { get; private set; }

	public WorldScanner( WorldLayout layout )
	{
		_w = layout;
		_map = layout.Map;
		var n = layout.Count;
		_scanCode = new int[n];
		_instanceFrame = new int[n];
		_renderFrame = new int[n];
		_rendered = new int[n];
		_superLowLod = new bool[n];
	}

	public WorldLayout Layout => _w;

	/// <param name="modelLoaded">¿Está cargado el modelo (id del IDE)?</param>
	/// <param name="instanceReady">¿Existe ya el objeto de la instancia (índice)? Null = en cuanto carga el modelo, como el juego.</param>
	public void Scan( in ScanCamera cam, Func<int, bool> modelLoaded, Func<int, bool> instanceReady = null )
	{
		Begin( cam, modelLoaded, instanceReady );

		// ScanWorld: primero los sectores de 50 m (los detalles cuentan sus LOD), después las listas de LOD.
		var p = cam.Position;
		ForSectorsInCircle( p, WorldVisibility.MaxLodDistance, false, ScanSectorEntity );
		ForSectorsInCircle( p, cam.FarClip, true, ScanBigBuilding );
		ProcessLodRenderLists();

		// CStreaming::Update.
		if ( cam.NearGround ) AddModelsToRequestList( p );
		else AddLodsToRequestList( p );

		End();
	}

	/// <summary>
	/// Lo que pide <c>CStreaming::LoadScene</c> (0x40ED80) antes de soltar al jugador: los edificios grandes que
	/// <c>ShouldModelBeStreamed</c> desde el punto (<c>RequestBigBuildings</c>) y los modelos de alrededor
	/// (<c>AddModelsToRequestList</c>). <see cref="Requests"/> queda con todos.
	/// </summary>
	public void LoadSceneRequests( in ScanCamera cam, Func<int, bool> modelLoaded )
	{
		Begin( cam, modelLoaded );
		for ( var i = 0; i < _w.Count; i++ )
		{
			if ( !_w.Included[i] || !_w.BigBuilding[i] || !ShouldModelBeStreamed( i, cam.Position, cam.FarClip ) ) continue;
			Request( i, Distance( cam.Position, _w.Position[i] ) );
		}
		AddModelsToRequestList( cam.Position );
		End();
	}

	void Begin( in ScanCamera cam, Func<int, bool> modelLoaded, Func<int, bool> instanceReady = null )
	{
		_cam = cam;
		_loaded = modelLoaded;
		_ready = instanceReady;
		_code++;
		_frame++;
		Render.Clear();
		Instantiate.Clear();
		Requests.Clear();
		_lodList.Clear();
		Visited = 0;
		LodsDrawn = 0;
	}

	void End()
	{
		// Los contadores que quedaron (un LOD fuera de las listas recorridas) no pasan al cuadro siguiente.
		foreach ( var i in _counters ) _rendered[i] = 0;
		_counters.Clear();
		_loaded = null;
		_ready = null;
	}

	/// <summary>¿Está cargado el modelo de la instancia? Decide los pedidos y qué objetos crear.</summary>
	bool Loaded( int i ) => _loaded( _map.Instances[i].Def.Id );

	/// <summary>¿Se puede dibujar ya la instancia (modelo cargado y objeto creado)? Es el <c>GetRwObject()</c> del juego (02k).</summary>
	bool Ready( int i ) => Loaded( i ) && (_ready == null || _ready( i ));

	// ------------------------------------------------------------------ sectores

	void ForSectorsInCircle( RwV3 p, float radius, bool lodLists, Action<int> visit )
	{
		var size = lodLists ? WorldLayout.LodSectors : WorldLayout.Sectors;
		var cell = lodLists ? WorldLayout.LodSectorSize : WorldLayout.SectorSize;
		int x0, x1, y0, y1;
		if ( lodLists )
		{
			x0 = WorldLayout.LodSectorX( p.X - radius ); x1 = WorldLayout.LodSectorX( p.X + radius );
			y0 = WorldLayout.LodSectorX( p.Y - radius ); y1 = WorldLayout.LodSectorX( p.Y + radius );
		}
		else
		{
			x0 = WorldLayout.SectorX( p.X - radius ); x1 = WorldLayout.SectorX( p.X + radius );
			y0 = WorldLayout.SectorX( p.Y - radius ); y1 = WorldLayout.SectorX( p.Y + radius );
		}
		x0 = Math.Max( x0, 0 ); y0 = Math.Max( y0, 0 );
		x1 = Math.Min( x1, size - 1 ); y1 = Math.Min( y1, size - 1 );
		var items = lodLists ? _w.LodSectorItems : _w.SectorItems;
		var r2 = radius * radius;
		for ( var y = y0; y <= y1; y++ )
		{
			var sy0 = lodLists ? WorldLayout.LodSectorPos( y ) : WorldLayout.SectorPos( y );
			var dy = p.Y < sy0 ? sy0 - p.Y : p.Y > sy0 + cell ? p.Y - (sy0 + cell) : 0f;
			for ( var x = x0; x <= x1; x++ )
			{
				var sx0 = lodLists ? WorldLayout.LodSectorPos( x ) : WorldLayout.SectorPos( x );
				var dx = p.X < sx0 ? sx0 - p.X : p.X > sx0 + cell ? p.X - (sx0 + cell) : 0f;
				if ( dx * dx + dy * dy > r2 ) continue; // APROXIMACIÓN: círculo en vez de frustum
				int start, end;
				if ( lodLists ) _w.LodSectorRange( x, y, out start, out end );
				else _w.SectorRange( x, y, out start, out end );
				for ( var k = start; k < end; k++ )
				{
					var i = items[k];
					if ( _scanCode[i] == _code ) continue; // IsScanCodeCurrent
					_scanCode[i] = _code;
					Visited++;
					visit( i );
				}
			}
		}
	}

	/// <summary><c>ScanSectorList</c> (0x554840), sin vehículos ni peatones.</summary>
	void ScanSectorEntity( int i )
	{
		switch ( SetupEntityVisibility( i, out var dist ) )
		{
			case Visibility.Visible: AddEntityToRenderList( i, dist, false ); break;
			case Visibility.StreamMe: Request( i, dist ); break;
		}
	}

	/// <summary><c>ScanBigBuildingList</c> (0x554B10).</summary>
	void ScanBigBuilding( int i )
	{
		switch ( SetupBigBuildingVisibility( i, out var dist ) )
		{
			case Visibility.Visible: AddEntityToRenderList( i, dist + 0.01f, false ); break;
			case Visibility.StreamMe: Request( i, dist ); break;
		}
	}

	// ------------------------------------------------------------------ visibilidad

	/// <summary>¿Está fuera de su hora? (<c>MODEL_INFO_TIME</c>; APROXIMACIÓN: sin el modelo de la otra hora).</summary>
	bool OutOfTime( int i ) => !WorldRules.IsVisibleAtHour( _map.Instances[i].Def, _cam.Hour );

	/// <summary><c>SetupEntityVisibility</c> (0x554230), rama de edificios y dummies del mapa.</summary>
	Visibility SetupEntityVisibility( int i, out float distance )
	{
		distance = 0f;
		if ( OutOfTime( i ) ) return Visibility.Invisible;
		var lod = _w.Lod[i];
		distance = Distance( _cam.Position, _w.Position[lod >= 0 ? lod : i] );
		if ( distance > WorldVisibility.MaxLodDistance )
		{
			var r = _cam.LodDistMultiplier * _w.DrawDistance[i];
			if ( r > WorldVisibility.MaxLodDistance && r + WorldVisibility.MaxFadingDistance > distance )
				distance += r - WorldVisibility.MaxLodDistance;
		}
		return SetupMapEntityVisibility( i, distance, true );
	}

	/// <summary><c>SetupMapEntityVisibility</c> (0x553F60). <c>GetIsOnScreen</c> y oclusores: siempre en pantalla.</summary>
	Visibility SetupMapEntityVisibility( int i, float dist, bool timeInRange )
	{
		const float fadeMax = WorldVisibility.MaxFadingDistance;
		var lod = _w.Lod[i];
		var farClipRadius = _w.BoundRadius[i] + _cam.FarClip;
		var radius = MathF.Min( _cam.LodDistMultiplier * _w.DrawDistance[i], farClipRadius );
		var fading = fadeMax;
		if ( lod < 0 )
		{
			var drawDistance = MathF.Min( _w.DrawDistance[i], radius );
			if ( drawDistance > WorldVisibility.MaxLowLodDistance ) fading = drawDistance / 15f + 10f;
			if ( _w.BigBuilding[i] ) radius *= _cam.LowLodDistScale;
		}

		var modelLoaded = Loaded( i );
		var loaded = modelLoaded && (_ready == null || _ready( i )); // GetRwObject(): el objeto ya existe (02k)
		var lodHasMany = lod >= 0 && _w.LodChildren[lod] > 1;
		if ( !loaded && lodHasMany && fading + dist - fadeMax < radius )
		{
			if ( modelLoaded ) MarkInstantiate( i );
			AddToLodRenderList( i, dist, false );
			return Visibility.StreamMe;
		}

		if ( !loaded || fading + dist - fadeMax >= radius )
		{
			if ( loaded && dist - fadeMax < radius )
			{
				// Banda de fundido al borde de la distancia de dibujo.
				MarkInstantiate( i );
				if ( _w.Invisible[i] ) return Visibility.Invisible;
				if ( lodHasMany ) AddToLodRenderList( i, dist, true );
				else AddEntityToRenderList( i, dist, true );
				return Visibility.Invisible;
			}
			// APROXIMACIÓN (02k): pasada la banda, si su LOD todavía no está listo el detalle se sigue dibujando (sin hueco).
			if ( loaded && lod >= 0 && !_w.Invisible[i] && timeInRange && !Ready( lod ) && dist - WorldVisibility.MaxStreamingDistance < radius )
			{
				AddEntityToRenderList( i, dist, false );
				return Visibility.Invisible;
			}
			if ( dist - WorldVisibility.MaxStreamingDistance >= radius || !timeInRange || _w.Invisible[i] )
				return Visibility.Invisible;
			if ( modelLoaded ) MarkInstantiate( i );
			return Visibility.StreamMe;
		}

		MarkInstantiate( i );
		if ( _w.Invisible[i] ) return Visibility.Invisible;
		if ( lod < 0 ) return Visibility.Visible;
		AddLodChildRendered( lod ); // APROXIMACIÓN: alfa siempre 255
		if ( _w.LodChildren[lod] <= 1 ) return Visibility.Visible;
		AddToLodRenderList( i, dist, false );
		return Visibility.Invisible;
	}

	/// <summary><c>SetupBigBuildingVisibility</c> (0x554650).</summary>
	Visibility SetupBigBuildingVisibility( int i, out float distance )
	{
		distance = 0f;
		if ( OutOfTime( i ) ) return Visibility.Invisible;
		var lod = _w.Lod[i];
		distance = Distance( _cam.Position, _w.Position[lod >= 0 ? lod : i] );
		if ( _rendered[i] <= 0 ) // !HasLodChildrenRendered
		{
			var v = SetupMapEntityVisibility( i, distance, true );
			if ( v != Visibility.Visible || _w.LodChildren[i] <= 1 ) return v;
			if ( lod >= 0 ) AddLodChildRendered( lod );
			AddToLodRenderList( i, distance, false );
			return Visibility.Invisible;
		}

		if ( lod >= 0 ) AddLodChildRendered( lod );
		if ( _w.LodChildren[i] <= 1 ) _rendered[i] = 0;
		else AddToLodRenderList( i, distance, false );
		if ( Loaded( i ) ) MarkInstantiate( i );
		return Visibility.StreamMe;
	}

	/// <summary><c>ShouldModelBeStreamed</c> (0x554EB0).</summary>
	bool ShouldModelBeStreamed( int i, RwV3 point, float farClip )
	{
		if ( OutOfTime( i ) ) return false;
		var d = Distance( point, _w.Position[i] );
		return d <= _w.BoundRadius[i] + farClip && _cam.LodDistMultiplier * _w.DrawDistance[i] > d;
	}

	/// <summary><c>ProcessLodRenderLists</c> (0x553770).</summary>
	void ProcessLodRenderLists()
	{
		var list = _lodList;
		for ( var k = 0; k < list.Count; k++ )
		{
			var e = list[k].Instance;
			if ( e >= 0 && _w.Invisible[e] ) { _rendered[e] = 0; Remove( k ); }
		}

		bool changed;
		do
		{
			changed = false;
			for ( var k = 0; k < list.Count; k++ )
			{
				var e = list[k].Instance;
				if ( e < 0 ) continue;
				var children = _w.LodChildren[e];
				if ( children != 0 && _rendered[e] == children )
				{
					_rendered[e] = 0;
					Remove( k );
					changed = true;
					continue;
				}
				var lod = _w.Lod[e];
				if ( lod < 0 ) continue;
				// (Rama de alfa < 255 omitida: sin fundido.)
				if ( !Ready( e ) )
				{
					if ( _superLowLod[lod] ) SetCounter( lod, CannotRender );
					Remove( k );
					_rendered[e] = 0;
					Request( e, list[k].Distance );
				}
			}
		} while ( changed );

		for ( var k = 0; k < list.Count; k++ )
		{
			var e = list[k].Instance;
			if ( e >= 0 && _rendered[e] > 0 )
			{
				_superLowLod[e] = false;
				_rendered[e] = 0;
				Remove( k );
			}
		}

		for ( var k = 0; k < list.Count; k++ )
		{
			var e = list[k].Instance;
			if ( e < 0 ) continue;
			if ( _rendered[e] == CannotRender || _rendered[e] == 0 )
			{
				_superLowLod[e] = true;
				AddEntityToRenderList( e, list[k].Distance, list[k].Fading );
			}
			_rendered[e] = 0;
		}

		void Remove( int k ) { var x = list[k]; x.Instance = -1; list[k] = x; }
	}

	// ------------------------------------------------------------------ CStreaming

	/// <summary>
	/// <c>AddModelsToRequestList</c> (0x40D3F0): en el sector de la cámara se piden todos; hasta 3 sectores, los que están en el
	/// cuadrado de ±80 m y a menos de min(distancia de dibujo, 80 m).
	/// </summary>
	void AddModelsToRequestList( RwV3 point )
	{
		const float radius = WorldVisibility.RequestRadiusOutside;
		var noCheck = (int)(radius / WorldLayout.SectorSize);
		var inner2 = (noCheck - 1) * (noCheck - 1);
		var outer2 = (noCheck + 2) * (noCheck + 2);
		int px = WorldLayout.SectorX( point.X ), py = WorldLayout.SectorX( point.Y );
		int x0 = Math.Max( WorldLayout.SectorX( point.X - radius ), 0 ), x1 = Math.Min( WorldLayout.SectorX( point.X + radius ), WorldLayout.Sectors - 1 );
		int y0 = Math.Max( WorldLayout.SectorX( point.Y - radius ), 0 ), y1 = Math.Min( WorldLayout.SectorX( point.Y + radius ), WorldLayout.Sectors - 1 );
		var items = _w.SectorItems;
		_code++; // AdvanceCurrentScanCode
		for ( var y = y0; y <= y1; y++ )
			for ( var x = x0; x <= x1; x++ )
			{
				var d2 = (x - px) * (x - px) + (y - py) * (y - py);
				var check = d2 > inner2;
				if ( check && d2 > outer2 ) continue;
				_w.SectorRange( x, y, out var start, out var end );
				for ( var k = start; k < end; k++ )
				{
					var i = items[k];
					if ( _scanCode[i] == _code ) continue;
					_scanCode[i] = _code;
					var pos = _w.Position[i];
					var loaded = Loaded( i );
					if ( check )
					{
						if ( pos.X < point.X - radius || pos.X > point.X + radius || pos.Y < point.Y - radius || pos.Y > point.Y + radius ) continue;
						// APROXIMACIÓN: los invisibles se piden por su colisión sin el límite de su distancia de dibujo (< 2 m).
						var r = _w.Invisible[i] ? radius : MathF.Min( _cam.LodDistMultiplier * _w.DrawDistance[i], radius );
						float dx = pos.X - point.X, dy = pos.Y - point.Y;
						if ( dx * dx + dy * dy > r * r ) continue;
					}
					if ( _w.Invisible[i] ) { if ( loaded ) MarkInstantiate( i ); else Request( i, Distance( point, pos ) ); continue; }
					if ( loaded || _w.BigBuilding[i] || OutOfTime( i ) ) continue;
					Request( i, Distance( point, pos ) );
				}
			}
	}

	/// <summary><c>AddLodsToRequestList</c> (0x40D320): con la cámara alta, solo los LOD a menos de min(distancia, far clip).</summary>
	void AddLodsToRequestList( RwV3 point )
	{
		var radius = _cam.FarClip;
		_code++;
		ForSectorsInCircle( point, radius, true, i =>
		{
			if ( Loaded( i ) || OutOfTime( i ) ) return;
			var pos = _w.Position[i];
			if ( MathF.Abs( pos.X - point.X ) > radius || MathF.Abs( pos.Y - point.Y ) > radius ) return;
			var r = MathF.Min( _cam.LodDistMultiplier * _w.DrawDistance[i], radius );
			float dx = pos.X - point.X, dy = pos.Y - point.Y;
			if ( dx * dx + dy * dy <= r * r ) Request( i, Distance( point, pos ) );
		} );
	}

	// ------------------------------------------------------------------ salidas

	void AddToLodRenderList( int i, float dist, bool fading ) =>
		_lodList.Add( new LodEntry { Instance = i, Distance = dist, Fading = fading } );

	void AddLodChildRendered( int lod )
	{
		_rendered[lod]++;
		_counters.Add( lod );
	}

	void SetCounter( int i, int value )
	{
		_rendered[i] = value;
		_counters.Add( i );
	}

	/// <summary>
	/// <c>AddEntityToRenderList</c>. APROXIMACIÓN: en la banda de fundido, un modelo con LOD no se dibuja (se ve el LOD), salvo
	/// que su LOD todavía no esté listo (02k).
	/// </summary>
	void AddEntityToRenderList( int i, float dist, bool fading )
	{
		MarkInstantiate( i );
		if ( fading && _w.Lod[i] >= 0 && Ready( _w.Lod[i] ) ) return;
		if ( _renderFrame[i] == _frame ) return;
		_renderFrame[i] = _frame;
		Render.Add( i );
		if ( _w.BigBuilding[i] ) LodsDrawn++;
	}

	void MarkInstantiate( int i )
	{
		if ( _instanceFrame[i] == _frame ) return;
		_instanceFrame[i] = _frame;
		if ( Loaded( i ) ) Instantiate.Add( i );
	}

	/// <summary>
	/// <c>CStreaming::RequestModel</c>. Prioridad: distancia; APROXIMACIÓN: lo que está detrás de la cámara (que el juego no
	/// pide salvo a menos de 80 m) va después de lo de delante.
	/// </summary>
	void Request( int i, float dist )
	{
		var id = _map.Instances[i].Def.Id;
		var p = _w.Position[i] - _cam.Position;
		var behind = RwV3.Dot( p, _cam.Forward ) < 0f && dist > WorldVisibility.RequestRadiusOutside;
		var priority = behind ? dist + 100000f : dist;
		if ( !Requests.TryGetValue( id, out var old ) || priority < old ) Requests[id] = priority;
	}

	static float Distance( RwV3 a, RwV3 b ) => (a - b).Length;

	/// <summary>
	/// Comprobación del último <see cref="Scan"/> (para pruebas, recorre todo el mapa). <b>Huecos</b>: un detalle a menos de 300 m
	/// y dentro de su distancia de dibujo que no se dibuja mientras su LOD tampoco (se ve el vacío). <b>Faltan</b>: sin LOD, a
	/// menos de 100 m y dentro de su distancia, todavía sin dibujar (aparece al cargar; el juego hace lo mismo).
	/// </summary>
	/// <param name="ready">¿Existe el objeto de la instancia? Null = todo lo de <see cref="Render"/> se ve.</param>
	/// <param name="holesOut">Si no es null, recibe los detalles que quedan en hueco (pruebas: apuntar la cámara).</param>
	public (int Holes, int Missing) CountHoles( Func<int, bool> ready = null, List<int> holesOut = null )
	{
		int holes = 0, missing = 0;
		var drawn = _holesDrawn; // reusado: se llama cada cuadro en las pruebas (sin basura que mueva la medición)
		drawn.Clear();
		foreach ( var i in Render ) if ( ready == null || ready( i ) ) drawn.Add( i );
		var r0 = WorldVisibility.MaxLodDistance;
		for ( var i = 0; i < _w.Count; i++ )
		{
			if ( !_w.Included[i] || _w.Invisible[i] || _w.BigBuilding[i] || drawn.Contains( i ) || OutOfTime( i ) ) continue;
			var p = _w.Position[i];
			float dx = p.X - _cam.Position.X, dy = p.Y - _cam.Position.Y;
			if ( dx * dx + dy * dy > r0 * r0 ) continue;
			var lod = _w.Lod[i];
			var d = Distance( _w.Position[lod >= 0 ? lod : i], _cam.Position );
			var range = MathF.Min( _cam.LodDistMultiplier * _w.DrawDistance[i], _w.BoundRadius[i] + _cam.FarClip );
			if ( d >= range ) continue;
			if ( lod >= 0 ) { if ( !drawn.Contains( lod ) ) { holes++; holesOut?.Add( i ); } }
			else if ( d < 100f ) missing++;
		}
		return (holes, missing);
	}
}
