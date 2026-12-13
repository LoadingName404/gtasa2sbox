# Shader del mundo de GTA SA (tarea 02f, 2026-12-12)

`sbox/gtasa_mount/Assets/shaders/gtasa_world.shader` (módulo autónomo de Borealis, ver [borealis.md](borealis.md)),
materiales en `Code/Materials/ModelMaterials.cs`, compilación en `Code/Materials/WorldShader.cs`, globales en
`Code/Materials/GtaWorldLighting.cs`. Fuente incrustada para el cliente: `_scripts/embed_mount_shaders.py`.

## Cómo dibuja el juego un edificio (PC)

Fuentes: gta-reversed `Pipelines/CustomBuilding/` (CustomBuildingPipeline, CustomBuildingDNPipeline,
CustomBuildingRenderer), `app/app_light.cpp`, `Renderer.cpp`, `VisibilityPlugins.cpp`, `Entity.cpp`; librw
`src/d3d/d3d9render.cpp` y `src/d3d/shaders/default_VS.hlsl`; decompilado de `gta_sa.exe` 1.0 US (`re/gtasa_decomp`).

- **Pipelines.** Los DFF del mapa traen el plugin de pipeline: `0x53F2009C` (CCustomBuildingDNPipeline, con prelight de
  noche) o `0x53F20098` (CCustomBuildingPipeline). Todo es D3D9 fijo de RenderWare, en gamma (sin sRGB).
- **Prelight día/noche** (`NVCPipelineProcess` 0x5D6850, en la CPU por vértice):
  `prelit = clamp( lerp( día, noche, m_fDNBalanceParam ), 0, 1 )`. Día = colores de vértice del DFF; noche = plugin de
  colores extra (`DffGeometry.NightColors`). El balance sale de `GetDayNightBalance`: noche antes de las 6:00, rampa
  6–7, día 7–20, rampa 20–21, noche desde las 21:00 (`GtaWorldLighting.DayNightBalance`).
- **Luz** (librw `default_VS`): `color = clamp( prelit + ambiente·surfProps.ambient [+ luces·surfProps.diffuse] ) ·
  colorMaterial`, luego `× textura`. La parte de luz solo si la geometría tiene `rpGEOMETRYLIGHT` (0x20); el color del
  material solo si tiene `rpGEOMETRYMODULATEMATERIALCOLOR` (si no, blanco).
- **Edificios:** `DeActivateDirectional` + `SetAmbientColours` con `Amb` del timecyc × `CCoronas::LightsMult`. Sin luz
  direccional: el sol está horneado en el prelight. `Amb` es chico (0–33/255).
- **Objetos sin prelight** (`m_bLightObject`; `IsCBPCPipelineAttached` 0x5D7F40, decodificado de los bytes del exe: es
  falso solo si el pipeline no es de edificio y la geometría no trae prelight): `Amb_Obj` (~200/255) + luz direccional +
  luces puntuales.
- **Sin prelight ni luz:** `CustomPipeRenderCB` 0x5D6480 pone `TFACTOR 0xFF000000` → negro.
- **MatFX envmap / reflexión SA** (`CustomPipeRenderCB`, segunda etapa `MULTIPLYADD` de la textura de entorno ×
  shininess con normales en espacio de cámara): **no portado** (pendiente, ver abajo).

## Alfa como el juego

- Una malla **mezcla** si su textura tiene alfa, si algún vértice tiene alfa de prelight < 255 (día o noche) o si el
  color del material tiene alfa < 255 (`RxD3D9InstanceData.vertexAlpha`). RW D3D9 activa a la vez la mezcla
  (`SRCALPHA, INVSRCALPHA`), la escritura de profundidad y el **alpha test** (`D3DCMP_GREATER ref`).
- Referencia: **140** para los objetos normales fuera de interiores (`CRenderer::RenderEverythingBarRoads`), **100**
  para los DrawLast (flag 4 del IDE; van ordenados de atrás hacia adelante, `CVisibilityPlugins::RenderEntity`), **0**
  con NoZBufferWrite (flag 64, sin escribir profundidad), dentro de interiores (`currArea ≠ 0`) y al desvanecerse.
- El flag **aditivo** (8) solo se aplica en la rama de desvanecido por distancia (`SetupRenderFadingAtomic`:
  `DESTBLEND ONE`), confirmado en el decompilado de `RenderEntity` 0x732B40. Quieto, un aditivo es un DrawLast normal.
- **DisableBackfaceCulling** (1<<21) → dos caras.

En s&box (`ModelMaterials.Get`): `F_TRANSLUCENT` (mezcla + profundidad + `clip( alfa − ref )`), `F_ADDITIVE`
(solo con `fading: true`, para la 02e), `F_NO_DEPTH_WRITE`, `F_RENDER_BACKFACES`; opaco si no mezcla. El nombre del
material lleva el modo: `o` opaco, `t<ref>` mezcla, `tz` sin profundidad, `a` aditivo, `c` recorte, `_2s` dos caras.
`F_ALPHA_TEST` solo se usa con `CutoutInsteadOfBlend` (APROXIMACIÓN para rendimiento, 02k).

## El shader

Por material: `g_tColor` (sin conversión sRGB), `g_vGtaMaterialColor`, `g_flGtaSurfAmbient`, `g_nGtaLighting`
(0 prelight, 1 prelight + `Amb`, 2 objeto con luz: `Amb_Obj` + luces de s&box, 3 negro), `g_flGtaAlphaRef`.

Globales (atributos de la escena, `GtaWorldLighting`, los pone la 02g desde el timecyc):

| Atributo | API | Qué es | Por defecto |
|---|---|---|---|
| `GtaDNBalance` | `SetDayNightBalance( scene, b )` | 0 = día, 1 = noche | 0 |
| `GtaAmbient` | `SetAmbient( scene, amb, ambObj )` | `Amb` × LightsMult, 0–1 | 0 |
| `GtaAmbientObj` | (ídem) | `Amb_Obj` × LightsMult, 0–1 | 0 |
| `GtaPrelitLightScale` | `SetDynamicLightScale( scene, prelit, objetos, indirecta )` | luces de s&box sobre lo que tiene prelight | 0 |
| `GtaObjectLightScale` | (ídem) | luces de s&box sobre objetos sin prelight (la direccional del juego) | 1 |
| `GtaIndirectScale` | (ídem) | luz indirecta de s&box (cielo, sondas) | 0 |

Cálculo: `gta = saturate( luz ) · colorMaterial · textura` en gamma, se pasa a lineal (`SrgbGammaToLinear`) y se escribe;
encima, opcional, `ComputeDirectLighting` × escala sobre el albedo. Niebla (`Fog::Apply`) y postproceso de s&box.

**APROXIMACIÓN (decidida con el usuario el 2026-12-12):** cuánto sol de s&box se suma. **0 en lo que tiene prelight**
(como el juego: la luz ya está horneada) y **1 en los objetos sin prelight** (en el juego reciben la direccional). Con 1
sobre el prelight los edificios quedan lavados y se notan los planos de las hojas (capturas
`extracted/capturas/02f_solprelit_0.png` y `_1.png`). Son los valores por defecto del shader y de `GtaWorldLighting`.

## Datos de la instalación (`GtaSaTool render-survey`)

- 14 045 `objs` + 160 `tobj` + 54 `anim`. DisableBackfaceCulling: 1 533 modelos / 15 791 instancias. DrawLast: 2 336 /
  18 603. Aditivo: 81 (todos también DrawLast). NoZBufferWrite: 250 (241 también DrawLast; ninguno aditivo).
  Bits sin nombre: 0x2 (29), 0x10000/0x20000 (9), 0x40000 (1).
- 14 258 geometrías: prelight + noche + luz 11 839; prelight + noche sin luz 828; sin prelight con luz ~748; sin nada 2.
  Alfa de vértice < 255: 223 normales, 231 DrawLast, 48 aditivos; alfa de noche distinto del de día en 31.
- 60 645 materiales: `ambient = 1` en 60 290 (el resto 0,2–0,5); alfa del color < 255: 121 normales / 154 DrawLast;
  MatFX envmap 269; reflexión SA 2 686; especular 230; UV anim 29; 2 juegos UV 119; sin textura 696; textura no
  encontrada (TXD del IDE + `txdp`) 600.
- Texturas con alfa en objetos normales: 1 164 materiales (binario 334, bordes 418, semitransparente 412; 226 con más de
  15 % de texeles bajo 140). DrawLast: 3 118 (1 494 semitransparentes). Aditivos: 109.

## Pendiente
- MatFX envmap y reflexión SA de edificios (vidrios de rascacielos); especular; UV anim; 2º juego UV.
- Referencia 0 en interiores (02j) y desvanecido por distancia con su aditivo (02e: `ModelMaterials.Get( …, fading: true )`).
- Orden de dibujo de los DrawLast (el juego los ordena por distancia; s&box ordena lo translúcido por objeto).
- Luces puntuales del juego para objetos sin prelight (2DFX, 02i) y valores reales del timecyc (02g).

## Compilar en el cliente sin cruzar instancias de juego (02e)

`Shader.CompileAsync` pasa por `GameShaders` (s&box 26.12.11, visto en el IL): un `SemaphoreSlim` y un
`CancellationTokenSource` estáticos. `GameInstance.Shutdown` (abrir una partida desde el menú, cancelar la carga,
desconectar) llama a `GameShaders.Shutdown`: cancela **y libera** ese token y borra `.source2/shadercache/compiled`.

- No compilar en `Mount()`: montar pasa en el menú y la compilación queda colgando de una instancia que se apaga (la carga
  del mapa se trababa en 96–98 % y al cancelar el cliente se cerraba con `ObjectDisposedException`).
- Compilar al pedirlo una escena: `MountShader` (`Code/Materials/MountShader.cs`), usado por `WorldShader` y `SkyShader`.
- Una compilación interrumpida no es un error del shader: llega como `OperationCanceledException`,
  `TaskCanceledException` o `ShaderCompileException` con "Could not find a part of the path '…shadercache…\*.tmp'".
  Se reintenta (si hay `Game.ActiveScene`), no se guarda como null.
- `GtaWorldStreamer.OnDestroy` (antes la zona provisional) cancela la compilación en curso con el token propio si la
  escena no terminó de cargar.
- Tras cancelar, la siguiente carga recompila (la caché compilada se borró): ~25 s en vez de ~10 s.
- Probar el cliente por script: `sbox-cli --game facepunch.sandbox`, `instance_console_command disconnect` para volver
  al menú y `MenuUtility.OpenGameAsync( "facepunch.sandbox", "mount://gtasa/maps/sanandreas.scene", new(), true, default )`
  en `run_csharp` para abrir el mapa como la pantalla de mapas.
