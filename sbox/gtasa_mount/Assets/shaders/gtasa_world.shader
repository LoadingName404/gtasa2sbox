// Shader del mundo de GTA San Andreas (tarea 02f). Port del pipeline de edificios de la versión PC
// (CCustomBuildingPipeline / CCustomBuildingDNPipeline, gta-reversed Pipelines/CustomBuilding/) sobre la luz de
// RenderWare D3D9 (librw d3d/shaders/default_VS.hlsl). Detalle y fuentes en docs/shaders.md.
//
// GTA SA (PC, todo en gamma: D3D9 sin sRGB):
//   prelight = lerp( día, noche, DNBalance )                    NVCPipelineProcess 0x5D6850 (en la CPU, por vértice)
//   color    = saturate( prelight + Amb · surfAmbient ) · colorMaterial      RW D3D9: emisivo = color de vértice,
//              (Amb solo si la geometría tiene rpGEOMETRYLIGHT)               ambiente del material = surfProps.ambient
//   salida   = color · textura; alfa = alfa del prelight · alfa del material · alfa de la textura
//   Edificios: DeActivateDirectional + SetAmbientColours (Amb del timecyc · CCoronas::LightsMult): sin luz direccional.
//   Geometría sin prelight (m_bLightObject, IsCBPCPipelineAttached 0x5D7F40): Amb_Obj + luz direccional + puntuales.
//
// s&box (APROXIMACIÓN, mejora gráfica): las luces de s&box (sol, puntuales) se suman sobre el albedo, escaladas por
// GtaPrelitLightScale (geometría con prelight: en el juego no reciben luz directa) y GtaObjectLightScale (sin prelight:
// es la luz direccional del juego). El color del juego se pasa a lineal (SrgbGammaToLinear) y se escribe tal cual.
//
// Globales (Scene.RenderAttributes, los pone la 02g con GtaWorldLighting): GtaDNBalance, GtaAmbient, GtaAmbientObj,
// GtaPrelitLightScale, GtaObjectLightScale, GtaIndirectScale.
//
// Alfa (static combos, ModelMaterials): F_ALPHA_TEST (recorte en el pase opaco), F_TRANSLUCENT (mezcla SRC_ALPHA,
// INV_SRC_ALPHA escribiendo profundidad + recorte en g_flGtaAlphaRef: el estado del juego), F_ADDITIVE (SRC_ALPHA, ONE:
// flag aditivo del IDE mientras se desvanece), F_NO_DEPTH_WRITE (flag NoZBufferWrite del IDE), F_RENDER_BACKFACES
// (flag DisableBackfaceCulling del IDE).

// Módulo autónomo de Borealis (como nfsc2sbox/nfsc_world.shader y los mounts de Facepunch).
// HEADER: Description = "GTA SA: mundo (prelight de día y de noche + ambiente del timecyc + luces de s&box)";

#include "sbox/pass.slangh"

Mode( Forward );
Mode( Depth, S_MODE_DEPTH );

#include "sbox/common_features.slangh"
	Feature( F_ALPHA_TEST, 0..1, "GTA SA" );
	Feature( F_TRANSLUCENT, 0..1, "GTA SA" );
	Feature( F_ADDITIVE, 0..1, "GTA SA" );
	Feature( F_NO_DEPTH_WRITE, 0..1, "GTA SA" );
	FeatureRule( Allow1( F_ALPHA_TEST, F_TRANSLUCENT, F_ADDITIVE ), "Un solo modo de alfa" );

	#include "sbox/shared.slangh"

	// Los StaticCombo están dentro de MainPs: Borealis da a cada etapa solo los combos declarados en su función de
	// entrada (docs/borealis.md). El vértice no tiene combos.

struct VertexInput
{
	#include "sbox/common_vertex_input.slangh"
	// Prelight de día (RwRGBA del DFF) y de noche (plugin de colores extra, en 0–1). GtaModelVertex del mount.
	float4 vColor : COLOR0 < Semantic( Color ); >;
	float4 vGtaNight : TEXCOORD4 < Semantic( None ); >;
};

struct PixelInput
{
	#include "sbox/common_pixel_input.slangh"
	// vVertexColor (TEXCOORD4) lleva el prelight de día; este, el de noche.
	float4 vGtaNight : TEXCOORD9;
};

	#include "sbox/vertex.slangh"

	[shader( "vertex" )] PixelInput MainVs( VertexInput i )
	{
		PixelInput o = ProcessVertex( i );
		// La mezcla día/noche va en el píxel (lineal en los dos, igual que hacerla por vértice como el juego): así el
		// vértice no lee globales y conserva su forma GPU-driven (docs/borealis.md).
		o.vVertexColor = i.vColor;
		o.vGtaNight = i.vGtaNight;
		return FinalizeVertex( o );
	}

	BoolAttribute( renderbackfaces, F_RENDER_BACKFACES ? true : false );
	BoolAttribute( DoNotCastShadows, F_DO_NOT_CAST_SHADOWS ? true : false );

	// Estados de mezcla y profundidad propios (pixel_states.slangh no los pisa con estos defines).
	#define BLEND_MODE_ALREADY_SET
	#define DEPTH_STATE_ALREADY_SET
	RenderState( DepthEnable, true );
	RenderState( DepthFunc, GREATER_EQUAL );
	#if S_NO_DEPTH_WRITE
		RenderState( DepthWriteEnable, false );
	#else
		// El juego escribe profundidad también al mezclar (rwRENDERSTATEZWRITEENABLE TRUE salvo NoZBufferWrite).
		RenderState( DepthWriteEnable, true );
	#endif
	#if S_ADDITIVE
		// SetupRenderFadingAtomic: rwRENDERSTATEDESTBLEND = rwBLENDONE (el origen sigue en SRCALPHA).
		BoolAttribute( translucent, true );
		RenderState( BlendEnable, true );
		RenderState( SrcBlend, SRC_ALPHA );
		RenderState( DstBlend, ONE );
		RenderState( BlendOp, ADD );
		RenderState( SrcBlendAlpha, ZERO );
		RenderState( DstBlendAlpha, ONE );
	#elif S_TRANSLUCENT
		// rwBLENDSRCALPHA, rwBLENDINVSRCALPHA (el estado por defecto del juego para todo lo que tiene alfa).
		RenderState( BlendEnable, true );
		RenderState( SrcBlend, SRC_ALPHA );
		RenderState( DstBlend, INV_SRC_ALPHA );
		RenderState( BlendOp, ADD );
		RenderState( SrcBlendAlpha, ONE );
		RenderState( DstBlendAlpha, INV_SRC_ALPHA );
	#elif S_ALPHA_TEST
		RenderState( AlphaToCoverageEnable, true );
	#endif

	#include "sbox/pixel.slangh"

	// Sin conversión sRGB al leer: el juego multiplica textura y color en gamma.
	CreateInputTexture2D( TextureColor, Linear, 8, "", "_color", "GTA SA,10/20", Default4( 1.0, 1.0, 1.0, 1.0 ) );
	Texture2D g_tColor < Channel( RGBA, Box( TextureColor ), Linear ); OutputFormat( DXT5 ); SrgbRead( false ); >;

	// Por material (ModelMaterials).
	// Color del material (RwRGBA / 255), ya blanco si la geometría no tiene rpGEOMETRYMODULATEMATERIALCOLOR.
	float4 g_vGtaMaterialColor < Default4( 1.0, 1.0, 1.0, 1.0 ); UiGroup( "GTA SA,10/30" ); >;
	// surfProps.ambient del material (multiplica la luz ambiente).
	float g_flGtaSurfAmbient < Default( 1.0 ); UiGroup( "GTA SA,10/30" ); >;
	// 0 = prelight sin luz (sin rpGEOMETRYLIGHT); 1 = prelight + Amb; 2 = sin prelight, con luz (Amb_Obj + luces);
	// 3 = sin prelight ni luz (el juego lo dibuja negro: CustomPipeRenderCB pone TFACTOR 0xFF000000).
	int g_nGtaLighting < Default( 1 ); UiGroup( "GTA SA,10/30" ); >;
	// Referencia del alpha test con mezcla (F_TRANSLUCENT), en 0–1: rwRENDERSTATEALPHATESTFUNCTIONREF / 255.
	float g_flGtaAlphaRef < Default( 0.0 ); UiGroup( "GTA SA,10/30" ); >;

	// Globales de la escena (atributos de cámara: Scene.RenderAttributes; GtaWorldLighting).
	// CCustomBuildingDNPipeline::m_fDNBalanceParam: 0 = día, 1 = noche.
	float g_flGtaDNBalance < Attribute( "GtaDNBalance" ); Default( 0.0 ); >;
	// Luz ambiente de los edificios: Amb del timecyc · CCoronas::LightsMult (SetLightsWithTimeOfDayColour), 0–1.
	float3 g_vGtaAmbient < Attribute( "GtaAmbient" ); Default3( 0.0, 0.0, 0.0 ); >;
	// Luz ambiente de los objetos sin prelight: Amb_Obj · LightsMult.
	float3 g_vGtaAmbientObj < Attribute( "GtaAmbientObj" ); Default3( 0.0, 0.0, 0.0 ); >;
	// Cuánto suman las luces de s&box (APROXIMACIÓN; decidido con el usuario el 2026-12-12: 0 con prelight, como el
	// juego, y 1 sin prelight, que en el juego recibe la direccional; docs/shaders.md).
	float g_flGtaPrelitLightScale < Attribute( "GtaPrelitLightScale" ); Default( 0.0 ); >;
	float g_flGtaObjectLightScale < Attribute( "GtaObjectLightScale" ); Default( 1.0 ); >;
	// Luz indirecta de s&box (cielo, sondas) sobre el albedo: 0 = como el juego (lo ambiente ya está en el color).
	float g_flGtaIndirectScale < Attribute( "GtaIndirectScale" ); Default( 0.0 ); >;

	[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
	{
		StaticCombo( S_ALPHA_TEST, F_ALPHA_TEST, Sys( ALL ) );
		StaticCombo( S_TRANSLUCENT, F_TRANSLUCENT, Sys( ALL ) );
		StaticCombo( S_ADDITIVE, F_ADDITIVE, Sys( ALL ) );
		StaticCombo( S_NO_DEPTH_WRITE, F_NO_DEPTH_WRITE, Sys( ALL ) );
		StaticCombo( S_RENDER_BACKFACES, F_RENDER_BACKFACES, Sys( ALL ) );
		// Un solo modo de alfa; sin profundidad solo con mezcla normal (en los datos no hay aditivo + NoZBufferWrite).
		// Una variante podada no falla: Borealis la compila al dibujarla ("missing variant").
		StaticComboRule( Allow1( S_ALPHA_TEST, S_TRANSLUCENT, S_ADDITIVE ) );
		StaticComboRule( Requires1( S_NO_DEPTH_WRITE, S_TRANSLUCENT ) );

		float4 tex = g_tColor.Sample( g_sAniso, i.vTextureCoords.xy );

		// Prelight de día/noche (NVCPipelineProcess: lerp por vértice con DNBalance recortado a 0–1).
		float4 prelit = lerp( i.vVertexColor, i.vGtaNight, saturate( g_flGtaDNBalance ) );
		float3 light;
		float vertexAlpha = 1;
		[branch]
		if ( g_nGtaLighting <= 1 )
		{
			// Emisivo (D3DMCS_COLOR1) + ambiente × surfProps.ambient si la geometría tiene rpGEOMETRYLIGHT.
			light = prelit.rgb + ( g_nGtaLighting == 1 ? g_vGtaAmbient * g_flGtaSurfAmbient : 0 );
			vertexAlpha = prelit.a;
		}
		else if ( g_nGtaLighting == 2 )
			light = g_vGtaAmbientObj * g_flGtaSurfAmbient; // + la direccional: las luces de s&box, abajo
		else
			light = 0;
		// librw default_VS: clamp antes del color del material (como el D3D9 fijo de RW).
		float3 gta = saturate( light ) * g_vGtaMaterialColor.rgb * tex.rgb;
		float alpha = vertexAlpha * g_vGtaMaterialColor.a * tex.a;

		Material m = Material::Init( i );
		m.Albedo = SrgbGammaToLinear( g_vGtaMaterialColor.rgb * tex.rgb );
		m.Opacity = alpha;
		m.Roughness = 1;
		m.Metalness = 0;

		#if S_TRANSLUCENT || S_ADDITIVE
			// El juego recorta también lo que mezcla: alfa ≤ ref (D3DCMP_GREATER) no se dibuja ni escribe profundidad.
			clip( alpha - g_flGtaAlphaRef - 0.5 / 255.0 );
		#endif

		#if S_MODE_DEPTH
			return ShadingModelStandard::Shade( m );
		#endif

		float3 baked = SrgbGammaToLinear( gta );

		#if S_ADDITIVE
			// SRC_ALPHA, ONE. La niebla ya está en el destino: solo atenúa.
			float4 add = float4( baked, alpha );
			if ( g_bFogEnabled )
				add.a *= Fog::Transmittance( m.WorldPosition, m.ScreenPosition.xy );
			return add;
		#else
			AdjustAlphaToCoverage( m );

			float dynamicScale = g_nGtaLighting <= 1 ? g_flGtaPrelitLightScale : ( g_nGtaLighting == 2 ? g_flGtaObjectLightScale : 0 );
			float3 color = baked;
			[branch]
			if ( dynamicScale > 0 || g_flGtaIndirectScale > 0 )
			{
				LightingTerms_t lightingTerms = InitLightingTerms();
				CombinerInput ci = ShadingModelStandard::MaterialToCombinerInput( m );
				ComputeDirectLighting( lightingTerms, ci );
				CalculateIndirectLighting( lightingTerms, ci );
				color += ( lightingTerms.vDiffuse.rgb * dynamicScale + lightingTerms.vIndirectDiffuse.rgb * g_flGtaIndirectScale ) * ci.vDiffuseColor.rgb;
			}

			float4 result = float4( color, m.Opacity );
			if ( g_bWireframeMode )
				return g_vWireframeColor;
			if ( g_bFogEnabled )
				result.rgb = Fog::Apply( m.WorldPosition, m.ScreenPosition.xy, result.rgb );
			return DoPostProcessing( m, result );
		#endif
	}
