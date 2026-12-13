// Cielo de GTA San Andreas (tarea 02g). Port de lo que el juego dibuja detrás del mundo, todo en gamma (D3D9 sin sRGB):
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
// HEADER: Description = "GTA SA: cielo (degradado, sol, luna, estrellas, nubes bajas y arco iris del juego)";

#include "sbox/pass.slangh"

Mode( Forward );

#include "sbox/shared.slangh"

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

	#include "sbox/system.slangh"

	[shader( "vertex" )] PixelInput MainVs( VertexInput i )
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
	CreateInputTexture2D( TextureStar, Linear, 8, "", "_color", "GTA SA,10/10", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaStar < Channel( RGBA, Box( TextureStar ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	CreateInputTexture2D( TextureMoon, Linear, 8, "", "_color", "GTA SA,10/20", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaMoon < Channel( RGBA, Box( TextureMoon ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	CreateInputTexture2D( TextureCloud, Linear, 8, "", "_color", "GTA SA,10/30", Default4( 0.0, 0.0, 0.0, 1.0 ) );
	Texture2D g_tGtaCloud < Channel( RGBA, Box( TextureCloud ), Linear ); OutputFormat( BGRA8888 ); SrgbRead( false ); >;
	SamplerState g_sGtaSky < Filter( BILINEAR ); AddressU( CLAMP ); AddressV( CLAMP ); >;

	// Todo en 0–1 (gamma) y en metros del juego; lo pone GtaSky cada cuadro.
	float g_flGtaInchesPerMeter < Default( 39.3701 ); UiGroup( "GTA SA,20/10" ); >;
	float3 g_vGtaSkyTop < Default3( 0.35, 0.7, 1.0 ); UiGroup( "GTA SA,20/20" ); >;
	float3 g_vGtaSkyBottom < Default3( 0.6, 0.75, 0.85 ); UiGroup( "GTA SA,20/30" ); >;
	float3 g_vGtaBelowHorizon < Default3( 0.24, 0.24, 0.24 ); UiGroup( "GTA SA,20/40" ); >;
	// Sol: posición respecto de la cámara, color de cada corona y medios tamaños (núcleo xy, corona zw).
	float3 g_vGtaSunOffset < Default3( 0.0, 0.0, 1000.0 ); UiGroup( "GTA SA,30/10" ); >;
	float3 g_vGtaSunCore < Default3( 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,30/20" ); >;
	float3 g_vGtaSunCorona < Default3( 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,30/30" ); >;
	float4 g_vGtaSunSizes < Default4( 1.0, 1.0, 1.0, 1.0 ); UiGroup( "GTA SA,30/40" ); >;
	float3 g_vGtaMoon < Default3( 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,40/10" ); >;
	float2 g_vGtaMoonSize < Default2( 14.0, 10.5 ); UiGroup( "GTA SA,40/20" ); >;
	// Brillo de las 12 estrellas (11 de la R + el asterisco).
	float4 g_vGtaStars0 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,40/30" ); >;
	float4 g_vGtaStars1 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,40/40" ); >;
	float4 g_vGtaStars2 < Default4( 0.0, 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,40/50" ); >;
	float3 g_vGtaLowClouds < Default3( 0.0, 0.0, 0.0 ); UiGroup( "GTA SA,50/10" ); >;
	float g_flGtaRainbow < Default( 0.0 ); UiGroup( "GTA SA,50/20" ); >;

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

	[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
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
