// GENERADO por _scripts/embed_mount_shaders.py desde sbox/gtasa_mount/Assets/shaders. No editar aquí: editar el
// .shader y volver a correr el script.
namespace GtaSa.Mount;

/// <summary>Fuente de los shaders del mount, para el cliente (que no monta la carpeta Assets del mount).</summary>
public static class ShaderSources
{
	/// <summary>Fuente por ruta (<c>shaders/&lt;nombre&gt;.shader</c>), o null.</summary>
	public static string Get( string path ) => path switch
	{
		"shaders/gtasa_sky.shader" => GtasaSky,
		"shaders/gtasa_water.shader" => GtasaWater,
		"shaders/gtasa_world.shader" => GtasaWorld,
		_ => null,
	};

	const string GtasaSky = @"// Cielo de GTA San Andreas (tarea 02g). Port de lo que el juego dibuja detrás del mundo, todo en gamma (D3D9 sin sRGB):
//   - CClouds::RenderSkyPolys (0x714650): planos verticales a 30 m delante de la cámara (según su frente horizontal),
//     colores por vértice: arriba de +0,5 (alto/distancia) el cielo de arriba, de +0,5 a 0 degradado arriba→abajo, de 0
//     a −0,1 el color del horizonte, de −0,1 a −0,3 horizonte→gris, debajo el gris (m_BelowHorizonGrey ya mezclado).
//     Techo y piso detrás de la cámara con el color de arriba y el gris.
//   - CClouds::Render (0x713950), sprites aditivos ONE/ONE: luna (coronamoon), estrellas del logo R* (coronastar), 12
//     nubes bajas (cloud1) y arco iris (coronastar).
//   - CCoronas (después del mundo, aditivas): las dos coronas del sol (coronastar).
// Los sprites de CSprite miden W/z·70/FOV píxeles por unidad: aquí son cuadros en el plano de la vista, a la profundidad
// del sprite, de 1,4 × 1,05 m por unidad (FOV 70 en 4:3; GameSky.SpriteHalfSize). Colores, tamaños y posiciones los
// calcula la biblioteca (GameSky) y llegan por material (GtaSky.cs).
//
// s&box: el cielo se dibuja detrás de todo (como nfsc_sky: profundidad fija al fondo, GREATER_EQUAL, sin escribirla).
// APROXIMACIÓN: los planos del juego tienen bordes (±1,4 × 30 m de ancho); aquí no, el degradado sigue a los costados.
// La suma se satura y se pasa a lineal al final (el juego la hacía en un framebuffer de 8 bits).

// Módulo autónomo de Borealis (como gtasa_world.shader).
// HEADER: Description = ""GTA SA: cielo (degradado, sol, luna, estrellas, nubes bajas y arco iris del juego)"";

#include ""sbox/pass.slangh""

Mode( Forward );

#include ""sbox/shared.slangh""

struct VertexInput
{
	float4 vPositionOs : POSITION < Semantic( PosXyz ); >;
};

struct PixelInput
{
	// Dirección desde la cámara (ejes de s&box = ejes del juego).
	float3 vDir : TEXCOORD1;
	float4 vPositionPs : SV_Position;
};

	#include ""sbox/system.slangh""

	[shader( ""vertex"" )] PixelInput MainVs( VertexInput i )
	{
		PixelInput o;
		float3 dir = normalize( i.vPositionOs.xyz );
		o.vDir = dir;
		// Posición en pantalla desde un punto cercano en esa dirección y profundidad al fondo (profundidad inversa): con
		// el cielo a la distancia del far, el ZFar de la distancia de dibujo del juego lo recortaba (nfsc_sky).
		o.vPositionPs = Position3WsToPs( g_vCameraPositionWs.xyz + dir * 1000.0 );
		o.vPositionPs.z = o.vPositionPs.w * 1e-7;
		return o;
	}

	RenderState( CullMode, NONE );
	RenderState( DepthWriteEnable, false );
	RenderState( DepthEnable, true );
	RenderState( DepthFunc, GREATER_EQUAL );
	BoolAttribute( sky, true );
	BoolAttribute( DoNotCastShadows, true );

	// Texturas de particle.txd (fondo negro: se suman tal cual). Sin sRGB: el juego trabaja en gamma.
	CreateInputTexture2D( TextureStar, Linear, 8, """", ""_color"", ""GTA SA,10/10"", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaStar < Channel( RGBA, Box( TextureStar ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	CreateInputTexture2D( TextureMoon, Linear, 8, """", ""_color"", ""GTA SA,10/20"", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaMoon < Channel( RGBA, Box( TextureMoon ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	CreateInputTexture2D( TextureCloud, Linear, 8, """", ""_color"", ""GTA SA,10/30"", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaCloud < Channel( RGBA, Box( TextureCloud ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	SamplerState g_sGtaSky < Filter( BILINEAR ); AddressU( CLAMP ); AddressV( CLAMP ); >;

	// Todo en 0–1 (gamma) y en metros del juego; lo pone GtaSky cada cuadro.
	float g_flGtaInchesPerMeter < Default( 39.3701 ); UiGroup( ""GTA SA,20/10"" ); >;
	float3 g_vGtaSkyTop < Default3( 0.35, 0.7, 1.0 ); UiGroup( ""GTA SA,20/20"" ); >;
	float3 g_vGtaSkyBottom < Default3( 0.6, 0.75, 0.85 ); UiGroup( ""GTA SA,20/30"" ); >;
	float3 g_vGtaBelowHorizon < Default3( 0.24, 0.24, 0.24 ); UiGroup( ""GTA SA,20/40"" ); >;
	// Sol: posición respecto de la cámara, color de cada corona y medios tamaños (núcleo xy, corona zw).
	float3 g_vGtaSunOffset < Default3( 0.0, 0.0, 1000.0 ); UiGroup( ""GTA SA,30/10"" ); >;
	float3 g_vGtaSunCore < Default3( 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,30/20"" ); >;
	float3 g_vGtaSunCorona < Default3( 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,30/30"" ); >;
	float4 g_vGtaSunSizes < Default4( 1.0, 1.0, 1.0, 1.0 ); UiGroup( ""GTA SA,30/40"" ); >;
	float3 g_vGtaMoon < Default3( 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,40/10"" ); >;
	float2 g_vGtaMoonSize < Default2( 14.0, 10.5 ); UiGroup( ""GTA SA,40/20"" ); >;
	// Brillo de las 12 estrellas (11 de la R + el asterisco).
	float4 g_vGtaStars0 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,40/30"" ); >;
	float4 g_vGtaStars1 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,40/40"" ); >;
	float4 g_vGtaStars2 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,40/50"" ); >;
	float3 g_vGtaLowClouds < Default3( 0.0, 0.0, 0.0 ); UiGroup( ""GTA SA,50/10"" ); >;
	float g_flGtaRainbow < Default( 0.0 ); UiGroup( ""GTA SA,50/20"" ); >;

	// Base de la vista: frente, derecha y arriba sin alabeo (el juego gira los sprites con el roll de la cámara para
	// que queden horizontales).
	struct SkyView
	{
		float3 f, r, u;
	};

	// Un sprite de CSprite: cuadro de medio tamaño `half` (metros) en el plano de la vista que pasa por `rel` (respecto
	// de la cámara). Fuera del cuadro, detrás de la cámara o más cerca que el plano cercano + 1 (CalcScreenCoors), nada.
	float3 Sprite( SkyView v, float3 d, float3 rel, float2 half, Texture2D tex, float3 colour )
	{
		float zc = dot( rel, v.f );
		float dz = dot( d, v.f );
		if ( zc <= 1.1 || dz <= 0.0 || all( colour <= 0.0 ) )
			return 0;
		float3 l = d * ( zc / dz ) - rel;
		float2 p = float2( dot( l, v.r ), dot( l, v.u ) ) / half;
		if ( any( abs( p ) > 1.0 ) )
			return 0;
		float2 uv = float2( p.x * 0.5 + 0.5, 0.5 - p.y * 0.5 );
		return tex.SampleLevel( g_sGtaSky, uv, 0 ).rgb * colour;
	}

	// RenderSkyPolys: parámetro de altura sobre los planos (alto / distancia según el frente horizontal de la cámara).
	float3 SkyGradient( SkyView v, float3 d )
	{
		float2 f2 = dot( v.f.xy, v.f.xy ) > 1e-8 ? normalize( v.f.xy ) : float2( 1, 0 );
		float h = dot( d.xy, f2 );
		float g = h > 1e-4 ? d.z / h : ( d.z >= 0 ? 1e4 : -1e4 );
		if ( g >= 0.5 ) return g_vGtaSkyTop;
		if ( g >= 0.0 ) return lerp( g_vGtaSkyBottom, g_vGtaSkyTop, g / 0.5 );
		if ( g >= -0.1 ) return g_vGtaSkyBottom;
		if ( g >= -0.3 ) return lerp( g_vGtaSkyBottom, g_vGtaBelowHorizon, ( -0.1 - g ) / 0.2 );
		return g_vGtaBelowHorizon;
	}

	[shader( ""pixel"" )] float4 MainPs( PixelInput i ) : SV_Target0
	{
		float3 d = normalize( i.vDir );
		SkyView v;
		v.f = normalize( g_vCameraDirWs.xyz );
		float3 rr = cross( v.f, float3( 0, 0, 1 ) );
		v.r = dot( rr, rr ) > 1e-8 ? normalize( rr ) : float3( 0, -1, 0 );
		v.u = cross( v.r, v.f );

		float3 color = SkyGradient( v, d );

		// Sprites de CClouds::Render (respecto de la cámara, metros).
		color += Sprite( v, d, float3( 0, -100, 15 ), g_vGtaMoonSize, g_tGtaMoon, g_vGtaMoon );

		const float starY[9] = { 0.00, 0.05, 0.13, 0.40, 0.70, 0.60, 0.27, 0.55, 0.75 };
		const float starZ[9] = { 0.00, 0.45, 0.90, 1.00, 0.85, 0.52, 0.48, 0.35, 0.20 };
		const float starSize[9] = { 1.00, 1.40, 0.90, 1.00, 0.60, 1.50, 1.30, 1.00, 0.80 };
		float stars[12] = { g_vGtaStars0.x, g_vGtaStars0.y, g_vGtaStars0.z, g_vGtaStars0.w,
			g_vGtaStars1.x, g_vGtaStars1.y, g_vGtaStars1.z, g_vGtaStars1.w,
			g_vGtaStars2.x, g_vGtaStars2.y, g_vGtaStars2.z, g_vGtaStars2.w };
		const float2 spriteUnit = float2( 1.4, 1.05 );
		if ( stars[11] > 0.0 || stars[0] > 0.0 )
		{
			[loop]
			for ( int s = 0; s < 11; s++ )
			{
				int k = s % 9;
				float3 rel = float3( s >= 9 ? -100.0 : 100.0, -starY[k] * 90.0, 10.0 + starZ[k] * 80.0 );
				color += Sprite( v, d, rel, spriteUnit * starSize[k] * 0.8, g_tGtaStar, stars[s].xxx );
			}
			color += Sprite( v, d, float3( 100, -90, 10 ), spriteUnit * 5.0, g_tGtaStar, stars[11].xxx );
		}

		// Nubes bajas: x, y respecto de la cámara · 800; altura absoluta off.z · 60 + 40 (el juego pone z de la cámara en 0).
		if ( any( g_vGtaLowClouds > 0.0 ) )
		{
			const float3 cloud[12] = {
				float3( 1.0, 0.0, 0.0 ), float3( 0.7, -0.7, 1.0 ), float3( 0.0, -1.0, 0.5 ), float3( -0.7, -0.7, 0.0 ),
				float3( -1.0, 0.0, 1.0 ), float3( -0.7, 0.7, 0.3 ), float3( 0.0, 1.0, 0.9 ), float3( 0.7, 0.7, 0.4 ),
				float3( 0.8, 0.4, 1.3 ), float3( -0.8, 0.4, 1.4 ), float3( 0.4, -0.8, 1.2 ), float3( -0.4, -0.8, 1.7 ) };
			float camZ = g_vCameraPositionWs.z / g_flGtaInchesPerMeter;
			[loop]
			for ( int c = 0; c < 12; c++ )
			{
				float3 rel = float3( cloud[c].xy * 800.0, cloud[c].z * 60.0 + 40.0 - camZ );
				color += Sprite( v, d, rel, spriteUnit * float2( 320, 40 ), g_tGtaCloud, g_vGtaLowClouds );
			}
		}

		// Arco iris: 6 líneas (colores × Rainbow, truncados a byte como el juego).
		if ( g_flGtaRainbow > 0.0 )
		{
			const float3 rainbow[6] = { float3( 30, 0, 0 ), float3( 30, 15, 0 ), float3( 30, 30, 0 ), float3( 10, 30, 10 ), float3( 0, 0, 30 ), float3( 15, 0, 30 ) };
			[loop]
			for ( int b = 0; b < 6; b++ )
			{
				float3 c = floor( floor( rainbow[b] * g_flGtaRainbow ) * 255.0 / 256.0 ) / 255.0;
				color += Sprite( v, d, float3( b * 1.5, 100, 5 ), spriteUnit * float2( 2, 50 ), g_tGtaStar, c );
			}
		}

		// Coronas del sol (CCoronas::Render, sin destellos de lente: pendiente).
		color += Sprite( v, d, g_vGtaSunOffset, g_vGtaSunSizes.xy, g_tGtaStar, g_vGtaSunCore );
		color += Sprite( v, d, g_vGtaSunOffset, g_vGtaSunSizes.zw, g_tGtaStar, g_vGtaSunCorona );

		return float4( SrgbGammaToLinear( saturate( color ) ), 1 );
	}
";

	const string GtasaWater = @"// Agua de GTA San Andreas (tarea 02h). Port de lo que dibuja CWaterLevel::RenderWater (0x6EF650, gta-reversed WaterLevel.cpp +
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
// HEADER: Description = ""GTA SA: agua (dos capas de waterclear256, color del timecyc)"";

#include ""sbox/pass.slangh""

Mode( Forward );

#include ""sbox/common_features.slangh""

	#include ""sbox/shared.slangh""

struct VertexInput
{
	#include ""sbox/common_vertex_input.slangh""
	// Mismo formato de vértice que los modelos del mundo (GtaModelVertex): el color de vértice del agua con olas.
	float4 vColor : COLOR0 < Semantic( Color ); >;
	float4 vGtaNight : TEXCOORD4 < Semantic( None ); >;
};

struct PixelInput
{
	#include ""sbox/common_pixel_input.slangh""
};

	#include ""sbox/vertex.slangh""

	[shader( ""vertex"" )] PixelInput MainVs( VertexInput i )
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

	#include ""sbox/pixel.slangh""

	// waterclear256 de particle.txd. Sin conversión sRGB al leer: el juego multiplica textura y color en gamma.
	CreateInputTexture2D( TextureColor, Linear, 8, """", ""_color"", ""GTA SA,10/20"", Default4( 1.0, 1.0, 1.0, 1.0 ) );
	Texture2D g_tColor < Channel( RGBA, Box( TextureColor ), Linear ); OutputFormat( DXT5 ); SrgbRead( false ); >;

	// Por material (GtaWater): tinte del color de vértice (0–1) y si es la malla con olas (1) o la plana (0).
	float3 g_vGtaWaterTint < Default3( 1.0, 1.0, 1.0 ); UiGroup( ""GTA SA,10/30"" ); >;
	int g_nGtaWaterDetail < Default( 0 ); UiGroup( ""GTA SA,10/30"" ); >;

	// Globales de la escena (GtaWater).
	float4 g_vGtaWaterShift < Attribute( ""GtaWaterShift"" ); Default4( 0.5, 0.5, 0.5, 0.5 ); >;
	float2 g_vGtaWaterAlpha < Attribute( ""GtaWaterAlpha"" ); Default2( 0.5, 0.5 ); >;

	[shader( ""pixel"" )] float4 MainPs( PixelInput i ) : SV_Target0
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
";

	const string GtasaWorld = @"// Shader del mundo de GTA San Andreas (tarea 02f). Port del pipeline de edificios de la versión PC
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
// HEADER: Description = ""GTA SA: mundo (prelight de día y de noche + ambiente del timecyc + luces de s&box)"";

#include ""sbox/pass.slangh""

Mode( Forward );
Mode( Depth, S_MODE_DEPTH );

#include ""sbox/common_features.slangh""
	Feature( F_ALPHA_TEST, 0..1, ""GTA SA"" );
	Feature( F_TRANSLUCENT, 0..1, ""GTA SA"" );
	Feature( F_ADDITIVE, 0..1, ""GTA SA"" );
	Feature( F_NO_DEPTH_WRITE, 0..1, ""GTA SA"" );
	FeatureRule( Allow1( F_ALPHA_TEST, F_TRANSLUCENT, F_ADDITIVE ), ""Un solo modo de alfa"" );

	#include ""sbox/shared.slangh""

	// Los StaticCombo están dentro de MainPs: Borealis da a cada etapa solo los combos declarados en su función de
	// entrada (docs/borealis.md). El vértice no tiene combos.

struct VertexInput
{
	#include ""sbox/common_vertex_input.slangh""
	// Prelight de día (RwRGBA del DFF) y de noche (plugin de colores extra, en 0–1). GtaModelVertex del mount.
	float4 vColor : COLOR0 < Semantic( Color ); >;
	float4 vGtaNight : TEXCOORD4 < Semantic( None ); >;
};

struct PixelInput
{
	#include ""sbox/common_pixel_input.slangh""
	// vVertexColor (TEXCOORD4) lleva el prelight de día; este, el de noche.
	float4 vGtaNight : TEXCOORD9;
};

	#include ""sbox/vertex.slangh""

	[shader( ""vertex"" )] PixelInput MainVs( VertexInput i )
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

	#include ""sbox/pixel.slangh""

	// Sin conversión sRGB al leer: el juego multiplica textura y color en gamma.
	CreateInputTexture2D( TextureColor, Linear, 8, """", ""_color"", ""GTA SA,10/20"", Default4( 1.0, 1.0, 1.0, 1.0 ) );
	Texture2D g_tColor < Channel( RGBA, Box( TextureColor ), Linear ); OutputFormat( DXT5 ); SrgbRead( false ); >;

	// Por material (ModelMaterials).
	// Color del material (RwRGBA / 255), ya blanco si la geometría no tiene rpGEOMETRYMODULATEMATERIALCOLOR.
	float4 g_vGtaMaterialColor < Default4( 1.0, 1.0, 1.0, 1.0 ); UiGroup( ""GTA SA,10/30"" ); >;
	// surfProps.ambient del material (multiplica la luz ambiente).
	float g_flGtaSurfAmbient < Default( 1.0 ); UiGroup( ""GTA SA,10/30"" ); >;
	// 0 = prelight sin luz (sin rpGEOMETRYLIGHT); 1 = prelight + Amb; 2 = sin prelight, con luz (Amb_Obj + luces);
	// 3 = sin prelight ni luz (el juego lo dibuja negro: CustomPipeRenderCB pone TFACTOR 0xFF000000).
	int g_nGtaLighting < Default( 1 ); UiGroup( ""GTA SA,10/30"" ); >;
	// Referencia del alpha test con mezcla (F_TRANSLUCENT), en 0–1: rwRENDERSTATEALPHATESTFUNCTIONREF / 255.
	float g_flGtaAlphaRef < Default( 0.0 ); UiGroup( ""GTA SA,10/30"" ); >;

	// Globales de la escena (atributos de cámara: Scene.RenderAttributes; GtaWorldLighting).
	// CCustomBuildingDNPipeline::m_fDNBalanceParam: 0 = día, 1 = noche.
	float g_flGtaDNBalance < Attribute( ""GtaDNBalance"" ); Default( 0.0 ); >;
	// Luz ambiente de los edificios: Amb del timecyc · CCoronas::LightsMult (SetLightsWithTimeOfDayColour), 0–1.
	float3 g_vGtaAmbient < Attribute( ""GtaAmbient"" ); Default3( 0.0, 0.0, 0.0 ); >;
	// Luz ambiente de los objetos sin prelight: Amb_Obj · LightsMult.
	float3 g_vGtaAmbientObj < Attribute( ""GtaAmbientObj"" ); Default3( 0.0, 0.0, 0.0 ); >;
	// Cuánto suman las luces de s&box (APROXIMACIÓN; decidido con el usuario el 2026-12-12: 0 con prelight, como el
	// juego, y 1 sin prelight, que en el juego recibe la direccional; docs/shaders.md).
	float g_flGtaPrelitLightScale < Attribute( ""GtaPrelitLightScale"" ); Default( 0.0 ); >;
	float g_flGtaObjectLightScale < Attribute( ""GtaObjectLightScale"" ); Default( 1.0 ); >;
	// Luz indirecta de s&box (cielo, sondas) sobre el albedo: 0 = como el juego (lo ambiente ya está en el color).
	float g_flGtaIndirectScale < Attribute( ""GtaIndirectScale"" ); Default( 0.0 ); >;

	[shader( ""pixel"" )] float4 MainPs( PixelInput i ) : SV_Target0
	{
		StaticCombo( S_ALPHA_TEST, F_ALPHA_TEST, Sys( ALL ) );
		StaticCombo( S_TRANSLUCENT, F_TRANSLUCENT, Sys( ALL ) );
		StaticCombo( S_ADDITIVE, F_ADDITIVE, Sys( ALL ) );
		StaticCombo( S_NO_DEPTH_WRITE, F_NO_DEPTH_WRITE, Sys( ALL ) );
		StaticCombo( S_RENDER_BACKFACES, F_RENDER_BACKFACES, Sys( ALL ) );
		// Un solo modo de alfa; sin profundidad solo con mezcla normal (en los datos no hay aditivo + NoZBufferWrite).
		// Una variante podada no falla: Borealis la compila al dibujarla (""missing variant"").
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
";

}
