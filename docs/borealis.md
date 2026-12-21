# Borealis: escribir shaders para s&box (copiado y adaptado de nfsc2sbox, 2026-12-12)

Desde la 26.12.03, s&box dibuja con **Borealis** (renderer en C# sobre Vulkan, GPU-driven, shaders en **Slang**
compilados por `Borealis.Slang`). Las fuentes VFX viejas (`common/*.hlsl`, bloques `HEADER/MODES/VS/PS`) ya no son la
forma normal. Fuente original y medidas: `nfsc2sbox/docs/borealis.md` (tarea 14 de aquel proyecto). Lo que sigue es lo
que usa este mount (`gtasa_world.shader`, tarea 02f; detalle del port en [shaders.md](shaders.md)).

## Fuentes
- La documentación de Borealis no está en el repo público. Se lee de la instalación: `core/shaders/` (shaders oficiales
  ya portados: `unlit.shader`, `terrain.shader`, `water.shader`, `sky.shader`), `core/shaders/sbox/*.slangh`,
  `templates/*.shader`, `bin/managed/Borealis.Slang.xml`.
- Cómo portó Facepunch los shaders de sus mounts: sbox-mounts `485751a0` (Source 1) y `6f12309a` (GoldSrc).

## Módulo autónomo (la forma que usa este proyecto)

Mismo estilo que el HLSL de antes, sin los bloques:

| Antes | Ahora |
|---|---|
| `HEADER { Description = "x"; }` | `// HEADER: Description = "x";` |
| (nada) | `#include "sbox/pass.slangh"` al principio |
| `MODES { Forward(); Depth( S_MODE_DEPTH ); }` | `Mode( Forward );` `Mode( Depth, S_MODE_DEPTH );` |
| `FEATURES { #include "common/features.hlsl" }` | `#include "sbox/common_features.slangh"` y `Feature(...)` sueltos |
| `common/shared.hlsl`, `vertexinput.hlsl`, `pixelinput.hlsl` | `sbox/shared.slangh`, `sbox/common_vertex_input.slangh`, `sbox/common_pixel_input.slangh` |
| `VS { #include "common/vertex.hlsl" }` / `PS { … pixel.hlsl }` | `#include "sbox/vertex.slangh"` / `"sbox/pixel.slangh"` |
| `PixelInput MainVs( VertexInput i )` | `[shader( "vertex" )] PixelInput MainVs( VertexInput i )` |
| `float4 MainPs( PixelInput i ) : SV_Target0` | `[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0` |

Siguen valiendo: `RenderState(...)`, `BoolAttribute(...)`, `StaticCombo(...)`, `CreateInputTexture2D`,
`Texture2D g_tX < Channel(...); SrgbRead(...); >`, parámetros `float g_flX < Default(...); UiGroup(...); >`, y la API
`ProcessVertex`, `FinalizeVertex`, `Material::Init`, `ShadingModelStandard::Shade/MaterialToCombinerInput`,
`InitLightingTerms`, `ComputeDirectLighting`, `CalculateIndirectLighting`, `Fog::Apply/Transmittance`,
`DoPostProcessing`, `AdjustAlphaToCoverage`, `SrgbGammaToLinear`.

### Estados propios
`pixel_states.slangh` pone la mezcla y la profundidad según `F_TRANSLUCENT`/`F_ADDITIVE`… salvo que se definan
`BLEND_MODE_ALREADY_SET` y `DEPTH_STATE_ALREADY_SET` antes de `#include "sbox/pixel.slangh"`. Profundidad inversa:
`DepthFunc GREATER_EQUAL`.

### Combos por etapa y poda
- Un combo es de una etapa **solo si se declara dentro de su función de entrada** (`StaticCombo` dentro de `MainPs`).
  A nivel de archivo, se compilan las dos etapas con todas las combinaciones.
- Los `FeatureRule` no podan (solo los usa el editor de materiales). Podan los `StaticComboRule( Allow1( S_A, S_B ) );`
  y `StaticComboRule( Requires1( S_A, S_B ) );`, cada uno en su línea, `StaticComboRule(` pegado.
- Una variante podada que un material pide se compila al dibujar ("missing variant"): no rompe, cuesta un tirón.
- El motor agrega `BOREALIS_GPU_DRIVEN` 0/1 y combos dinámicos de sus includes.

### Forma GPU-driven del vértice
Si `MainVs` lee globales (`$Globals`, p. ej. un parámetro del material), la variante `BOREALIS_GPU_DRIVEN=1` se descarta
con un aviso y el modelo se dibuja CPU-driven. En `gtasa_world.shader` el vértice no lee nada: la mezcla día/noche se
hace en el píxel. Streams no estándar (`TEXCOORD4` con `Semantic( None )`) llegan bien en el módulo autónomo.

## Parámetros globales: atributos de la escena
`float g_flX < Attribute( "X" ); Default( 0 ); >;` lee `Scene.RenderAttributes` (atributos de cámara):
`scene.RenderAttributes.Set( "X", valor )` cambia todos los materiales de la escena en el acto. Verificado en la 02f
(`GtaDNBalance`). Sirve para todo lo que viene del timecyc (02g).

## Compilar desde el mount
- `Shader.CompileAsync( nombre, fuente )` **tiene que llamarse en el hilo principal** ("Compile must be called on the
  main thread!"): `Mount()` corre fuera de él → `await GameTask.MainThread()` antes.
- s&box **no espera** una `Task` de `Mount()` que no terminó ("Couldn't index mount"): el mount lanza la compilación sin
  esperarla y los cargadores de modelos la esperan (`ResourceLoader.LoadAsync`).
- `MountContext` es un `ref struct`: `Mount()` no puede ser `async`.
- El hotload conserva los campos estáticos: una `Task` fallada queda guardada. Recrearla si está `IsFaulted/IsCanceled`.
- El cliente (Sandbox sin editor) no tiene los `.shader` del mount como archivo: se incrustan en C#
  (`_scripts/embed_mount_shaders.py` → `Code/Materials/Generated/ShaderSources.cs`). **Volver a correrlo tras cada
  cambio del `.shader`.**
- El editor compila solo los `.shader` de `Assets/shaders/` (`.shader_c`, no versionado). La primera compilación en el
  cliente tardó ~34 s (5 combos de píxel, podados).

## Cosas que muerden
- Cambiar el shader de un material ya dibujado (`Material.Shader = otro` o recompilar el mismo nombre) no llega a los
  `ModelRenderer` ya registrados: apagarlos y prenderlos. `Material.Set` sí se aplica en el acto.
- `AdjustOpacityForAlphaToCoverage` recorta en seco sin MSAA: bordes claros en follaje con alfa recortado (visto en
  nfsc2sbox). Aquí lo que el juego mezcla va con mezcla (F_TRANSLUCENT), no con recorte.
- En `run_csharp` (sbox-cli), `Game.ActiveScene` no es la escena del editor: usar
  `Editor.SceneEditorSession.Active.Scene` y `scene.Push()`.

## Superficies Slang (la forma de los mounts de Facepunch; fork `RenderWare`, tarea 03j, 17-12-2026)

Con la build 26.12.17 los shaders VFX legacy compilan con cabecera de recurso 9 y el motor espera la 12: tardan ~5 min y
el mapa no carga. Facepunch pasó los shaders de sus mounts a **superficies** (Quake `f130828b`, Source 1 `30ec3f3a`,
UE2 y NS2 `ee5c23d4`). El fork usa esa forma en `renderware.shader`, `renderware_world.shader` y `renderware_water.shader`;
el cielo (`renderware_sky.shader`) quedó como módulo autónomo, como `core/shaders/sky.shader`.

```slang
import sbox.surface.v1;
struct RenderwareModel : ISurface
{
	struct Varyings { float4 Day : COLOR0; float4 Night : TEXCOORD4; }; // semántica = stream de la malla (con skinning)
	[Features( FeatureSet.None ), Stream( Stream.Color )] …;
	[Srgb( false ), Opacity] Texture2D Color;        // C#: material.Set( "Color", tex )
	[Feature] bool GtaBuilding;                       // C#: SetFeature( "F_GTA_BUILDING", 1 )
	float GtaSurfAmbient = 1;                         // C#: Set( "g_flGtaSurfAmbient", x ) (float4 g_v…, int g_n…)
	[Attribute( "GtaDNBalance" )] float DNBalance;   // atributo de escena (Scene.RenderAttributes)
	void Evaluate( SurfaceInput<Varyings> i, inout SurfaceOutput o ) { … }  // obligatorio: albedo, opacidad
	float4 Shade<L : ISurfaceLighting>( … ) { … }    // opcional: luz propia (lighting.LightMaterial, lighting.Fog)
};
```

- **Nombres:** `[Feature] bool NombreX` → `F_NOMBRE_X`; un campo `float X` → `g_flX` (`float4` `g_vX`, `int` `g_nX`).
- **Estado de render por material**, como features: `[Feature, Blend( BlendMode.Alpha )] bool Translucent`
  (`F_TRANSLUCENT`), `[Feature, Blend( BlendMode.Additive )] bool AdditiveBlend`, `[Feature, DepthWrite] bool WriteDepth = true`
  (`F_WRITE_DEPTH 0` = NoZBufferWrite), `[Feature, TwoSided] bool RenderBackfaces` (`F_RENDER_BACKFACES`), `[Feature, AlphaTest]`.
  Lo que mezcla va a la capa translúcida sin prepasada; por defecto sin escribir profundidad salvo `DepthWrite`. La normal de
  las caras traseras se gira sola.
- Las features de superficie son **especializaciones por material**, compiladas aparte (no combos combinatorios): el
  `renderware.shader_c` pasó de 25,5 MB a 4,8 MB.
- **Compilar sin editor:** desde la raíz de s&box, `bin/managed/ShaderCompiler.exe -slang -assets <carpeta que contiene shaders/>`
  escribe el `.shader_c` al lado (desde `bin/managed` falla con "No Slang surface library"). Los cuatro del fork: 28-45 s.
  El convertidor del editor ("Upgrade to Slang", `Editor.ShaderUpgrade`) da un módulo autónomo, no una superficie, y deja
  `nombre.shader.legacy`: no se usó.
- **Cargadores de recursos con la 26.12.17:** un `Model.Load` síncrono llama al `LoadAsync` del cargador desde el hilo
  principal y lo espera bloqueándolo: un `LoadAsync` que va a un hilo de trabajo y vuelve con `await GameTask.MainThread()`
  se queda colgado. El `ModelLoader` del fork ahora sólo implementa `Load` y ofrece `ModelLoader.LoadAsync( mount, path )`
  (prepara en un hilo de trabajo y construye en el principal), como `Source1.ModelLoader` de Facepunch.
- **Componentes que crean disparadores al cargar la escena:** 311 `BoxCollider` disparadores con `WaterVolume` creados en
  `OnEnabled` mientras se cargaba la escena colgaron la carga en el cliente (CPU ocupada, sin primer fotograma; también con
  `Game.ChangeSceneAsync`); creados en el primer `OnUpdate` funcionan. `WaterSurface` los crea ahí. `WaterVolume` en sí
  (`sbox-public`, `Scene/Components/Game/WaterVolume.cs`) sólo trabaja en `OnFixedUpdate`: la causa está en el motor al
  montar esos disparadores con la escena a medio cargar; no se aisló más.
- **Aviso del editor "X compiled, but doesn't load here: Resource header version 9, expected 12":** sale de
  `BorealisVulkanRenderBackend.ShaderCompiled` cuando el editor, al arrancar, compila un `.shader` desfasado y trata de
  reemplazarlo en memoria. No impide que el `.shader_c` del disco se cargue (los cuatro "loaded" en el editor y en el cliente);
  con los `.shader_c` al día no aparece.
- **Ganchos de luz (04f, 20-12-2026):** además de `Evaluate` y `Shade`, una superficie puede tener
  `float3 Light( SurfaceOutput o, SurfaceInput<V> i, LightSample light )` (una vez por luz del motor; lo que devuelve se suma
  como emisión), `SunLight` y `Composite`. **El compilador rechaza `Shade` junto con cualquiera de ellos**: un shader que
  necesita los dos (luz propia y luces del motor) va en otra superficie (por eso `renderware_building.shader` está aparte de
  `renderware.shader`). `LightSample` trae `Direction` (hacia la luz), `Color`, `Attenuation`, `Visibility` y `Sun`; no trae la
  posición ni el tipo de luz. `SurfaceOutput` tiene `DiffuseScale`/`SpecularScale` (0 apaga la luz del motor de la superficie),
  `Specular`, `ScreenReflections`, `Coverage` (descarta bajo 0,5 aunque la opacidad sea de mezcla) y `Emission`.
- **Atributos de escena en superficies:** `[Attribute( "X" )]` no admite arreglos (se declaran `GtaMapLight0..7` uno por uno)
  y **un atributo que nadie fijó lee 0**: el valor por defecto del campo no se usa. Un multiplicador que se olvida fijar apaga
  la luz (pasó con `GtaObjectLightScale` en la 03j); conviene que el 0 sea el valor inofensivo (`GtaDynamicLightsOff`, no
  `…On`).
- **Respuesta de la luz del motor (calibrado en la 04f):** el difuso es `albedo × color × N·L` en lineal, **sin 1/π**, más algo
  de especular según el material; una `AmbientLight` suma `albedo × color`. Una `PointLight` cae como
  `saturate( 1/(a d²) − 1/(a R²) )` con `a = Attenuation / 10000`: para "entera hasta R/2 y 0 en R", `Attenuation = 30000 / R²`.
- **Desmontar y volver a montar sin cerrar el editor** (materiales hechos con un layout viejo del shader: aviso "ConvertedMaterial
  was generated for another layout"): el comando `unmount` está protegido; por reflexión,
  `typeof(Sandbox.Mounting.Directory).GetMethod("SetMountState", NonPublic | Static).Invoke(null, new object[] { "gtasa", false, false })`
  y volver a abrir la escena (`fork_iluminacion.py --remontar`).
- **Código fuente del motor:** `C:\Users\wilia\proyectos\sbox-public` (abierto; checkout parcial: leer con
  `git show HEAD:ruta` o `git grep … HEAD`; `git pull --ff-only` antes de buscar).
