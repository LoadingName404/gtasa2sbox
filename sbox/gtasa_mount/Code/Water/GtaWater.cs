using GtaSa.Formats.Water;
using GtaSa.Formats.Weather;

namespace GtaSa.Mount;

/// <summary>
/// Agua de San Andreas (tarea 02h): el port de <c>CWaterLevel::RenderWater</c> (0x6EF650) sobre los polígonos de
/// <c>water.dat</c> (<see cref="GtaWaterData"/>, <see cref="GameWater"/>). Dos mallas que sigue a la cámara:
/// <list type="bullet">
/// <item><b>Plana</b>: todos los polígonos visibles y el océano de los bloques fuera del mundo, sin olas, recortados para dejar
/// libre el rectángulo de la cámara. Se rearma al cambiar ese rectángulo (cada 2 m de avance).</item>
/// <item><b>Con olas</b>: malla de 2 m en ±48 m de la cámara; cada vértice sube con las tres olas del juego
/// (<see cref="GameWater.CalculateWaves"/>) y toma el color del agua del timecyc × el brillo de la ola. Se arma cada cuadro.</item>
/// </list>
/// Material: <c>gtasa_water.shader</c> (dos capas de <c>waterclear256</c>, mezcla de alfa, sin escribir profundidad, con niebla).
/// Color y alfa vienen del timecyc (02g, <see cref="GtaTimeOfDay"/>); <c>Wavyness</c> y <c>SunGlare</c> del clima. API para el
/// resto del mapa: <see cref="TryGetWaterLevel"/>.
/// <para>
/// APROXIMACIÓN: sin la sección de fondo marino del juego (<c>seabd32</c>, bajo el agua en los bordes del mundo), sin niebla
/// bajo el agua ni estelas, sin reflejos ni refracción; el nado y la flotación usan cajas (<see cref="GtaWaterVolumes"/>), sin olas.
/// </para>
/// </summary>
[Title( "GTA SA: agua" ), Category( "GTA SA" ), Icon( "water" )]
public sealed class GtaWater : Component, Component.ExecuteInEditor
{
	/// <summary>El componente activo (para consultar el nivel del agua).</summary>
	public static GtaWater Current { get; private set; }

	/// <summary>Cámara que hace de <c>TheCamera</c>. Vacía = la cámara principal de la escena.</summary>
	[Property, Group( "Opciones" )] public CameraComponent CameraOverride { get; set; }

	/// <summary>Volúmenes de agua (triggers con la etiqueta <c>water</c>) para nadar y flotar con el jugador de Sandbox.</summary>
	[Property, Group( "Opciones" )] public bool Volumes { get; set; } = true;

	/// <summary>Si true, dibuja solo la malla con olas (para depurar).</summary>
	[Property, Group( "Depuración" )] public bool OnlyDetail { get; set; }

	/// <summary>Si true, no dibuja la malla con olas (para depurar).</summary>
	[Property, Group( "Depuración" )] public bool OnlyFlat { get; set; }

	GameWater _water;
	readonly WaterTextureShift _shift = new();
	uint _nowMs;
	GameObject _root, _volumes;
	Material _flatMaterial, _detailMaterial;
	DynamicMesh _flat, _detail;
	bool _loading;
	WaterRange _lastRange;
	long _lastOceanKey = long.MinValue;
	readonly List<WaterVert> _fv = new(), _dv = new();
	readonly List<int> _fi = new(), _di = new();

	// Estado del cuadro para las consultas de nivel.
	float _wavyness = 0.5f;

	/// <summary>Diagnóstico: triángulos de la malla plana y de la malla con olas del último cuadro, y si el shader compiló.</summary>
	public int FlatTriangles => _fi.Count / 3;
	public int DetailTriangles => _di.Count / 3;
	public bool Ready => _flat != null && _detail != null;

	protected override void OnEnabled()
	{
		Current = this;
		_water = GtaWaterData.Water;
		_ = LoadAsync();
	}

	protected override void OnDisabled()
	{
		if ( Current == this ) Current = null;
		WaterShader.CancelPending();
		DestroyObjects();
	}

	void DestroyObjects()
	{
		if ( _root.IsValid() ) _root.Destroy();
		if ( _volumes.IsValid() ) _volumes.Destroy();
		_root = _volumes = null;
		_flat = _detail = null;
		_flatMaterial = _detailMaterial = null;
		_lastRange = default;
		_lastOceanKey = long.MinValue;
	}

	async Task LoadAsync()
	{
		if ( _loading ) return;
		_loading = true;
		try
		{
			var shader = await WaterShader.LoadAsync();
			if ( shader == null || !this.IsValid() || !Enabled ) return;
			await GameTask.MainThread();
			if ( !this.IsValid() || !Enabled ) return;

			var texture = Texture.Load( "mount://gtasa/txd/particle/waterclear256.vtex" ) ?? Texture.White;
			Material Make( string name, bool detail )
			{
				var m = Material.Create( name, shader );
				m.Set( "g_tColor", texture );
				m.Set( "g_nGtaWaterDetail", detail ? 1 : 0 );
				m.Set( "g_vGtaWaterTint", Vector3.One );
				return m;
			}
			_flatMaterial = Make( "gtasa/water/flat", false );
			_detailMaterial = Make( "gtasa/water/detail", true );

			_root = new GameObject( GameObject, true, "GTA SA: agua" );
			_root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			_flat = new DynamicMesh( _root, "Agua plana", _flatMaterial );
			_detail = new DynamicMesh( _root, "Agua con olas", _detailMaterial );
			if ( Volumes && _water != null ) _volumes = GtaWaterVolumes.Build( GameObject, _water );
		}
		finally { _loading = false; }
	}

	CameraComponent ActiveCamera => CameraOverride.IsValid() ? CameraOverride : Scene?.Camera;

	protected override void OnUpdate()
	{
		if ( _water == null ) _water = GtaWaterData.Water;
		if ( _water == null || _flat == null || _detail == null || !_flat.Valid ) return;

		var camera = ActiveCamera;
		if ( !camera.IsValid() ) return;
		// CGame::CanSeeWaterFromCurrArea (02j): dentro de un interior no se dibuja el agua del mundo.
		if ( !GtaInteriors.CanSeeWater ) { _flat.Enabled = false; _detail.Enabled = false; return; }

		var deltaMs = Math.Clamp( Time.Delta * 1000f, 0f, 1000f );
		_nowMs = unchecked( _nowMs + (uint)MathF.Round( deltaMs ) );
		var timeStep = Math.Clamp( deltaMs / 20f, 0.00001f, 3f );

		var tod = GtaTimeOfDay.Current;
		var colours = tod?.TimeCycle?.CurrentColours;
		var weather = tod?.GameWeather;
		_wavyness = weather?.Wavyness ?? 0.5f;
		var sunGlare = weather?.SunGlare ?? 0f;
		// Colores del agua del timecyc (sin timecyc: un azul de día de LS).
		float wr = colours?.WaterRed ?? 60f, wg = colours?.WaterGreen ?? 100f, wb = colours?.WaterBlue ?? 125f, wa = colours?.WaterAlpha ?? 180f;
		var farClip = tod != null && tod.HasColours ? tod.FarClipMeters : 800f;

		_shift.Update( timeStep, 0f, 0f, _nowMs, _wavyness );
		GameWater.LayerAlphas( wa, out var a0, out var a1 );
		Scene.RenderAttributes.Set( "GtaWaterShift", new Vector4( _shift.FirstU, _shift.FirstV, _shift.SecondU, _shift.SecondV ) );
		Scene.RenderAttributes.Set( "GtaWaterAlpha", new Vector2( a0 / 255f, a1 / 255f ) );
		// Plana: color del agua × 0,577 (GetWaterColorForRendering). Con olas: el color va en el vértice.
		_flatMaterial.Set( "g_vGtaWaterTint", new Vector3( wr, wg, wb ) * (0.577f / 255f) );

		var cam = GtaSpaceSbox.ToGta( camera.WorldPosition );
		var range = WaterRange.AroundCamera( cam.X, cam.Y );
		// Los bloques de océano que entran o salen del radio: se rearma al cambiar el bloque de la cámara.
		var oceanKey = (long)MathF.Floor( cam.X / 250f ) * 100000L + (long)MathF.Floor( cam.Y / 250f );
		if ( !range.Equals( _lastRange ) || oceanKey != _lastOceanKey )
		{
			_lastRange = range;
			_lastOceanKey = oceanKey;
			WaterGeometry.BuildFlat( _water, range, cam.X, cam.Y, farClip + 500f, _fv, _fi );
			_flat.Update( _fv, _fi );
		}
		_flat.Enabled = !OnlyDetail;

		WaterGeometry.BuildDetail( _water, range, cam.X, cam.Y, _nowMs, _wavyness, sunGlare,
			(byte)Math.Clamp( wr, 0f, 255f ), (byte)Math.Clamp( wg, 0f, 255f ), (byte)Math.Clamp( wb, 0f, 255f ), _dv, _di );
		_detail.Update( _dv, _di );
		_detail.Enabled = !OnlyFlat;
	}

	/// <summary>
	/// Nivel del agua con olas en un punto (<c>CWaterLevel::GetWaterLevel</c>): <paramref name="surfaceZ"/> es la altura de la
	/// superficie en unidades de s&amp;box. <paramref name="touchingWater"/>: el cuerpo ya está en el agua (si no, el agua a más de
	/// 3 m sobre él no cuenta). false si no hay agua en ese punto.
	/// </summary>
	public static bool TryGetWaterLevel( Vector3 posSbox, out float surfaceZ, out Vector3 normal, bool touchingWater = true )
	{
		surfaceZ = 0;
		normal = Vector3.Up;
		var water = GtaWaterData.Water;
		if ( water == null ) return false;
		var p = GtaSpaceSbox.ToGta( posSbox );
		var c = Current;
		var ok = water.GetWaterLevel( p.X, p.Y, p.Z, touchingWater, c?._nowMs ?? 0u, c?._wavyness ?? 0.5f, out var level, out var nx, out var ny, out var nz );
		if ( !ok ) return false;
		surfaceZ = GtaSpaceSbox.ToSbox( level );
		normal = new Vector3( nx, ny, nz );
		return true;
	}
}

/// <summary>Malla dinámica de agua: un <see cref="Model"/> de una sola malla cuyos vértices se reescriben (<see cref="Mesh.SetVertexBufferData{T}"/>).</summary>
sealed class DynamicMesh
{
	readonly GameObject _go;
	readonly ModelRenderer _renderer;
	readonly Material _material;
	Mesh _mesh;
	int _vertexCapacity, _indexCapacity;
	readonly List<GtaModelVertex> _scratch = new();

	public DynamicMesh( GameObject parent, string name, Material material )
	{
		_material = material;
		_go = new GameObject( parent, true, name );
		_go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		_renderer = _go.AddComponent<ModelRenderer>();
	}

	public bool Valid => _go.IsValid();

	public bool Enabled
	{
		get => _renderer.IsValid() && _renderer.Enabled;
		set { if ( _renderer.IsValid() && _renderer.Enabled != value ) _renderer.Enabled = value; }
	}

	public void Update( List<WaterVert> verts, List<int> indices )
	{
		if ( !_renderer.IsValid() ) return;
		if ( verts.Count == 0 || indices.Count == 0 )
		{
			if ( _renderer.Enabled ) _renderer.Enabled = false;
			return;
		}

		_scratch.Clear();
		float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
		foreach ( var v in verts )
		{
			var p = GtaSpaceSbox.ToSbox( new GtaSa.Formats.Dff.RwV3( v.X, v.Y, v.Z ) );
			_scratch.Add( new GtaModelVertex
			{
				Position = p,
				Normal = Vector3.Up,
				Tangent = new Vector4( 1, 0, 0, 1 ),
				TexCoord = new Vector2( v.X, v.Y ),
				Color = new Color32( v.R, v.G, v.B, 255 ),
			} );
			if ( p.x < minX ) minX = p.x; if ( p.x > maxX ) maxX = p.x;
			if ( p.y < minY ) minY = p.y; if ( p.y > maxY ) maxY = p.y;
			if ( p.z < minZ ) minZ = p.z; if ( p.z > maxZ ) maxZ = p.z;
		}

		if ( _mesh == null || verts.Count > _vertexCapacity || indices.Count > _indexCapacity )
		{
			// Capacidad con margen: la malla con olas casi no cambia de tamaño; la plana, de poco.
			_vertexCapacity = Math.Max( 256, verts.Count * 5 / 4 );
			_indexCapacity = Math.Max( 768, indices.Count * 5 / 4 );
			var pad = new List<GtaModelVertex>( _scratch );
			while ( pad.Count < _vertexCapacity ) pad.Add( default );
			var idx = new List<int>( indices );
			while ( idx.Count < _indexCapacity ) idx.Add( 0 );
			_mesh = new Mesh( _material );
			_mesh.CreateVertexBuffer( pad.Count, pad );
			_mesh.CreateIndexBuffer( idx.Count, idx );
			_mesh.SetIndexRange( 0, indices.Count );
			_mesh.Bounds = new BBox( new Vector3( minX, minY, minZ - 8 ), new Vector3( maxX, maxY, maxZ + 8 ) );
			_renderer.Model = Model.Builder.WithName( $"gtasa/water/{_go.Name}" ).AddMesh( _mesh ).Create();
		}
		else
		{
			_mesh.SetVertexBufferData( _scratch, 0 );
			_mesh.SetIndexBufferData( indices, 0 );
			_mesh.SetIndexRange( 0, indices.Count );
			_mesh.Bounds = new BBox( new Vector3( minX, minY, minZ - 8 ), new Vector3( maxX, maxY, maxZ + 8 ) );
		}
		if ( !_renderer.Enabled ) _renderer.Enabled = true;
	}
}
