# Cómo está armado el mapa de San Andreas en s&box

Tarea 02e (escena y streaming). Las subtareas del mapa (02h–02m) agregan aquí lo suyo.

## La escena: `mount://gtasa/maps/sanandreas.scene`

- La registra `GtaSaMount.Mount()` con `context.Add( ResourceType.Scene, "maps/sanandreas", new SanAndreasScene() )`.
- **Pantalla de mapas de s&box** (`addons/menu/Code/Platform/MapsPage.razor`, revisado 2026-12-12): por cada mount
  **habilitado** lista `mount.GetAll( ResourceType.Scene )` sin `ResourceFlags.DeveloperOnly`. Título =
  `ITitleProvider.Title`, miniatura = `IThumbnailProvider.Thumbnail`. Al elegirlo carga la escena por su `Path`.
- `SceneLoader<T>` (Sandbox.Engine, firmas leídas de la DLL el 2026-12-12) ya implementa las dos interfaces:
  `public virtual string Title`, `protected virtual Texture GetThumbnail()` (cacheada), `protected abstract void BuildScene()`,
  `protected virtual void OnSceneUnloaded()`. `Load()` es sellado y síncrono: lo que crea `BuildScene` se serializa a un
  `SceneFile` (las propiedades de los componentes); los objetos del mundo no van ahí, los crean los componentes al cargar.
- Título "San Andreas"; miniatura = `loadsc1` de `models/txd/LOADSCS.txd` (pantalla de carga del juego), creada como
  **textura propia** en `GetThumbnail`, no con `Texture.Load( "mount://gtasa/txd/loadscs/loadsc1.vtex" )`.
  `SceneLoader.Shutdown` (al desmontar el mount) **destruye** lo que devolvió `GetThumbnail`: si es el recurso compartido,
  el menú y la pantalla de carga quedan con una textura muerta y el cliente se cierra con `ObjectDisposedException:
  'Texture'` sin capturar (crashes del 2026-12-12; en el editor no pasa porque nadie desmonta). El getter `Thumbnail`
  vuelve a llamar a `GetThumbnail` si la textura ya no es válida.

| Objeto de la escena | Qué hace |
|---|---|
| `Aparición: Grove Street` (`SpawnPoint`) | Donde Sandbox hace aparecer al jugador (ver abajo). |
| `Hora y clima` (`GtaTimeOfDay`, 02g) | Sol, ambiente, niebla, cielo, exposición fija, ZFar de la cámara. |
| `Mundo` (`GtaWorldStreamer`) | El mundo abierto con el streaming y los LOD del juego (paso 2, abajo). |

Sin cámara propia: Sandbox trae la suya (`Camera`, prioridad 1, desde su escena de sistema). Probado en el editor
26.12.11: una cámara de la escena con prioridad −100 igual queda como `Scene.Camera` (aunque se dibuje la de Sandbox), y
todo lo que sigue a la cámara (`GtaTimeOfDay`: niebla, ZFar, región del clima; el streamer) se quedaría en el spawn.

### Punto de aparición

APROXIMACIÓN (elección de diseño, no un dato del juego): Grove Street frente a la casa de CJ, sacado de los datos. Es la
salida al mundo abierto de la entrada `CARLS` (`enex` de `data/maps/LA/LAe2.ipl`, área 0: salida en
(2495,33, −1690,25, 13,78), ángulo 0° = mirando al norte, a la calle), adelantada 3 m en ese rumbo
(`SpawnChoice.GroveStreet`). El ángulo de la ENEX está en grados (`CEntryExit::m_ExitAngle`). Rumbo del juego → yaw de
s&box: yaw = rumbo + 90° (`GtaSpaceSbox.HeadingToSbox`).

Sandbox asienta al jugador con `SpawnPlacement.DropToFloor` (traza de caja desde 4 pulgadas arriba hasta 1024 abajo) y
no lo pone donde haya algo físico que no tenga la etiqueta `world` (`IsPositionClear`): por eso las instancias del mapa
llevan esa etiqueta. Suelo bajo el spawn según los COL (`GtaSaTool world-zone`): z = 12,52 m, `Lae2_roads89`, material 4.

### Colisión antes de soltar al jugador

`ISceneLoadingEvents.OnLoad( Scene, SceneLoadOptions, LoadingContext )` devuelve una `Task` que **la carga de la escena
espera** (con la pantalla de carga; `LoadingContext.Title` es el texto). Después s&box arranca los componentes y avisa a la
red, y recién ahí Sandbox (`GameManager`, `INetworkListener.OnActive`) hace aparecer al jugador. El streamer hace en
`OnLoad` lo que el juego en `CStreaming::LoadScene`: carga los edificios grandes visibles desde el spawn y los modelos de
alrededor y crea sus objetos (con colisión) antes de soltar al jugador.

## Reglas del juego para poner instancias (`Formats/World/WorldRules.cs`)

- **Área:** `CEntity::IsInArea(area)` = área de la entidad igual a la pedida **o 13** (`AREA_CODE_13`, en todas). El mundo
  abierto es el área 0 (`AREA_CODE_NORMAL_WORLD`).
- **Rotación** (`CFileLoader::LoadObjectInstance`, 0x538090): si |x| o |y| del cuaternión del archivo pasan de 0,05 (o la
  instancia es `DontStream` con x e y ≠ 0), niega la parte imaginaria y `CMatrix::SetRotate(q)` (matriz estándar del
  cuaternión: `m_right` = (1−2(y²+z²), 2(xy+zw), 2(xz−yw))). Si no, **solo rumbo**: `SetHeading( acos(w)·(z<0 ? 2 : −2) )`,
  que descarta la inclinación chica en x e y. En 250 m alrededor del spawn: 651 de 712 instancias van por solo rumbo, y
  136 de ellas tienen x/y pequeños que el juego aplana.
- **Invisibles:** una definición con distancia de dibujo < 2 crea la entidad invisible (solo `CBuilding`; aplicado a todas
  sin mirar `object.dat`, APROXIMACIÓN). En Grove no hay ninguna, y ningún modelo dinámico de `object.dat` la tiene (02o), así que da lo mismo.
- **`tobj`:** visibles si `CClock::GetIsTimeInRange( on, off )` (hora en [on, off), da la vuelta si on > off).
- **LOD:** el `lod` de una instancia apunta a otra instancia (02d); cómo queda enlazado y cuándo se cambia está abajo.
- Objetos de `object.dat` (dummies que pasan a `CObject`): hechos en la 02o (`docs/objetos.md`).
- Pendiente: matriz especial del cruce de tren (`MI_TRAINCROSSING`), vidrios de `CGlass`, IPL que el script quita o pone (`REMOVE_IPL`/`REQUEST_IPL`).

## Streaming y LOD (paso 2)

Port de `CRenderer` (visibilidad y LOD) y `CStreaming` (pedidos y memoria) a la biblioteca, validado sin editor con
`GtaSaTool world-stream`, y un componente del mount que aplica el resultado cada cuadro. Nada de Carbon.

### El mundo cargado (`Formats/World/WorldLayout.cs`)

Lo que dejan `CFileLoader::LoadScene` + `LinkLods` (0x5B51E0, leído en Ghidra) + `CEntity::Add` antes del primer cuadro:

- **Enlaces de LOD.** `LinkLods` corre por cada IPL de texto con sus `_stream` (cargados antes con `LoadIplBoundingBox`, que
  engancha y cuenta los hijos con LOD). Por cada entidad: si su LOD tiene **un** hijo en ese momento, el **modelo** del LOD
  toma la colisión del hijo (los LOD no tienen COL propio: de ahí su radio y su rectángulo; 4291 modelos); si tiene varios
  y el modelo del hijo no es dueño de su colisión, el hijo se desengancha (el LOD pierde un hijo); si es dueño, el modelo
  pasa a distancia 400. Los hijos de los IPL binarios se borran enseguida (`RemoveRelatedIpls`) y se vuelven a enganchar
  al cargar el IPL de verdad: quedan como en el archivo. Resultado en la instalación de Steam: 1 hijo desenganchado, 0
  modelos a 400, 6066 instancias con LOD, 12 LOD con varios hijos (máx. 4).
- **Edificios grandes** (`SetupBigBuilding`): los de IPL de texto con hijos LOD **o** `m_fLODDistMultiplier · distancia > 300`.
  En la carga el multiplicador vale 0 (solo lo escribe `CCamera::Process`, 0x52B730; el constructor e `Init` no lo tocan):
  son los 6050 LOD con hijos. Van a las listas de LOD (sectores de 200 m, 30×30) y no tienen colisión.
- **Sectores** de 50 m (120×120, `MAX_WORLD_UNITS` 6000): cada entidad en todos los que toca su rectángulo
  (`GetBoundRect`: las esquinas de la caja del COL giradas). Las cajas se leen al montar junto con los encabezados del COL
  (`ColFile.ReadBounds`, 72 B por modelo; `ColIndex.Bounds`).

### Cada cuadro (`Formats/World/WorldScanner.cs`)

`CRenderer::ScanWorld` → `ScanSectorList` (sectores de 50 m hasta `MAX_LOD_DISTANCE` = 300 m) y `ScanBigBuildingList`
(listas de LOD hasta el far clip) → `ProcessLodRenderLists`, y `CStreaming::Update` → `AddModelsToRequestList`.

- **Distancia** de una entidad: a la posición de **su LOD** si tiene (detalle y LOD cambian a la vez). Más allá de 300 m, si
  `mult · dist. de dibujo` pasa de 300, se le suma la diferencia (`SetupEntityVisibility`).
- **Radio** (`SetupMapEntityVisibility`): `min( mult · dist. de dibujo, radio del COL + far clip )`; los edificios grandes sin
  LOD además × `ms_lowLodDistScale`. Banda de fundido: 20 m, o `dist/15 + 10` si la entidad no tiene LOD y su distancia
  pasa de 150. Cargado y dentro → se dibuja; cargado en la banda → fundido; sin cargar hasta radio + 50 m → se pide.
- **LOD ↔ detalle:** cada detalle dibujado suma uno al contador de su LOD (`m_nNumLodChildrenRendered`); el LOD con hijos
  dibujados no se dibuja (pero se mantiene cargado). Con varios hijos decide `ProcessLodRenderLists` (bucle del medio
  do-while, según Ghidra; gta-reversed lo tiene como `while(false)`): si estaba a la vista y a algún hijo le falta el modelo,
  sigue a la vista (contador 0x80) y el hijo se pide; si todos los hijos se dibujan, se oculta.
- **Multiplicador** `m_fLODDistMultiplier = 70 / FOV · distancia de dibujo del menú` (`CCamera::Process`; menú 1,2 por
  defecto). `ms_lowLodDistScale` = 1 → 2,2 entre 80 y 250 m de altura de la cámara, × `LodDistMult` del timecyc.
- **Pedidos:** lo de 50 m del sector de la cámara siempre; hasta 3 sectores, a menos de min(dist. de dibujo, 80 m)
  (`AddModelsToRequestList`; con la cámara a más de 50 m del suelo solo LOD, `AddLodsToRequestList`).
- **Carga de la escena** (`LoadSceneRequests`): `RequestBigBuildings` (los grandes que `ShouldModelBeStreamed` desde el punto)
  + `AddModelsToRequestList`. Antes, el far clip sale de `CTimeCycle::FindFarClipForCoors` en el punto, como hace el juego
  antes de un `LoadScene` (`CGameLogic`, `CEntryExit`): `GtaTimeOfDay` todavía no calculó sus colores.

APROXIMACIONES (todas en el código): círculo en vez de frustum (s&box ya descarta lo que no está en pantalla; lo de atrás
se pide después); sin fundido (en la banda, un detalle con LOD no se dibuja y se ve el LOD; uno sin LOD se dibuja hasta el
final); `tobj` fuera de hora no se dibuja (sin el modelo de la otra hora); sin túneles (`CCullZones`), oclusores ni cielo;
los invisibles (dist. < 2) se piden por su colisión dentro de los 80 m (en el juego la da `CColStore`); todos los IPL
binarios cargados (el juego los carga por zonas, `CIplStore::LoadIpls`).

### Memoria (`Formats/World/StreamingMemory.cs`)

`CStreaming::Init2` (0x5B8AD0) deja `ms_memoryAvailable` en **50 MB** después de leer `stream.ini` (13 500 kB, que queda
pisado). Tamaño de un modelo = su DFF en el IMG + su TXD (una vez mientras la use alguien). `RequestModel` sobre uno cargado
lo pasa al frente; `MakeSpaceFor` quita del final los que ninguna entidad usa (`RemoveLeastUsedModel`).

### En s&box (`World/GtaWorldStreamer.cs`)

- Sigue a `Scene.Camera`, pero solo desde que llega a menos de 100 m del punto de aparición (o pasan 20 s): en el cliente,
  la cámara de Sandbox se queda en otro lado unos segundos hasta que aparece el jugador, y seguirla tiraba lo que cargó
  `LoadScene` (992 → 23 objetos, con la colisión bajo el spawn) justo antes de soltarlo. En el juego la cámara está sobre
  el jugador desde el primer cuadro. FOV: `CDraw::ms_fFOV` es el horizontal de una imagen 4:3 (el juego estira en panorámica); se
  saca del vertical de la cámara de s&box (APROXIMACIÓN) para que el multiplicador no dependa del aspecto. Far clip y
  `LodDistMult` de `GtaTimeOfDay`. "Cerca del suelo": rayo de 50 m hacia abajo contra la etiqueta `world`.
- **Un `GameObject` por instancia** (fiel al juego, decidido midiendo: ver abajo) con `ModelRenderer` + `ModelCollider`
  estático (los edificios grandes sin colisión). Se crea cuando el juego crearía su `RwObject` (modelo cargado y cerca) y se
  destruye cuando deja de recorrerla; el renderer se prende solo si se dibuja en el cuadro. Crear tiene 3 ms por cuadro;
  destruir, 1,5 ms (02k: lo que sobra se apaga en el acto y se destruye de a poco).
- Cargador: el pedido más cercano (delante) primero; desde la 02k, hasta 4 modelos en vuelo (la lectura va en otro hilo).

### Medidas

`GtaSaTool world-stream` (Grove Street → Downtown, 985 m, far clip 800 m, FOV 70): 0 huecos a 7 y 30 m/s y con 5 modelos/s;
~800–1000 dibujados (~600 LOD), escaneo 0,15 ms. LoadScene en el spawn: 518 modelos (12,5 MB del juego). Con far clip
1150 y 10 modelos/s quedan LOD lejanos sin cargar: falta velocidad, no hay recargas.

Editor 26.12.11 en Play, el mismo recorrido con el jugador (`_scripts/sbox/mundo_recorrido.py`):

| | 7 m/s | 30 m/s |
|---|---|---|
| Cuadro (mediana / p95) | 13,3 / 13,3 ms | 13,3 / 13,7–22,7 ms |
| GPU | 1,5–1,6 ms | 1,5 ms |
| Objetos / dibujados / LOD | ~2000 / ~1650 / ~1200 | igual |
| Llamadas de dibujo / objetos tras culling | ~2000 / 340–540 | igual |
| Escaneo / aplicar | 0,85 / 0,45 ms | 0,9–1,3 / 0,6–1,1 ms |
| Huecos / puntos sin suelo | 0 / 0 | 0 / 1 |
| Modelos (memoria del juego) | ~1650 (49 MB) | igual |

Cliente (`sbox-cli --game facepunch.sandbox`, menú → `MenuUtility.OpenGameAsync`, el mismo recorrido a 30 m/s): cuadro
13,3 ms de mediana (p95 13,4–22,5), GPU 3 ms, 0 huecos, jugador en el suelo; primera carga 37 s con el shader en frío, 10 s
la siguiente; abrir y cancelar a los 3 s y remontar ×2 sin errores. Modelo que más tardó: `sw_Silo02`, 91 ms de reloj.

Picos aislados de ~45 ms (armar un modelo grande en el hilo principal); los de 50–70 ms al principio de cada tramo son de
la captura de pantalla del script. Sin recolecciones de basura. Con ~2000 objetos y 1,5 ms de GPU **no hace falta agrupar
por celda**: se queda un renderer por instancia.

## Tarea 02k: rendimiento, LOD sin huecos y distancia de dibujo

### Distancia de dibujo: el máximo del juego

Decisión del usuario (2026-12-13): la distancia de dibujo al máximo **que permite GTA SA**, no más. En el juego:

- El deslizador "Distancia de dibujo" del menú va de **0,925 a 1,8** (`CMenuManager::CheckSliderMovement`, 0x573440:
  `clamp( m_fDrawDistance ± paso, 0,925, 1,8 )`; por defecto 1,2 en `SetDefaultPreferences`) y escribe
  `CRenderer::ms_lodDistScale` (0x8CD800). Solo lo lee `CCamera::Process`: `m_fLODDistMultiplier = 70 / FOV · ms_lodDistScale`.
- **No toca la niebla ni el far clip**: `RenderScene` (app_game) pone `RwCameraSetFarClipPlane( CTimeCycle::GetFarClip() )` y
  `fogPlane = GetFogStart()`; `CCamera::Process` solo redondea el far clip a centímetros (desensamblado: `farPlane·100 → int · 0,01`).
- La memoria de streaming queda en 50 MB (`CStreaming::Init2`).

`GtaWorldStreamer.MenuDrawDistance` = 1,8 por defecto (`WorldVisibility.MaxMenuDrawDistance`); 1,2 es "como el juego recién
instalado". Niebla y far clip: los del timecyc (`GtaTimeOfDay`, sin cambios). Con 1,8 (Grove → Downtown): ~2300 dibujados
(~1650 a 1,2), ~2700 objetos, ~1600 modelos en 49 MB: **cabe en los 50 MB del juego** (el LRU suelta lo que no se usa, sin
pedidos colgados). `StreamingMemoryMegabytes` permite subirla.

### LOD sin huecos

En el juego `CreateRwObject` es inmediato: un modelo cargado ya es una entidad dibujable, y el LOD se apaga en el mismo cuadro
en que se dibuja su detalle. En s&box el objeto se crea después y con presupuesto; si el recorrido apagaba el LOD en cuanto
cargaba el modelo del detalle, mientras el objeto no existía se veía el cielo a través del suelo.

- `WorldScanner.Scan( cam, modelLoaded, instanceReady )`: "modelo cargado" decide pedidos y qué objetos crear;
  "instancia lista" (su objeto existe) es el `GetRwObject()` del juego y decide LOD ↔ detalle. Un LOD sigue prendido hasta que
  el detalle está listo; al revés, un detalle cuyo LOD no está listo se sigue dibujando en la banda de fundido y hasta
  `MAX_STREAMING_DISTANCE` más allá (APROXIMACIÓN: el juego dejaría el hueco hasta que cargue el LOD).
- `HideDelayFrames` (2): quien deja de dibujarse sigue prendido 2 cuadros con su reemplazo ya prendido (APROXIMACIÓN: el juego
  los cruza con alfa en la banda de 20 m). Cubre que s&box tarde un cuadro en mostrar un renderer recién prendido.
- Pantalla de carga y cambio de área: recorrido + aplicar **dos veces** (`ScanAndApplyAll`): los objetos recién creados
  cuentan como listos en la segunda.
- `LodWaitsForObject = false` vuelve al comportamiento anterior (solo para comparar).

Medido: simulación `GtaSaTool world-stream --menu 1.8 --vel 30 --crear 5` (5 objetos por cuadro): 58 instancia-cuadro con
hueco sin la regla (`--sin-regla`), 0 con ella. Editor con la creación de objetos congelada
(`_scripts/sbox/lod_hueco_capturas.py`): 376–529 cuadros con hueco (hasta 5910 huecos) antes, 0 después;
capturas en `extracted/capturas/02k_hueco/` (antes: manchas de cielo a través del suelo; después: el LOD las tapa).

### Picos al cargar modelos

Perfil del armado en el hilo principal (antes de la 02k, 52 modelos de más de 8 ms en Grove → Downtown, máx. 47 ms): leer y
parsear el DFF (E/S del IMG, hasta 34 ms) y `Texture.Load` (leer, parsear y decodificar el TXD entero **por cada textura**,
hasta 33 ms). Mallas, colisión y `Model.Builder.Create` < 1 ms. Ahora:

- `DffModelLoader.LoadAsync` (02b): en un **hilo de trabajo** lee y parsea el DFF y su COL, arma vértices y mallas por material
  (`Geometry`) y prepara sus texturas (`TxdTextureLoader.PrepareAhead`: cada TXD se lee y parsea una vez y se decodifican las
  texturas que todavía no se subieron); en el principal solo `Finish` (materiales, `Texture.Create` con lo preparado, mallas,
  colisión, modelo). `MainThreadMsMax`/`MainThreadOver8Ms`/`BuiltCount` miden ese tiempo.
- `TxdIndex.TryGetLocation` (02a): dónde está cada TXD. `TxdTextureLoader.Load` usa lo preparado si lo hay; si no, como antes.
- Streamer: hasta `MaxConcurrentLoads` (4) modelos en vuelo; `LoadScene` y el cambio de área cargan igual en paralelo
  (805 modelos en 0,7 s en el editor, 2,3 s en el cliente en frío). Destrucción con presupuesto (`DestroyBudgetMs` 1,5).

### Medidas (2026-12-13)

| | Antes (menú 1,2, editor) | Después, editor, 30 m/s | Después, editor, 7 m/s | Después, cliente, 30 m/s |
|---|---|---|---|---|
| Cuadro mediana / p99 | 13,3 / 29–63 ms | 13,3 / 14–24 ms | 13,3 / 14–15 ms | 13,3 / 17–30 ms |
| Cuadros > 34 ms | 5–31 por tramo de 200 m | 1–7 por tramo | 1–6 por tramo de 250 m | 1–3 por tramo |
| Hilo principal por modelo | máx. 47 ms, 52 > 8 ms | máx. 4–6 ms (uno de 28: `airpurt2_las`) | máx. 4 ms | máx. 6–9 ms |
| Huecos visibles | 0 | 0 | 0 | 0 |
| GPU | 1,6–1,8 ms | 1,7–1,8 ms | 1,7–1,8 ms | 3 ms |

"Antes" y "después, editor, 30 m/s" en rutas distintas (s&box guarda en caché los modelos ya armados: para medir el armado hay
que ir por donde no se pasó; `mundo_recorrido.py --hasta x,y`). Los cuadros de más de 34 ms que quedan son de 34–52 ms y casi
todos coinciden con una recolección gen0 (el editor asigna ~8 MB/s solo; el streamer, ~300 B por cuadro) o con la captura del
script (el primero de cada tramo). El cliente se midió con `mundo_recorrido.py --cliente` (`sbox-cli --game facepunch.sandbox`).

## Tarea 04a: fundido LOD ↔ detalle (en el fork)

### Cómo lo hace el juego (1.0 US; gta-reversed y Ghidra)

- **El alfa es del modelo, no de la entidad:** `CBaseModelInfo::m_nAlpha` (byte en +0x0C), compartido por todas sus
  instancias. No hay `m_nAlpha` en `CEntity`; la entidad solo tiene `m_bDistanceFade` ("dibujarme con alfa").
- **Al cargar** (`CStreaming::ConvertBufferToObject`, 0x40C6B0; la escritura está en 0x40CAFA): si el modelo es atómico
  (objs, tobj: `AsAtomicModelInfoPtr()` no nulo), `m_nAlpha = (flags & 0x24) ? 255 : 0`, con 0x24 =
  `STREAMING_LOADING_SCENE | STREAMING_MISSION_REQUIRED` (Ghidra; gta-reversed lo copia como `-(... != 0)` y no lo entiende).
  Lo que carga `LoadScene` detrás de la pantalla de carga aparece entero; lo que se carga jugando, desde 0. Los clump (anim)
  no se tocan: su store empieza en cero (`CBaseModelInfo::Init`, 0x4C4B10, no escribe +0x0C), así que se funden una vez por
  sesión.
- **Cuánto sube:** `CEntity::PreRender` (0x535FA0) llama `CBaseModelInfo::IncreaseAlpha` (0x532900) una vez por modelo y
  cuadro (`bHasBeenPreRendered`, que `AddEntityToRenderList` 0x5534B0 borra) para todo lo de las listas de dibujo y de
  fundido: `a < 0xEF ? a + 0x10 : 0xFF`. De 0 a 255 son **16 cuadros**. Cuenta cuadros, no tiempo: con el limitador del
  juego (activado por defecto, `RsGlobal.frameLimit = 30` en `RsInitialize` 0x619600) dura **16/30 = 0,53 s**.
- **Qué se funde:** solo el detalle. `SetupMapEntityVisibility` (0x553F60), rama visible: `m_bDistanceFade = (m_nAlpha != 255)` y
  `GetLod()->AddLodChildrenRendered()` **solo con alfa 255**. Mientras el detalle se funde, su LOD no se entera de que tiene un
  hijo dibujado y se sigue dibujando **opaco** debajo; el cuadro después de llegar a 255 el LOD se apaga de golpe (ya está
  tapado). `SetupBigBuildingVisibility` (0x554650) hace lo mismo con el LOD de un LOD. `ProcessLodRenderLists` (0x553770): un
  hijo con alfa < 255 cuyo LOD se mostraba como super-LOD le reinicia el contador (el LOD sigue), y un LOD con alfa ≠ 255 se
  marca `m_bDistanceFade` (los LOD también se funden al cargarse, sobre el cielo).
- **Borde de la distancia de dibujo:** entre el radio y el radio + 20 (o `dist/15 + 10` sin LOD si pasa de 150), rama de la banda:
  `m_bDistanceFade = true` y sin `AddLodChildrenRendered`: el detalle se desvanece sobre su LOD a medida que uno se aleja.
- **Fuera de pantalla u ocluido** (rama culled): si nadie pre-renderizó el modelo ese cuadro, `m_nAlpha = 255`. Lo que se carga
  sin verse no se funde.
- **Dibujo:** `AddEntityToRenderList` manda las de `m_bDistanceFade` a la lista ordenada de fundido
  (`CVisibilityPlugins::InsertEntityIntoSortedList`, 0x734570), que `RenderFadingInEntities` (0x5531E0) dibuja **después de lo
  opaco, de atrás hacia adelante**. `RenderEntity` (0x732B40) pone el alpha ref en 0 y usa `CalculateFadingAtomicAlpha` (0x732500):
  `alfa = m_nAlpha · min( (radio + 20 − d) / fading, 1 )`; `RenderAtomicWithAlpha` (0x732480) baja el alfa de cada material a
  `min( su alfa, alfa )` y fuerza `rpGEOMETRYMODULATEMATERIALCOLOR`. La profundidad se prueba contra lo opaco ya dibujado (el
  LOD) y se escribe (salvo `bDontWriteZBuffer`).
- III y VC (re3/reVC): la misma idea con `CSimpleModelInfo::m_alpha` e `IncreaseAlpha` +16.

### En el fork (`renderware-gtasa`, sin commit)

- `GTA/Game/Streaming/ModelAlphas.cs` (nuevo, sin motor): `m_nAlpha` por id, `ModelLoaded( def, loadingScene )`, `Increase`.
- `WorldScanner`: `m_bDistanceFade` por instancia, las ramas de arriba, `CalculateFadingAtomicAlpha`, `PreRender( segundos )`
  (sube el alfa de cada modelo dibujado y calcula `DrawAlpha( i )`), `Fading` (cuántas se dibujan < 255) y `Fade` (apagado =
  el cambio instantáneo de la 02k, para comparar).
- `WorldStreamer`: `FadeModels`, un `ModelAlphas` compartido por las áreas, `LoadScene` y el cambio de área cargan a 255, y el
  alfa va al `ModelRenderer.Tint`.
- **Borealis ya trae el fundido por instancia:** un objeto opaco con `Tint.a < 1` pasa a la lista *Faded*
  (`MeshRenderFeature.ListsFor`: `faded = obj.Tint.a < 1`) y se dibuja con `D_OPAQUE_FADE`: tramado por ruido azul en la capa
  opaca y en la prepasada (`SurfaceFadeDither` → `OpaqueFadeDepth`, `surface_passes.slangh`), según `SurfaceOutput.Opacity`; con
  MSAA, *alpha to coverage*. No hay que ordenar ni pasar por la capa translúcida (03h). `renderware.shader` pone en `Opacity`
  el alfa del fundido (`i.VertexTint.a`) para lo opaco, y lo que mezcla de por sí lo escala por `min( a, f ) / a` (los colores de
  vértice ya llevan el alfa del material) con alpha ref 0 mientras se funde.
- Arnés: `ForkHarness world-stream [--fps n] [--sin-fundido]` mide entradas (cuadros hasta 255), instancias fundiéndose y
  semihuecos (detalle < 255 con su LOD apagado). Cliente o editor: `_scripts/sbox/fork_fundido_capturas.py` (duración real,
  capturas en cámara lenta; `--recorrido` a 30 m/s; `--sin-fundido` para comparar). `fork_recorrido.py --sin-fundido` en el editor.

### Medidas (2026-12-17)

| | Con fundido | Sin fundido (`FadeModels` apagado) |
|---|---|---|
| Arnés, Grove → Downtown, menú 1,8, 5 objetos/cuadro, 7 y 30 m/s | 0 huecos, 0 semihuecos; entradas en 30–31 cuadros a 60 fps (16 pasos); ~150 fundiéndose por cuadro; LOD siempre opaco debajo | 0 huecos |
| Cliente, teletransporte a Market, 8 s | entradas en **0,47 / 0,50 / 0,54 s** del juego (mín./mediana/máx.; SA 0,533); 0 semihuecos; cuadro 13,4 ms (p95 36), GPU 2,8 ms | huecos máx. 132 en 289 cuadros **igual que con fundido** (son de la zona sin cargar); cuadro 13,4 (p95 39), GPU 2,9 |
| Cliente, recorrido a 30 m/s, 5 tramos | 0 huecos, 0 semihuecos; cuadro 13,3 ms de mediana en todos (p99 18–37); GPU 2,9–3,0; ~180 fundiéndose | 0 huecos; 13,3 ms (p99 16–32); GPU 2,9–3,0 |

Capturas seguidas del cruce LOD → detalle en cámara lenta (`TimeScale` 0,02) en `extracted/capturas/04a_cliente/` (y
`04a_cliente_sin_fundido/` para comparar): en `cruce_01` solo los LOD, en `cruce_02`–`19` el detalle tramado sobre el LOD,
en `cruce_21` el detalle opaco.

APROXIMACIONES (marcadas `APPROXIMATION:` en el código): tramado en vez de mezcla (el juego mezcla el modelo entero); los 16 pasos
van con un reloj de 30 Hz en vez de por cuadro (la misma duración que el juego con su limitador, a cualquier FPS); sin la rama
culled (no hay `GetIsOnScreen`: lo cargado detrás de la cámara se funde sin verse); los materiales recortados (las plantas, que no
son del streaming) no se funden; `tobj` sin el modelo de la otra hora; un detalle cuyo LOD aún no tiene objeto se dibuja a 255
(regla sin huecos de la 02k).

## El mapa en el mount (`World/GtaMap.cs`)

`GtaMap.Get()` / `LoadAsync()`: `MapData` leído con `MountGameFiles` (`IGameFiles` sobre el `BaseFileSystem` del mount:
sueltos + directorios de `gta3.img`/`gta_int.img`), una vez y solo al cargar la escena (~0,5 s). `GtaMap.InstanceTransform`
da la transformación de s&box de una instancia; `GtaMap.ModelPath` el recurso de su modelo.
