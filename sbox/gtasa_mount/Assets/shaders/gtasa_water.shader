// Agua de GTA San Andreas (tarea 02h). Port de lo que dibuja CWaterLevel::RenderWater (0x6EF650, gta-reversed WaterLevel.cpp +
// Ghidra): dos capas de la textura waterclear256 (de particle.txd), mezcladas con SRCALPHA / INVSRCALPHA, sin escribir
// profundidad, con niebla. Todo en gamma (D3D9 sin sRGB).
//
//   capa de 25 m   : uv = mundo(m) / 25   + TextureShiftFirst
//   capa de 12,5 m : uv = mundo(m) / 12,5 + TextureShiftSecond
//   color de capa  : color de vértice × tinte (agua plana: color del timecyc × 0,577 en el tinte; agua con olas: color del
//                    timecyc × el multiplicador de la ola en el vértice) × textura
//   alfa           : plana = capa 25 con alfa0 y capa 12,5 con alfa1; con olas, al revés (el juego dibuja primero la de 12,5)
//
// El juego dibuja las dos capas en dos pasadas con blend de alfa. Aquí van en una sola, con el mismo resultado:
//   resultado = fondo · (1 − a0)(1 − a1) + capa0 · a0 · (1 − a1) + capa1 · a1   →   un solo SRC_ALPHA/INV_SRC_ALPHA con
//   alfa total 1 − (1 − a0)(1 − a1) y el color promediado (la textura del agua no tiene alfa).
// La textura llega a la vértice en TexCoord con la posición del juego en metros (x, y): el shader calcula uv.
//
// Globales (Scene.RenderAttributes, los pone GtaWater): GtaWaterShift (xy = TextureShiftFirst U,V; zw = Second), GtaWaterAlpha
// (x = capa 0, y = capa 1, en 0–1).

// Módulo autónomo de Borealis (como gtasa_world.shader).
// HEADER: Description = "GTA SA: agua (dos capas de waterclear256, color del timecyc)";

#include "sbox/pass.slangh"

Mode( Forward );

#include "sbox/common_features.slangh"

	#include "sbox/shared.slangh"

struct VertexInput
{
	#include "sbox/common_vertex_input.slangh"
	// Mismo formato de vértice que los modelos del mundo (GtaModelVertex): el color de vértice del agua con olas.
	float4 vColor : COLOR0 < Semantic( Color ); >;
	float4 vGtaNight : TEXCOORD4 < Semantic( None ); >;
};

struct PixelInput
{
	#include "sbox/common_pixel_input.slangh"
};

	#include "sbox/vertex.slangh"

	[shader( "vertex" )] PixelInput MainVs( VertexInput i )
	{
		PixelInput o = ProcessVertex( i );
		o.vVertexColor = i.vColor;
		return FinalizeVertex( o );
	}

	BoolAttribute( renderbackfaces, true );
	BoolAttribute( DoNotCastShadows, true );
	BoolAttribute( translucent, true );

	// Mezcla y profundidad propias: el agua prueba profundidad y no la escribe (rwRENDERSTATEZWRITEENABLE 0).
	#define BLEND_MODE_ALREADY_SET
	#define DEPTH_STATE_ALREADY_SET
	RenderState( DepthEnable, true );
	RenderState( DepthFunc, GREATER_EQUAL );
	RenderState( DepthWriteEnable, false );
	RenderState( BlendEnable, true );
	RenderState( SrcBlend, SRC_ALPHA );
	RenderState( DstBlend, INV_SRC_ALPHA );
	RenderState( BlendOp, ADD );
	RenderState( SrcBlendAlpha, ONE );
	RenderState( DstBlendAlpha, INV_SRC_ALPHA );

	#include "sbox/pixel.slangh"

	// waterclear256 de particle.txd. Sin conversión sRGB al leer: el juego multiplica textura y color en gamma.
	CreateInputTexture2D( TextureColor, Linear, 8, "", "_color", "GTA SA,10/20", Default4( 1.0, 1.0, 1.0, 1.0 ) );
	Texture2D g_tColor < Channel( RGBA, Box( TextureColor ), Linear ); OutputFormat( DXT5 ); SrgbRead( false ); >;

	// Por material (GtaWater): tinte del color de vértice (0–1) y si es la malla con olas (1) o la plana (0).
	float3 g_vGtaWaterTint < Default3( 1.0, 1.0, 1.0 ); UiGroup( "GTA SA,10/30" ); >;
	int g_nGtaWaterDetail < Default( 0 ); UiGroup( "GTA SA,10/30" ); >;

	// Globales de la escena (GtaWater).
	float4 g_vGtaWaterShift < Attribute( "GtaWaterShift" ); Default4( 0.5, 0.5, 0.5, 0.5 ); >;
	float2 g_vGtaWaterAlpha < Attribute( "GtaWaterAlpha" ); Default2( 0.5, 0.5 ); >;

	[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
	{
		// Posición del juego en metros (x, y) → uv de cada capa.
		float2 world = i.vTextureCoords.xy;
		float3 tFirst = g_tColor.Sample( g_sAniso, world / 25.0 + g_vGtaWaterShift.xy ).rgb;
		float3 tSecond = g_tColor.Sample( g_sAniso, world / 12.5 + g_vGtaWaterShift.zw ).rgb;

		// Capa dibujada primero (A) y después (B).
		float3 tA = g_nGtaWaterDetail != 0 ? tSecond : tFirst;
		float3 tB = g_nGtaWaterDetail != 0 ? tFirst : tSecond;
		float3 tint = i.vVertexColor.rgb * g_vGtaWaterTint;
		float aA = saturate( g_vGtaWaterAlpha.x );
		float aB = saturate( g_vGtaWaterAlpha.y );

		float alpha = 1.0 - ( 1.0 - aA ) * ( 1.0 - aB );
		float3 gamma = ( tA * tint * aA * ( 1.0 - aB ) + tB * tint * aB ) / max( alpha, 1e-4 );

		Material m = Material::Init( i );
		m.Albedo = SrgbGammaToLinear( gamma );
		m.Opacity = alpha;
		m.Roughness = 1;
		m.Metalness = 0;

		float4 result = float4( SrgbGammaToLinear( saturate( gamma ) ), alpha );
		if ( g_bWireframeMode )
			return g_vWireframeColor;
		if ( g_bFogEnabled )
			result.rgb = Fog::Apply( m.WorldPosition, m.ScreenPosition.xy, result.rgb );
		return DoPostProcessing( m, result );
	}
