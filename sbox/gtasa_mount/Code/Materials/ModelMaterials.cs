using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Mount;

/// <summary>
/// Materiales de los modelos del juego con el shader del mundo (tarea 02f, <see cref="WorldShader"/>,
/// <c>gtasa_world.shader</c>; detalle en docs/shaders.md). Uno por combinación de textura, color, luz y modo de alfa,
/// compartido entre modelos.
/// <para>
/// Modo de alfa, como el juego (PC): una malla mezcla si su textura tiene alfa, si algún vértice tiene alfa de prelight
/// &lt; 255 o si el color del material tiene alfa &lt; 255 (<c>RxD3D9InstanceData.vertexAlpha</c> y
/// <c>rwRENDERSTATEVERTEXALPHAENABLE</c> en <c>CustomPipeRenderCB</c>). RenderWare D3D9 activa el alpha test junto con la
/// mezcla, con la referencia que ponga el render: 140 para los objetos normales (<c>CRenderer::RenderEverythingBarRoads</c>)
/// y 100 para los DrawLast, que van ordenados de atrás hacia adelante (<c>CVisibilityPlugins::RenderEntity</c>); 0 y sin
/// escribir profundidad con NoZBufferWrite. Aquí: F_TRANSLUCENT (mezcla + profundidad + recorte en la referencia).
/// </para>
/// <para>
/// El flag aditivo del IDE solo cambia la mezcla mientras el objeto se desvanece por distancia (<c>SetupRenderFadingAtomic</c>,
/// solo en la rama de <c>m_bDistanceFade</c> de <c>RenderEntity</c>); quieto se dibuja como DrawLast normal. El desvanecido
/// es de la 02e: <see cref="Get"/> con <c>fading: true</c> da la variante (F_ADDITIVE si el modelo es aditivo, referencia 0).
/// </para>
/// </summary>
public static class ModelMaterials
{
	/// <summary>Cómo recibe luz una geometría (<c>g_nGtaLighting</c> del shader).</summary>
	public enum Lighting
	{
		/// <summary>Prelight sin <c>rpGEOMETRYLIGHT</c>: solo el color de vértice.</summary>
		Prelit = 0,
		/// <summary>Prelight + ambiente del timecyc (<c>Amb</c>) × <c>surfProps.ambient</c>.</summary>
		PrelitAmbient = 1,
		/// <summary>Sin prelight, con luz: <c>Amb_Obj</c> + luz direccional (las luces de s&amp;box).</summary>
		LightObject = 2,
		/// <summary>Sin prelight ni luz: el juego lo dibuja negro.</summary>
		Unlit = 3,
	}

	/// <summary>
	/// Si true, lo que el juego mezcla en los objetos normales (referencia 140) se recorta en el pase opaco (F_ALPHA_TEST)
	/// en vez de mezclarse. APROXIMACIÓN para rendimiento (02k): pierde la transparencia parcial de 140–254 (vidrios).
	/// </summary>
	public static bool CutoutInsteadOfBlend { get; set; }

	/// <summary>Referencia del alpha test de los objetos normales fuera de los interiores (<c>RenderEverythingBarRoads</c>).</summary>
	public const int AlphaRefNormal = 140;
	/// <summary>Referencia de los DrawLast fuera de los interiores (<c>CVisibilityPlugins::RenderEntity</c>).</summary>
	public const int AlphaRefDrawLast = 100;

	static Dictionary<string, Material> _cache = new();
	static Texture _flatNormal;
	static Texture FlatNormal => _flatNormal ??= Texture.Create( 1, 1, ImageFormat.RGBA8888 ).WithName( "gtasa/flat_normal" ).WithData( new byte[] { 128, 128, 255, 255 } ).Finish();

	/// <summary>Olvida los materiales creados (para desarrollo, <see cref="WorldShader.ReloadAsync"/>).</summary>
	public static void Clear() => _cache = new();

	/// <summary>
	/// TXD donde buscar una textura de un modelo, como el juego: el TXD del IDE (<paramref name="txdHint"/> o
	/// <see cref="IdeModelInfo"/>) y sus padres (<c>txdp</c>, <c>CTxdStore</c> busca en el padre lo que no está en el hijo).
	/// Si el modelo no está en ningún IDE: el TXD con su mismo nombre y, si no, el primero del índice que la tenga.
	/// APROXIMACIÓN: lo último puede elegir una textura homónima de otro TXD. Null si no está en ninguno.
	/// </summary>
	public static string ResolveTxd( string texture, string model, string txdHint )
	{
		if ( string.IsNullOrEmpty( texture ) ) return null;
		var txd = txdHint ?? (IdeModelInfo.TryGet( model, out var def ) ? def.Txd : null);
		for ( var depth = 0; txd != null && depth < 8; depth++ )
		{
			if ( TxdIndex.TryGet( txd, texture, out _ ) ) return txd.ToLowerInvariant();
			txd = IdeModelInfo.TxdParent( txd );
		}
		if ( TxdIndex.TryGet( model, texture, out _ ) ) return model.ToLowerInvariant();
		return TxdIndex.FirstTxdWith( texture );
	}

	/// <summary>
	/// Material de un material de DFF dentro de la geometría <paramref name="g"/> del modelo <paramref name="model"/>.
	/// <paramref name="vertexAlpha"/> = algún vértice de la malla tiene alfa de prelight (día o noche) &lt; 255.
	/// <paramref name="fading"/> = variante para el desvanecido por distancia (02e). <paramref name="found"/> = false si
	/// la textura no está en la instalación (el juego la dibuja sin textura, con su color).
	/// </summary>
	public static Material Get( DffGeometry g, DffMaterial mat, string model, string txdHint, bool vertexAlpha, out bool found, bool fading = false )
	{
		found = true;
		var texName = mat.Texture?.Name;
		var txd = ResolveTxd( texName, model, txdHint );
		var texAlpha = false;
		if ( texName != null && (txd == null || !TxdIndex.TryGet( txd, texName, out texAlpha )) )
		{
			// Como RenderWare: si RwTextureRead no la encuentra, el material queda sin textura y se dibuja con su color
			// (pasa en el juego original: whitewall1 de hosbibal_sfw, cliffwall-64HV de tiny_rock…).
			found = false;
			texName = null;
			txd = null;
		}

		var ide = IdeModelInfo.TryGet( model, out var d ) ? d : default;
		// Con MODULATEMATERIALCOLOR el color del material multiplica la textura (y su alfa); sin él es blanco
		// (librw rwd3d.h setMaterial: color o blanco según Geometry::MODULATE).
		var c = g.ModulateMaterialColor ? mat.Color : new RwRgba( 255, 255, 255, 255 );
		var lighting = g.Prelit != null
			? ((g.Flags & DffGeometryFlags.Light) != 0 ? Lighting.PrelitAmbient : Lighting.Prelit)
			: ((g.Flags & DffGeometryFlags.Light) != 0 ? Lighting.LightObject : Lighting.Unlit);

		var drawLast = ide.Has( IdeFlags.DrawLast );
		var noZ = ide.Has( IdeFlags.NoZBufferWrite ) && (drawLast || fading);
		var blend = texAlpha || vertexAlpha || c.A < 255 || noZ || fading;
		var additive = fading && ide.Has( IdeFlags.Additive );
		// rwRENDERSTATEALPHATESTFUNCTIONREF. APROXIMACIÓN: en los interiores (CGame::currArea ≠ 0) el juego usa otra
		// referencia (0 para los DrawLast, la que quede para los demás); los interiores son de la 02j.
		var alphaRef = !blend ? 0 : fading || noZ ? 0 : drawLast ? AlphaRefDrawLast : AlphaRefNormal;
		var mode = !blend ? "o" : additive ? "a" : !drawLast && !fading && CutoutInsteadOfBlend ? "c" : noZ ? "tz" : "t";
		var backfaces = ide.Has( IdeFlags.DisableBackfaceCulling );

		var shader = WorldShader.Current;
		var key = $"{txd ?? "-"}/{texName ?? "-"}/{c.R:x2}{c.G:x2}{c.B:x2}{c.A:x2}/{mat.Ambient:0.###}/{(int)lighting}/{mode}{alphaRef}{(backfaces ? "/2s" : "")}{(shader == null ? "/cx" : "")}";
		if ( _cache.TryGetValue( key, out var m ) ) return m;

		Texture tex = Texture.White;
		if ( texName != null )
		{
			tex = Texture.Load( $"mount://gtasa/txd/{txd}/{texName.ToLowerInvariant()}.vtex" );
			if ( tex == null || !tex.IsValid() ) { found = false; tex = Texture.White; }
		}

		var name = $"gtasa/materials/{key.Replace( '/', '_' )}";
		m = shader != null ? WorldMaterial( name, shader, tex, c, mat.Ambient, lighting, mode, alphaRef, backfaces )
			: ComplexMaterial( name, tex, c, blend, backfaces );
		return _cache[key] = m;
	}

	/// <summary>
	/// Material de la vegetación procedural (02l, <c>CPlantMgr::Render</c>): textura <paramref name="tex"/> con el color y el alfa del vértice (sin luz: el juego
	/// pone el color de <c>plants.dat</c> × la luz de la superficie), recorte por alfa (F_ALPHA_TEST, referencia ~0,02).
	/// APROXIMACIÓN: el juego mezcla (SRC_ALPHA / INV_SRC_ALPHA, sin escribir profundidad), pero esa variante del shader del mundo no se dibuja con estas mallas dinámicas (probado en Play 2026-12-13); el recorte sí. Con el shader del mundo no compilado cae en <c>complex</c>.
	/// </summary>
	public static Material ForPlants( string key, Texture tex )
	{
		var cacheKey = "plants/" + key;
		if ( _cache.TryGetValue( cacheKey, out var m ) ) return m;
		var shader = WorldShader.Current;
		var white = new RwRgba( 255, 255, 255, 255 );
		var name = $"gtasa/materials/{cacheKey.Replace( '/', '_' )}";
		m = shader != null ? WorldMaterial( name, shader, tex, white, 1f, Lighting.Prelit, "c", 5, true ) : ComplexMaterial( name, tex, white, true, true );
		return _cache[cacheKey] = m;
	}

	static Material WorldMaterial( string name, Shader shader, Texture tex, RwRgba c, float surfAmbient, Lighting lighting, string mode, int alphaRef, bool backfaces )
	{
		var m = Material.Create( name, shader );
		m.Set( "g_tColor", tex );
		m.Set( "g_vGtaMaterialColor", new Vector4( c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f ) );
		m.Set( "g_flGtaSurfAmbient", surfAmbient );
		m.Set( "g_nGtaLighting", (int)lighting );
		m.Set( "g_flGtaAlphaRef", alphaRef / 255f );
		switch ( mode )
		{
			case "a": m.SetFeature( "F_ADDITIVE", 1 ); break;
			case "t": m.SetFeature( "F_TRANSLUCENT", 1 ); break;
			case "tz": m.SetFeature( "F_TRANSLUCENT", 1 ); m.SetFeature( "F_NO_DEPTH_WRITE", 1 ); break;
			case "c":
				m.SetFeature( "F_ALPHA_TEST", 1 );
				m.Set( "g_flAlphaTestReference", (alphaRef + 0.5f) / 255f );
				break;
		}
		if ( backfaces ) m.SetFeature( "F_RENDER_BACKFACES", 1 );
		return m;
	}

	/// <summary>
	/// Respaldo si el shader del mundo no compiló: <c>complex.shader</c> con la textura. APROXIMACIÓN: ignora el prelight
	/// (luz de s&amp;box sola) y el orden de dibujo del juego.
	/// </summary>
	static Material ComplexMaterial( string name, Texture tex, RwRgba c, bool blend, bool backfaces )
	{
		var m = Material.Create( name, "shaders/complex.shader" );
		m.Set( "g_tColor", tex );
		// Material.Create deja texturas de prueba (cuadros) en g_tNormal y g_tAmbientOcclusion: asignarlas siempre.
		m.Set( "g_tNormal", FlatNormal );
		m.Set( "g_tAmbientOcclusion", Texture.White );
		m.Set( "g_flMetalness", 0f );
		m.Set( "g_flRoughnessScaleFactor", 1f );
		if ( c.R != 255 || c.G != 255 || c.B != 255 )
			m.Set( "g_vColorTint", new Vector3( c.R / 255f, c.G / 255f, c.B / 255f ) );
		if ( c.A < 255 )
		{
			m.SetFeature( "F_TRANSLUCENT", 1 );
			m.Set( "g_flOpacityScale", c.A / 255f );
		}
		else if ( blend )
		{
			m.SetFeature( "F_ALPHA_TEST", 1 );
			m.Set( "g_flAlphaTestReference", 0.5f );
		}
		if ( backfaces ) m.SetFeature( "F_RENDER_BACKFACES", 1 );
		return m;
	}
}
