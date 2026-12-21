---
modelo: opus
esfuerzo: high
depende: [02b, 02c, 02d, 02f, 02g]
toca: [sbox/gtasa_mount/Code/World/, sbox/gtasa_mount/Code/GtaSaMount.cs (solo el registro de la escena)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02e: San Andreas en la pantalla de mapas de s&box, streaming y LOD

El usuario quiere **probar el mapa en s&box de verdad mientras se arma**, no al final. Por eso lo primero que entrega
esta tarea es la escena **seleccionable desde la pantalla de mapas**, aunque cargue una zona provisional. El streaming
completo viene después, sobre esa misma escena. Desde ese momento, cada subtarea del mapa (agua, luces, interiores…)
se ve directamente en el juego.

## Cómo lista s&box los mapas de un mount (verificado en el código, 2026-12-12)
`addons/menu/Code/Platform/MapsPage.razor` de la instalación de s&box:
- Muestra en "Mounts" cada mount **habilitado** (`Directory.GetAll().Where( x => x.Mounted )`): el usuario tiene que
  tener `gtasa` activado en la lista de juegos montados.
- Por mount, lista `mount.GetAll( ResourceType.Scene )` **sin** `ResourceFlags.DeveloperOnly`.
- Título: `ITitleProvider.Title` del cargador (si no, el nombre del archivo). Miniatura: `IThumbnailProvider.Thumbnail`.
- Al elegirlo, carga la escena por su `Path` (`mount://gtasa/...scene`). Con un `SpawnPoint`, Sandbox aparece ahí.

## Paso 1 (primer entregable): escena seleccionable con zona provisional
1. `SanAndreasScene : SceneLoader<GtaSaMount>` (patrón de `nfsc2sbox/sbox/nfsc_mount/Code/World/TrackSceneLoader.cs`
   y `LECCIONES_NFSC.md` §3.4), registrado en `Mount()` con
   `context.Add( ResourceType.Scene, "maps/sanandreas", ... )`. Implementar `ITitleProvider` ("San Andreas") e
   `IThumbnailProvider` con una pantalla de carga del juego (`models/txd/LOADSCS.txd`, por el cargador de la 02a).
2. Contenido de la escena:
   - `SpawnPoint` en Grove Street (frente a la casa de CJ). Es una elección de diseño, no un dato del juego: marcarla
     `APROXIMACIÓN:` y anotarla en `BITACORA.md`.
   - Componente `GtaTimeOfDay` de la 02g (sol, ambiente, niebla, cielo, Tonemapping).
   - Zona provisional: todas las instancias del mundo abierto (interior 0, sin el LOD de las que tienen detalle) en un
     radio fijo alrededor del spawn, con su colisión, usando la API de la 02d y los cargadores de 02b/02c. La colisión
     del suelo se carga **antes** de soltar al jugador. Marcarla como provisional en el código: la reemplaza el paso 2.
3. Probar con la prueba de humo (`_scripts/sbox/pasos/zona_mapa.cs`) y `run_csharp`: que
   `Directory.Get( "gtasa" ).GetAll( ResourceType.Scene )` devuelva la escena, que cargue, y una captura desde el spawn.
4. **Avisar al usuario apenas esté**, sin esperar al paso 2: activar el mount `gtasa`, abrir la pantalla de mapas,
   elegir "San Andreas" en Mounts → GTA SA, aparecer y caminar por Grove Street. Marcar la casilla en "Estado".

## Paso 2: streaming y LOD portados
1. Componente `WorldStreamer` que **reemplaza** la zona provisional: portar la lógica del juego (`CStreaming`,
   sectores de `CWorld`, `CRenderer` visibilidad por distancia de dibujo del IDE, intercambio LOD ↔ detalle), no la de
   Carbon. Sigue a la cámara o al jugador. Usar `GtaTimeOfDay.Current.FarClipMeters` y `LodDistMult` de la 02g.
2. Cargador asíncrono con presupuesto en el hilo principal (patrón `LoadAsync` + 6 ms + un modelo a la vez,
   `LECCIONES_NFSC.md` §4.1), caché por modelo, LRU con el presupuesto de memoria del juego. Colisión de la zona
   cargada antes de soltar al jugador.
3. Decidir, midiendo con Borealis: un `ModelRenderer` por instancia (fiel) o agrupado por celda (`APROXIMACIÓN:`).
   Precisión: objetos centrados en su posición (el mapa mide ~6 km).
4. Excluir lo que el juego no dibuja en mundo abierto (instancias de interiores, objetos de misión) según los datos.

## Criterio
- Paso 1: "San Andreas" aparece en la pantalla de mapas con su miniatura, carga, y el jugador aparece en Grove Street
  sobre el suelo, con texturas, luz del timecyc y colisión.
- Paso 2: caminar desde Grove Street hasta el centro de Los Santos sin caer, sin huecos y sin tirones grandes; LOD a
  lo lejos.

## Referencias
`references/re/gta-reversed/source/game_sa/Streaming.cpp`, `StreamingInfo.cpp`, `Renderer.cpp`, `World.cpp`,
`IplStore.cpp`, `Sector.h`; `references/engine/reVC/src/core/Streaming.cpp`, `render/Renderer.cpp`; nfsc2sbox
`Code/World/TrackStreamer.cs` y `TrackSceneLoader.cs`.

## Estado
- [x] Paso 1: escena registrada y visible en la pantalla de mapas (2026-12-12; `docs/mapa.md`). Prueba de humo
  `zona_mapa`: listada sin `DeveloperOnly`, título "San Andreas", miniatura 512×512 (`loadscs/loadsc1`).
  Crash y atasco (96–98 %) del cliente al abrir el mapa (2026-12-12/13): los shaders se compilaban al montar (en el
  menú) y `GameShaders.Shutdown` los dejaba colgados; ahora se compilan al pedirlos la escena (`MountShader`). La
  miniatura también pasó a ser textura propia. Probado en el cliente por `sbox-cli --game` y confirmado por el usuario (BITACORA, duda 15).
- [x] Paso 1: spawn y zona provisional con colisión; probado por script (2026-12-12) y por el usuario desde el menú
  (2026-12-13). `mapa_capturas.py` en Play con Sandbox: `Game.ChangeSceneAsync` como el menú, el jugador aparece en
  (2495,33, −1687,25) y queda en el suelo a 12,52 m (`Lae2_roads89`, PAVEMENT; no cae en 4 s). Zona: 103 instancias
  (60 m) antes de soltar al jugador, 1 894 / 388 modelos (400 m) en total, 0 sin modelo, ~13 s con el shader en frío.
- [x] Paso 2: streamer portado + LOD (2026-12-13; `docs/mapa.md`, "Streaming y LOD"). `WorldLayout` (`LinkLods` de
  Ghidra, edificios grandes, sectores), `WorldScanner` (`CRenderer` + `CStreaming`), `StreamingMemory` (50 MB) en la
  biblioteca; `GtaWorldStreamer` en el mount reemplaza a la zona provisional (borrada). `GtaSaTool world-stream`: 0 huecos
  a 7 y 30 m/s. Un renderer por instancia (medido: GPU 1,5 ms con ~2000 objetos; no hace falta agrupar por celda).
- [~] Paso 2: criterio cumplido **por script** (`mundo_recorrido.py`, Play en el editor, Grove → Downtown a 7 y 30 m/s):
  jugador siempre en el suelo, 0 huecos, LOD a lo lejos, cuadro 13,3 ms (p95 13,3 a pie), picos aislados de ~45 ms; y en el
  **cliente** abierto desde el menú (`sbox-cli --game`, 30 m/s): lo mismo, más abrir/cancelar/remontar sin errores. Falta
  que el usuario lo recorra a pie y en vehículo y lo compare con el juego.

Notas del paso 1 para el paso 2:
- `ISceneLoadingEvents.OnLoad` llega **antes** de que el componente tenga sus propiedades deserializadas: ceder una vez
  antes de leerlas (hoy `GtaWorldStreamer.LoadSceneAsync`).
- No poner cámara en la escena: aun con prioridad −100 queda como `Scene.Camera` y lo que sigue a la cámara se queda quieto.
- `camera_screenshot` del MCP captura la cámara del jugador: para otras vistas, `PlayerController.UseCameraControls = false`
  y mover `Scene.Camera`.
- Reglas del juego ya portadas en `Formats/World/WorldRules.cs` (área 0/13, rotación con atajo de rumbo, dist < 2, `tobj`).
