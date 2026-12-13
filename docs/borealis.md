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
