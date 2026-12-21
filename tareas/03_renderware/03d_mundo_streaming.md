---
modelo: opus
esfuerzo: high
depende: [03b, 03c]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Streaming/ (nuevo), RenderWare/Code/GTA/Resource/World/Streaming/ (nuevo), RenderWare/Code/GTA/Resource/World/WorldLoader.cs, WorldLoader.Spawns.cs, RenderWare/Code/GTA/Resource/ModelLoader.cs, RenderWare/Code/GTA/Resource/TextureLoader.cs (solo la clase TextureLoader), RenderWare/Code/GTA/Resource/Collision/ (nuevo), RenderWare/Code/GTA/GameUnits.cs (nuevo); gtasa2sbox: src/ForkHarness/, _scripts/sbox/fork_recorrido.py]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03d: San Andreas con streaming y LOD (PR 3 y PR 4)

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` § 03b (mediciones y "Decisión: mundo").

**Decisión de la 03b:** en SA el mundo lo arma **nuestro streamer** (port de `CRenderer`/`CStreaming`, 02e/02k), con un
objeto por instancia y **sin celdas**. Su `BuildMap` horneado por celdas queda para III y VC. La entrada sigue siendo su
`WorldLoader.BuildScene`.

## PR 3: la fuga de la escena (primero, aparte)
- Con el editor recién abierto, cargar el mapa, salir de Play y volver a cargarlo. Hoy la escena destruida queda
  referenciada ("Scene 'world' is still referenced…") y la segunda carga agota las texturas ("Texture manager out of space").
- Buscar qué la retiene. Sospechosos: `DffModelBuilder.variants` y `untextured` (estáticos), y los diccionarios y sprites del
  `WorldLoader`. Arreglarlo con `WeakReference`/`ConditionalWeakTable` o limpiando en `Shutdown`.
- Commit propio: le sirve a Facepunch aunque no tome lo demás. Si el arreglo toca `RenderWare/DffModelBuilder.cs`, va antes de
  que la 03e empiece a tocar ese archivo.
- Con la fuga arreglada, correr `_scripts/sbox/fork_recorrido.py` (editor recién abierto) para medir **su** mundo horneado en
  el recorrido Grove → Downtown y completar la tabla de la 03b (cuadro, GPU, llamadas de dibujo).

## PR 4: streaming y LOD de SA
| Archivo del fork | Qué | De (gtasa2sbox) |
|---|---|---|
| `Code/GTA/Game/Streaming/WorldLayout.cs`, `WorldScanner.cs`, `StreamingMemory.cs`, `WorldRules.cs`, `SpawnChoice.cs` (nuevos) | el port del juego, **sin dependencias del motor** salvo los tipos matemáticos (lo compila el arnés), con `Vector3`/`Rotation` en unidades de GTA. Las reglas de enlace de LOD van aparte (interfaz o clase por juego) para que III/VC agreguen las suyas después | `src/GtaSaFormats/Formats/World/` |
| `Code/GTA/Resource/World/Streaming/WorldStreamer.cs` (nuevo) | el componente: sigue a la cámara, carga lo que pide el escaneo (hasta 4 modelos en vuelo, la lectura en otro hilo), crea y destruye un `GameObject` por instancia con presupuesto, LOD que espera al detalle y retardo de 2 cuadros (02k), distancia del menú 1,8, `ISceneLoadingEvents.OnLoad` con el `LoadScene` del juego, y `SwitchAreaAsync` (lo usarán los interiores en la 03f) | `sbox/gtasa_mount/Code/World/GtaWorldStreamer.cs`, `GtaMap.cs` |
| `Code/GTA/Resource/World/WorldLoader.cs` | `BuildScene`: en SA crea el streamer y el punto de aparición en vez de `BuildMap`; III/VC igual que hoy | `SanAndreasScene.cs` |
| `Code/GTA/Resource/World/WorldLoader.Spawns.cs` | SA: un solo `SpawnPoint` en Grove Street (`SpawnChoice`); III/VC: sus `RestartPoints` | `SanAndreasScene.cs` |
| `Code/GTA/Resource/ModelLoader.cs` | lectura y decodificado del DFF y su COL en otro hilo, armado en el principal (02k); colisión **de un lado** con las caras como el juego (A, C, B) en lugar de las dos vueltas | `DffModelLoader.cs` (02b/02k), `ColGeometry.cs` (02c) |
| `Code/GTA/Resource/TextureLoader.cs` (solo `TextureLoader`; `MaterialLoader` es de la 03e) | preparar las texturas por adelantado en otro hilo | `TxdTextureLoader.PrepareAhead` (02k) |
| `Code/GTA/Resource/Collision/CollisionSurfaces.cs`, `SurfaceMap.cs` (nuevos) | superficie del juego por triángulo consultable desde una traza (la usan plantas y objetos en la 03f) | `sbox/gtasa_mount/Code/Collision/` |
| `Code/GTA/GameUnits.cs` (nuevo) | las conversiones que su `Units` no tiene (velocidad, paso de 1/50 s, rumbo), todas sobre `Units.Scale = 40` | `GtaSpace.cs`, `GtaSpaceSbox.cs` |

Notas:
- `tobj` por hora, invisibles por colisión, área 0/13, rotación de `LoadObjectInstance`: como en la 02e (`WorldRules`).
- Los objetos de `object.dat` todavía se crean como estáticos. El comportamiento (`GtaDynamicObject`) entra en la 03f.
- El arnés (`src/ForkHarness`) compila `Code/GTA/Game/Streaming/` y recupera el simulador `world-stream` de `GtaSaTool`.

## Medir
- `ForkHarness world-stream`: mismas cifras que `GtaSaTool world-stream` (dibujados, LOD, pedidos, memoria, 0 huecos).
- Adaptar `_scripts/sbox/mundo_recorrido.py` al fork, o `fork_recorrido.py` con las medidas del streamer. Criterio de la
  02k: 0 huecos, mediana como en gtasa2sbox (13,3 ms), sin cuadros de más de 34 ms salvo los de la recolección del motor.
  Hacerlo en el editor y en el cliente.

## Criterio
- El usuario recorre San Andreas desde el fork a pie y en vehículo, sin huecos ni popping, y lo compara con gtasa2sbox y
  con el juego.
- Abrir, cancelar y volver a abrir el mapa sin errores; III y VC cargan como antes.

## Estado
- [~] PR 3: arreglado en el clon (sin commit). La escena no quedaba viva; fallaba la recarga (celdas sin modelo: `SceneLoader`
  busca los recursos por nombre y nadie los tenía). Falta comprobar la recarga ×3 y medir su mundo horneado con el editor
  recién abierto.
- [x] PR 4: streaming y LOD de SA en el clon (sin commit): `GTA/Game/Streaming/`, `WorldStreamer`, `ModelLoader` en otro hilo,
  colisión de un lado con superficies, `TextureLoader.Prepare`, `GameUnits`. `ForkHarness world-stream` = `GtaSaTool world-stream`.
- [~] Medido en el editor (no recién abierto): escena en 1,9 s, mediana 13,3 ms, GPU 2,5 ms, 0 huecos en Grove → Downtown.
  Falta el editor recién abierto y el cliente.
- [ ] Probado por el usuario

Detalle y cifras: `docs/fusion_renderware.md` § 03d.
