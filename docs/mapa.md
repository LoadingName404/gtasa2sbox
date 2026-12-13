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
  mientras no se lea `object.dat`, APROXIMACIÓN). En Grove no hay ninguna.
- **`tobj`:** visibles si `CClock::GetIsTimeInRange( on, off )` (hora en [on, off), da la vuelta si on > off).
- **LOD:** el `lod` de una instancia apunta a otra instancia (02d); cómo queda enlazado y cuándo se cambia está abajo.
- Pendiente: matriz especial del cruce de tren (`MI_TRAINCROSSING`), vidrios de `CGlass`, objetos de `object.dat`
  (dummies que pasan a `CObject`), IPL que el script quita o pone (`REMOVE_IPL`/`REQUEST_IPL`).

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
  destruye cuando deja de recorrerla; el renderer se prende solo si se dibuja en el cuadro. Crear tiene 3 ms por cuadro.
- Cargador: un modelo a la vez, el pedido más cercano (delante) primero, 6 ms de hilo principal por cuadro.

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

## El mapa en el mount (`World/GtaMap.cs`)

`GtaMap.Get()` / `LoadAsync()`: `MapData` leído con `MountGameFiles` (`IGameFiles` sobre el `BaseFileSystem` del mount:
sueltos + directorios de `gta3.img`/`gta_int.img`), una vez y solo al cargar la escena (~0,5 s). `GtaMap.InstanceTransform`
da la transformación de s&box de una instancia; `GtaMap.ModelPath` el recurso de su modelo.
