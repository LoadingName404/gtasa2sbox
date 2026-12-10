using GtaSa.Formats.Dff;

namespace GtaSa.Mount;

/// <summary>
/// Materiales PROVISIONALES de los modelos, hasta el shader del mundo (tarea 02f): <c>complex.shader</c> con la textura
/// del TXD. APROXIMACIÓN: complex ignora el color de vértice (prelight de día y de noche), así que los modelos se ven
/// con la luz de s&amp;box y sin luz horneada; el alfa es alpha test (textura con alfa) o translúcido (color del material
/// con alfa &lt; 255), sin el orden de dibujo ni la referencia de alfa del juego. Lo reemplaza la 02f.
/// </summary>
static class ModelMaterials
{
	static Dictionary<string, Material> _cache = new();
	static Texture _flatNormal;

	static Texture FlatNormal => _flatNormal ??= Texture.Create( 1, 1, ImageFormat.RGBA8888 ).WithName( "gtasa/flat_normal" ).WithData( new byte[] { 128, 128, 255, 255 } ).Finish();

	/// <summary>
	/// TXD donde buscar una textura de un modelo. Orden: el TXD que diga el IDE (<paramref name="txdHint"/>, cuando lo
	/// pase la 02d/02e); el TXD con el mismo nombre que el modelo; y si no, el primer TXD del índice que la tenga.
	/// APROXIMACIÓN: lo último puede elegir una textura homónima de otro TXD; el juego usa el TXD del IDE y su padre
	/// (<c>txdp</c>). Null si no está en ninguno.
	/// </summary>
	public static string ResolveTxd( string texture, string model, string txdHint )
	{
		if ( string.IsNullOrEmpty( texture ) ) return null;
		if ( txdHint != null && TxdIndex.TryGet( txdHint, texture, out _ ) ) return txdHint.ToLowerInvariant();
		if ( TxdIndex.TryGet( model, texture, out _ ) ) return model.ToLowerInvariant();
		return TxdIndex.FirstTxdWith( texture );
	}

	/// <summary>Material de un material de DFF. <paramref name="modulate"/> = <c>rpGEOMETRYMODULATEMATERIALCOLOR</c>.</summary>
	public static Material Get( DffMaterial mat, string model, string txdHint, bool modulate, out bool found )
	{
		found = true;
		var texName = mat.Texture?.Name;
		var txd = ResolveTxd( texName, model, txdHint );
		var hasAlpha = false;
		if ( texName != null && (txd == null || !TxdIndex.TryGet( txd, texName, out hasAlpha )) )
		{
			// Como RenderWare: si RwTextureRead no la encuentra, el material queda sin textura y se dibuja con su color.
			// Pasa en el juego original (p. ej. whitewall1 de hosbibal_sfw y cliffwall-64HV de tiny_rock no están en
			// ningún TXD de la instalación).
			found = false;
			texName = null;
			txd = null;
		}

		// Con MODULATEMATERIALCOLOR el color del material multiplica la textura (y su alfa); sin él no cuenta.
		var c = modulate ? mat.Color : new RwRgba( 255, 255, 255, 255 );
		var translucent = c.A < 255;
		var key = $"{txd ?? "-"}/{texName ?? "-"}/{c.R:x2}{c.G:x2}{c.B:x2}{c.A:x2}";
		if ( _cache.TryGetValue( key, out var m ) ) return m;

		m = Material.Create( $"gtasa/materials/{key.Replace( '/', '_' )}", "shaders/complex.shader" );
		Texture tex = Texture.White;
		if ( texName != null )
		{
			tex = Texture.Load( $"mount://gtasa/txd/{txd}/{texName.ToLowerInvariant()}.vtex" );
			if ( tex == null || !tex.IsValid() ) { found = false; tex = Texture.White; }
		}
		Shade( m, tex );
		if ( c.R != 255 || c.G != 255 || c.B != 255 )
			m.Set( "g_vColorTint", new Vector3( c.R / 255f, c.G / 255f, c.B / 255f ) );
		if ( translucent )
		{
			m.SetFeature( "F_TRANSLUCENT", 1 );
			m.Set( "g_flOpacityScale", c.A / 255f );
		}
		else if ( hasAlpha )
		{
			m.SetFeature( "F_ALPHA_TEST", 1 );
			m.Set( "g_flAlphaTestReference", 0.5f );
		}
		return _cache[key] = m;
	}

	static void Shade( Material m, Texture color )
	{
		m.Set( "g_tColor", color );
		// Material.Create deja texturas de prueba (cuadros) en g_tNormal y g_tAmbientOcclusion: asignarlas siempre.
		m.Set( "g_tNormal", FlatNormal );
		m.Set( "g_tAmbientOcclusion", Texture.White );
		m.Set( "g_flMetalness", 0f );
		m.Set( "g_flRoughnessScaleFactor", 1f );
	}
}
