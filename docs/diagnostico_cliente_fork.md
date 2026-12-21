# Datos del fallo en el cliente (fork `renderware-gtasa`)

Solo datos, sin conclusiones ni instrucciones. Recogidos el 2026-12-14 (fechas de los registros) tras terminar el PR 9 de la 03f.

## Lo que reporta el usuario

- En el **editor**: los objetos transparentes (hojas de los árboles) **parpadean**.
- En el **cliente** (sbox.exe, juego Sandbox, mount `gtasa` = junction a `sbox-mounts\RenderWare`): **no se ven las texturas de las hojas**, **no hay niebla** y **no se ve el sol**.
- Lo de las hojas en el cliente **ya pasaba antes del PR 9**.
- **No pasaba con el primer mount** (`sbox/gtasa_mount`); empezó con la fusión (fork).
- No hay captura del cliente (la carpeta `screenshots` de s&box no tiene nada posterior al 2026-12-13).

## Qué cambia entre el mount original y el fork (entrega del shader)

| | Mount original (`gtasa_mount`) | Fork (`RenderWare`) |
|---|---|---|
| Shader | fuente incrustada (`ShaderSources`) compilada en el cliente con `Shader.CompileAsync` al pedirla la escena (`MountShader`) | `Assets/shaders/*.shader` (formato VFX legacy) + `.shader_c` junto a ellos; `Material.Create( nombre, "shaders/renderware.shader" )` |
| Prueba en el cliente | sí | **nunca se había hecho** (03e: "Shader probado en el cliente" sin marcar; bitácora puntos 24–28 la listan como pendiente) |

- Mounts de Facepunch en `sbox\mounts` (Quake, Doom): traen `Assets/shaders/**/*.shader_c`.
- Archivos en `RenderWare/Assets/shaders/`: `renderware.shader` (modificado 22:27, 11 924 bytes), `renderware.shader_c` (22:31, 4 681 951 bytes), `renderware_sky.shader(_c)`, `renderware_water.shader(_c)`, `renderware_world.shader(_c)` (sin cambios), `*.shader.legacy` (sin versionar, copias de 06:54), `*.shader.meta`, y copias viejas `renderware copy.shader_c`, `renderware_sky copy.shader_c`, `renderware_water copy.shader_c` (07:12).

## Registro del cliente (`sbox\logs\sbox.log`)

Dos ejecuciones revisadas: 22:37–22:39 (sin diagnóstico) y 23:03–23:06 (con diagnóstico).

- `package.local.renderware compiled after an assembly cache miss` (23:03:43).
- `game.load success facepunch.sandbox 23193ms`.
- `World: LoadScene of 627 models in 1793 ms (13.6 MB of the game's), 1218 objects, 1118 drawn (848 LODs); ready in 2728 ms`; `[gtasa] 6086 LOD instances (6086 linked)`.
- Interiores CARLS y CHANGER cargaron.
- Sin errores ni avisos de shader en ninguna de las dos ejecuciones. Los únicos errores: `audio/city.wav` y `audio/water.wav` no encontrados, y animaciones `citizen_human` (`idle_turn_*`, `idle_spot_*`) que no cargan.
- Materiales creados en el cliente, p. ej. `..._gta_1_ffffffff_1` y `ganggraf03_la.vmat_gta_1_ffffffff_1_blend100_2s`.
- Diagnóstico añadido (`WorldDiagnostics`), cliente, 23:04:
  - `Shader.Load` de `shaders/renderware.shader`, `renderware_sky.shader`, `renderware_water.shader`, `renderware_world.shader`: los cuatro `loaded`.
  - `time of day: camera 'Camera' background 0.19, 0.29, 0.47, 1.00 far 32000; sky material __gtasa_sky_sa.vmat`.
  - Objetos de escena (frame 240): `DirectionalLight`, `AmbientLight`, `Fog` ("Fog (RenderWare, linear)"), `PostProcessVolume` + `Tonemapping` ("Fixed exposure") y `SkyBox2D` ("Sky (renderware_sky.shader, F_GTA_SKY)"), todos `enabled True`. No aparece ninguna otra luz, niebla, cielo ni exposición.
- `World: the camera got to (2495, -1687, 14) 1.6 s after loading; following it` (23:04:25).
- Hubo `Noclip Speed set to 10` a las 23:05:06.

## Mismo diagnóstico en el editor (referencia, 22:55)

- Los cuatro shaders `loaded`.
- `camera 'Camera' background 0.02, 0.18, 0.57, 1.00 far 32000; sky material __gtasa_sky_sa.vmat`.
- Mismos objetos de escena habilitados (luz direccional, ambiental, niebla, cielo; el recorte del registro no mostró el resto).
- Mundo: `1851 objetos, 0 pedidos` (cliente: 1218 objetos, 1118 dibujados).
- Hierba/plantas del PR 9 (captura `01_grove_cesped`): 592 plantas en 66 triángulos de 22 entidades; se ven bien en el editor.
- Colores del fondo distintos entre editor y cliente (0.02/0.18/0.57 y 0.19/0.29/0.47); la hora/clima de cada ejecución no se anotó.

## Cómo se dibujan las hojas (hallazgos previos, 03e y PR 9)

- Las hojas usan la variante `F_GTA_BUILDING` + `F_ALPHA_BLEND` (nombres `*_blend100_2s`, dos caras). Borealis **no** la clasifica como translúcida: se dibuja en la capa opaca, antes del cielo, sobre el color de fondo de la cámara, y escribe profundidad.
- Parche existente (03e, bitácora punto 24): `TimeOfDay` pone `camera.BackgroundColor = fog.Color` (color del horizonte) cuando `TakeOverScene`.
- En el shader, con edificio + mezcla: `clip( alpha - g_flGtaAlphaRef - 0.5/255 )`.
- La hierba del PR 9 se vio plana y azul en el editor con esa variante (dibujada sobre el fondo azul); se resolvió con `F_GTA_CUTOUT` (alfa recortado, sin mezcla). Eso se aplica solo a los materiales de `PlantsResources`, no a los árboles del mapa.
- El parpadeo de las hojas en el editor **no se ha reproducido ni medido** (no hay capturas consecutivas); no se sabe si ya estaba antes del PR 9.

## Código de `TimeOfDay` relacionado

- `TakeOverScene` (por defecto true): desactiva `SkyBox2D`, `DirectionalLight`, `AmbientLight` y `Fog` ya existentes en la escena y crea los suyos bajo un objeto raíz.
- Cámara usada: `CameraOverride` o `Scene.Camera`.
- Pone `fog.Color`, `fog.DistanceRange`, `camera.ZFar` y `camera.BackgroundColor` en `Apply`.
- Hay comprobaciones `IsProxy` (reloj, clima, `StartWeather`).
- En el cliente `camera.BackgroundColor` toma el valor del color de niebla calculado, y `ZFar` es 32000, igual que en el editor.

## Lo que NO se ha comprobado

- Qué cámara dibuja realmente la vista del jugador en el cliente (la del log se llama `'Camera'`; no se sabe si es la del jugador).
- Si la niebla y el sol existen en la imagen del cliente (el registro solo dice que los componentes están habilitados).
- Cómo se ven en pantalla el cielo y las hojas en el cliente (sin captura).
- Si el `.shader_c` que carga el cliente es el de 22:31 (el que contiene `F_GTA_CUTOUT`).
- El parpadeo en el editor (sin captura consecutiva ni comparación antes/después del PR 9).
- El mismo mapa con hora y clima fijos iguales en editor y cliente.

## Cambios sin versionar relacionados con esto

- Fork: `Code/GTA/Resource/World/Weather/WorldDiagnostics.cs` (nuevo; escribe las líneas `[renderware]` de arriba) y dos llamadas en `TimeOfDay.cs` (`LogShaders` al crear el cielo, `LogScene` en el frame 240).
- gtasa2sbox: `_scripts/sbox/fork_plantas_capturas.py` (filtro de consola con `"renderware"`).

---

# Diagnóstico y arreglo (tarea 03h, 2026-12-17)

Arriba quedan los datos de antes, tal cual. Esto es lo que se encontró después, con la prueba en el cliente por script
(`_scripts/sbox/fork_transparencias.py`: abre el mapa como la pantalla de mapas y saca la imagen real de la pantalla con
el comando `screenshot`, la misma que F12) y el código de Borealis (`sbox-public`, 2026-12-09; el motor era 26.12.15b).

## Capturas del usuario

`sbox/screenshots/sbox.2026.12.17.12.14.49.png` a `12.16.34.png` (cliente, F12): árboles y palmeras sin copa (troncos y
"huevos" opacos), postes sin cables, horizonte recortado sin niebla. Reproducido por script en el cliente
(`extracted/capturas/03h_cliente/`).

## Hojas, rejas y cables: dos cosas de Borealis

1. **`F_ALPHA_BLEND` no es translúcido para Borealis.** `BackendMaterial.IsTranslucent` (`Borealis.Backend/BackendResources.cs`)
   solo mira `F_TRANSLUCENT` o `F_ADDITIVE_BLEND` (si seleccionan código en el shader) o el atributo `translucent`. Con
   `F_GTA_BUILDING` + `F_ALPHA_BLEND`, la variante iba a la capa **opaca**.
2. **La capa opaca se dibuja con prueba de profundidad "igual" tras la prepasada.** `BackendContext.Surfaces.cs`:
   `depthEqual = (DepthDrawnFirst || …) && ColourAfterDepthDrawn && state.DepthWrite && !state.DrawsTranslucent`. Nuestra
   variante escribe profundidad (como el juego) y en el modo de profundidad hacía `discard`: la prepasada no la dibujaba y
   el color no pasaba la prueba "igual". Resultado: **no se dibujaba nada** de lo que mezcla.
   - En la vista del jugador del cliente hay prepasada; en lo que se veía con `camera_screenshot` en el editor, no. Por eso las
     capturas por script tenían hojas y la pantalla del usuario no.
   - El parpadeo del editor **no se reprodujo con la cámara quieta**: 5 capturas de pantalla seguidas (F12 por script) en las
     palmeras y los árboles de Grove dan 0–3 píxeles distintos, **con el estado viejo y con el arreglo** (`03h_editor_antes/`,
     `03h_editor_arreglo/`, `03h_editor_despues/`; `_scripts/sbox/png_diff.py --alto 0.55`). Hipótesis (sin medir): sale al
     mover la cámara, cuando lo que mezcla se dibujaba en la capa opaca sobre el color de limpieza y escribiendo profundidad
     (con el estado viejo la hierba y los arbustos se ven blanquecinos en el editor: mezclan con el fondo, no con lo de
     atrás). Con el arreglo ya no hay variante que mezcle en la capa opaca ni que dependa de la prepasada. Lo confirma el
     usuario moviéndose.
   - Las "bolas" opacas de las copas eran la parte opaca del modelo (el material sin alfa del mismo árbol).

**Arreglo** (en el clon del fork, sin commit):
- `renderware.shader`: feature `F_TRANSLUCENT` (combo `S_GTA_TRANSLUCENT`, solo con `F_GTA_BUILDING`) para lo que el juego mezcla:
  capa translúcida (después del cielo, de atrás hacia adelante, sin prepasada), mezcla `SRC_ALPHA / INV_SRC_ALPHA`, escribe
  profundidad y recorta en `alpharef`, como el juego. Es lo que hacía `gtasa_world.shader` del primer mount.
- Plantas procedurales (PR 9): `F_ALPHA_TEST` en vez de `F_GTA_CUTOUT` (que se quita): recorte en la prepasada **y** en el color,
  así la prueba "igual" pasa. `F_ALPHA_TEST` es lo que Borealis reconoce como recorte (`IsAlphaTest`).
- `DffModelBuilder.GetBuildingMaterial`: `F_TRANSLUCENT` en lugar de `F_ALPHA_BLEND`. `PlantsResources`: `F_ALPHA_TEST`.
- `TimeOfDay`: el color de fondo = horizonte se queda (es lo que hay donde no se dibuja nada), pero ya no hace falta para las
  hojas: mezclan con el cielo. Comentario actualizado.

## Hierba procedural: alpha to coverage en la prepasada

- Con `F_ALPHA_TEST` la hierba (PR 9) dejó de verse en el editor y en el cliente (en el cliente tampoco se veía antes, con
  `F_GTA_CUTOUT`: mismo problema de la prepasada). El componente sí la creaba (952 plantas a 2 m, renderers activos) y con un
  material estándar (`dev_measuregeneric01`) los cuadros salían: fallaba el material.
- Causa: con `S_ALPHA_TEST`, `sbox/pixel_states.slangh` activa *alpha to coverage* y en la pasada de profundidad el shader
  devolvía `ShadingModelStandard::Shade( m )` con la opacidad real (alfa del vértice × textura, a menudo < 0,5):
  `AdjustAlphaToCoverage` vuelve a recortar contra `g_flAlphaTestReference` (0,5). La prepasada no escribía la profundidad de
  esas hojas y el color (prueba "igual") no las dibujaba.
- **Arreglo:** tras el recorte por `alpharef`, `m.Opacity = 1` con `S_ALPHA_TEST` (lo que pasa es sólido, también en la prepasada).
  Probado con materiales nuevos sobre los renderers de la hierba: con la línea sale (T4), sin ella no (T5), lo demás igual.
- Cuidado al probar en caliente: los materiales creados antes de que el editor recompile el shader siguen con la variante
  vieja; hay que crear materiales nuevos o recargar la escena.
- Aparte (no de esta tarea): a mediodía la hierba sale gris blanquecina (ya salía así en el editor antes); las luces de s&box
  se suman sobre el albedo de la textura sin el color de vértice de `plants.dat`. Ver la 02l/PR 9.

## Niebla: la posición del píxel

- La niebla de s&box sí llegaba a la vista: con una niebla roja de prueba a 2–40 m, los cubos de `models/dev/box.vmdl`
  (shader estándar) salían rojos y las casas de GTA no, **en el cliente y en el editor** (`03h_cliente_niebla2/`,
  `03h_editor_niebla/`). Es decir, la niebla nunca se vio en los edificios del fork, tampoco en el editor.
- Causa: `renderware.shader` define `CUSTOM_MATERIAL_INPUTS` (en `COMMON`, de Facepunch). Con eso,
  `Material::Init( PixelInput i )` (`sbox/pixel_material.slangh`) devuelve `Material::Init()` **sin posición**. El camino de
  edificios (03e) usaba `m.WorldPosition` para `Fog::Apply` y para las luces de s&box: todo se evaluaba en la cámara.
  El camino de Facepunch (`Material::From` + `ShadingModelStandard::Shade( i, m )`) no lo sufre: `Shade( i, m )` pone la posición.
- **Arreglo:** `Material::Init( i.vPositionWithOffsetWs.xyz, i.vPositionSs )`. También corrige las luces de s&box sobre los
  edificios (`GtaPrelitLightScale`, `GtaObjectLightScale`), que se calculaban en la cámara.

## Descartado

- `.shader_c` viejo o sin las variantes: el cliente recompila desde la fuente cuando el `.shader_c` está desfasado ("run-time
  shader compile … (stale _c)", también en el cliente), y la imagen con el `.shader_c` del 17-12 12:52 era la misma.
- La forma GPU-driven (`BOREALIS_GPU_DRIVEN=1`, la usa el cliente): con la posición arreglada la niebla sale igual; fijar
  `g_bFogEnabled` en los materiales no cambió nada.
- El componente `Fog` o su ubicación: global, en la cámara o en un volumen da lo mismo; los cubos estándar se nieblan.
- `MountShader` (fuente incrustada): no hizo falta.

## Pendiente

- La palmera cercana a contraluz toma bastante azul del cielo al mezclar (igual que en gtasa2sbox): comparar con el juego.
- El `.shader_c` de `renderware.shader` lo regenera el editor al compilar: ya es de la fuente final; si la fuente cambia, dejarlo al día antes del PR.
- El parpadeo del editor al moverse: que lo confirme el usuario (no se reproduce con la cámara quieta).
- Las rejas del puente del canal no se capturaron (sí la reja de alambre y los cables de Grove).
