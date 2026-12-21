# Colisión, caídas al vacío y el mapa en multijugador (04d)

Diseño e implementación en el fork (`sbox-mounts`, rama `renderware-gtasa`). Estado: **hecho** con la propuesta del usuario
(§ 5.0): la colisión del mapa entero, cargada siempre y aparte del dibujo, y la limpieza de caídas (§ 5.4). Probado en el editor
(§ 6); falta la prueba con dos clientes, que hace el usuario. Las áreas de `CColStore` (`GTA/Game/Streaming/CollisionStore.cs`)
quedan portadas y medidas (`ForkHarness col-areas`): agrupan la colisión por archivo y sirven si algún día hiciera falta volver a
cargarla por áreas (§ 5.1–5.3, sin usar).

## 1. El problema

Hoy la colisión del mapa va pegada a lo que se dibuja: el `WorldStreamer` le pone un `ModelCollider` a cada instancia que crea, y
crea lo que la cámara de **ese** cliente ve. En s&box la física la simula el dueño de cada objeto:

- los **props** de Sandbox son del host (`PropSpawner.SpawnWithPhysics` → `go.NetworkSpawn( true, null )`, sin dueño): los simula el
  host aunque estén al lado de un cliente que está a 3 km del host. En el host no hay suelo ahí → caen;
- el **jugador** lo simula su propio cliente (`GameManager` → `NetworkSpawn( owner )`; en los demás es un proxy que sigue la
  transformación que llega por red): su suelo es el que carga su cliente, y eso ya funciona;
- los **objetos dinámicos del mapa** (`DynamicObject`, PR 10) son locales a cada cliente (`NotNetworked`): cada uno simula los suyos.

En el juego la colisión **no** depende del dibujo: la carga `CColStore` por áreas alrededor del jugador, aparte de `CStreaming`.

## 2. Lo que hace el juego (1.0 US)

### `CColStore` (gta-reversed `Collision/ColStore.cpp`)
- **Un slot por archivo `.col`** de los IMG (`CStreaming::LoadCdDirectory`, `AddColSlot` 0x411140). El slot 0 es `"generic"`
  (`Initialise` 0x4113F0) y nunca se mueve. Por el nombre: `procobj`, `proc_int`, `proc_int2` son **procedurales** (siempre
  cargados) y `int_la*`, `int_sf*`, `int_veg*`, `int_cont*`, `gen_int1..5`, `gen_intb`, `savehous*`, `levelmap*`, `stadint*`,
  `props` y `props2` son de **interiores**.
- `LoadCollisionFileFirstTime` (0x5B5000): cada modelo del archivo recibe un `CColModel` nuevo con ese slot (el último gana; en SA
  no hay modelos repetidos). `bIsLod` en realidad significa "el modelo es dueño de su COL": se apaga si la colisión viene de otro
  lado (incrustada en el DFF, el otro modelo de un `tobj`, un LOD con la del hijo) y solo esos se cargan y borran por slot.
- **Área de cada slot** (`m_Area`): al crear cada instancia, `CFileLoader::LoadObjectInstance` (0x538090) estira el área del slot
  de su COL hasta su rectángulo (`GetBoundRect` 0x534120, `CRect::Restrict` 0x404200) si el COL tiene volúmenes. Después
  `BoundingBoxesPostProcess` (0x410EC0) agranda cada área **120 unidades** por lado (`Resize` 0x404260).
- **`LoadCollision`** (0x410860), cada cuadro desde `CStreaming::Update` (0x40E670) con la posición del jugador (o del vehículo
  a control remoto), adelantada `velocidad del vehículo × 20 pasos` en x e y:
  - `SetCollisionRequired` (0x4104E0): marca los slots cuya área contiene el punto. Desde el mundo abierto (área 0) se saltan
    los de interiores (`SetIfCollisionIsRequired` 0x4103D0);
  - por cada entidad de misión viva (peds y vehículos de `CTheScripts::MissionCleanUp`, salvo `bDontLoadCollision`) marca con la
    regla **reducida**: el área achicada **80** unidades y solo interiores si la entidad está en un interior, o solo exteriores
    (`SetIfCollisionIsRequiredReducedBB` 0x410470);
  - cada slot marcado, procedural o con referencias se pide si no está; cualquier otro activo se borra (`RemoveCol` 0x410730:
    quita los volúmenes; la caja del modelo queda).
- **`EnsureCollisionIsInMemory`** (0x410AD0): si el jugador está **110** unidades dentro de un área cuyo slot no está, lo carga en
  el momento (`LoadAllRequestedModels`, mensaje "LOADCOL"). `RequestCollision` (0x410C00) pide lo mismo sin esperar y
  `HasCollisionLoaded` (0x410CE0) lo pregunta.
- **Referencias**: un `CObject` suma una al slot de su modelo (`CObject::Init` 0x59F840) y la quita al borrarse: su propio COL no
  se va mientras exista. El suelo bajo él sí puede irse.
- **Esperar la colisión** (`m_bIsStaticWaitingForCollision`): lo que crea un script queda quieto (fuera de la lista de objetos
  que se mueven) hasta que `CMissionCleanup::CheckIfCollisionHasLoadedForMissionObjects` (0x4652D0, Ghidra) ve
  `HasCollisionLoaded` y `CIplStore::HaveIplsLoaded` en su posición; entonces vuelve a moverse (los autos, además,
  `PlaceOnRoadProperly`).
- La colisión del juego **no filtra por área**: los interiores no chocan con el exterior porque están en otro lugar del espacio.

### Caídas (`World.cpp`)
- `CWorld::Process` (0x5684A0) cada 8 cuadros: cuadro % 8 == 1 → `RemoveFallenPeds` (0x565CB0); == 5 → `RemoveFallenCars`
  (0x565E80). Límite: **z ≤ −100** (`MAP_Z_LOW_LIMIT`).
- **Peds**: el jugador y los que no creó la población → al nodo de camino de peatones más cercano
  (`ThePaths.FindNodeClosestToCoors`, sin límite de distancia) + 2 en z, o a (x, y, −95) si no hay nodo; velocidad a cero. Los de
  la población se borran (`CPopulation::RemovePed`).
- **Vehículos**: los de misión no quemados, el del jugador o con el jugador al volante → al nodo de peatones más cercano + 3, o a
  (x, y, 0); los aleatorios y los estacionados se borran; los demás se quedan.
- **Objetos**: no hay límite de altura. `CPopulation::ManageObject` (0x615DC0, Ghidra; 1/32 del pool por cuadro) devuelve a dummy
  un objeto a más de **80 m** del jugador (750 las bases de misiles) cuya posición original está más lejos que su distancia de
  dummy; los temporales se borran a más de 54,5 m (o 25 fuera de pantalla, o al vencer). Como 80 m es menos que el margen de
  colisión, un objeto del mapa nunca queda donde no hay suelo.

## 3. Medidas (`ForkHarness col-areas`, salida en `extracted/04d/col-areas.txt`)

- **251 archivos COL** (249 con área), 10 155 modelos, ningún modelo en dos archivos, ninguna instancia con volúmenes sin archivo.
  3 procedurales (919 instancias) y 34 de interiores.
- Lado mayor de las áreas (con los 120): mín 263, mediana 996, p90 2 534, **máx 6 190** unidades.
- **23 012 instancias** reciben colisión propia (sin edificios grandes ni los 15 984 objetos de object.dat, que la llevan en su
  `DynamicObject`).
- Varios archivos cubren casi todo el mapa (objetos compartidos): `vegepart` (7 535 árboles), `dynamic` (2 083),
  `vegaxref` (1 409), `props2`/`props` (interiores, 1 034 / 946), `counxref`, `laxrefdocks`, `multiobj`, `sfxref`, `laxref`... Por eso
  **en cualquier punto del mapa el juego tiene ~11 300–13 500 instancias con colisión cargadas** (9–17 archivos, 370 000–570 000
  triángulos), y casi todas son las mismas.
- **Lo que suma un segundo jugador lejos** al host: Grove + Downtown LS, 5 archivos y 214 instancias (36 000 triángulos); Grove +
  Downtown SF, 10 / 653 / 105 000; Grove + Las Venturas, 9 / 1 660 / 165 000; SF + LV, 9 / 2 074 / 208 000.
- Margen real: desde cada punto hasta el borde más cercano de las áreas que lo contienen hay de 1 a 120 m (el jugador está cerca
  del borde de alguna y lejos del de otras): con 120 de margen el juego carga cada archivo bastante antes de llegar.
- Recorrido Grove → Downtown → Santa Maria (2,3 km): 38 cargas y 24 descargas de archivos.
- `CollisionStore.Update`: 9 µs con 1 centro, 28 µs con 4, 90 µs con 16 (sin motor).
- **El mapa entero**: 23 012 instancias con colisión (6 634 modelos), 2 255 656 triángulos colocados (1 587 222 contando cada modelo
  una vez); sin los archivos de interiores, 20 609 instancias y 2 061 673 triángulos. Es **1,8 veces las instancias y ~4 veces los
  triángulos** de lo que el juego ya tiene cargado alrededor de un jugador.

## 4. Lo que hace s&box (sbox-public)

- **Sin el juego no se entra**: al unirse, el cliente monta los mapas del host (`SceneNetworkSystem.MountMaps`); si el mount no
  está o no está instalado, `DisconnectException( "Mount is not available: gtasa" )`. Los props de un mount que el cliente no
  tiene (spawneados con `MountSpawner`) se ven como un cubo con `MountMetadata`.
- **Versión del juego**: s&box no compara nada. Cada cliente arma el mapa desde su instalación; el host manda solo posiciones. Si
  los datos del mapa difieren (otra versión, mods), cada uno ve y choca con su mapa y los props del host pueden quedar flotando o
  enterrados en el cliente.
- **Física en red**: simula el dueño (`!IsProxy`); en los demás el `Rigidbody` es cinemático y sigue la transformación de red
  (`Rigidbody.ShouldSimulatePhysics`). Lo que simula el host: props, NPCs y (cuando existan) vehículos sin conductor.
- **Escena**: los objetos que creamos (streamer, colisión) son `NotNetworked`: nunca viajan. Lo que viaja ya está resuelto: la
  hora y el clima (03e).

## 5. Diseño

### 5.0 Lo implementado (propuesta del usuario): el mapa entero con colisión
El juego carga la colisión por áreas solo por la memoria de 2004 (la PS2 tenía 32 MB); su física no depende de que falte
(no filtra por área, § 2). Cargar **todos los archivos a la vez**, como cualquier mapa de Sandbox, da el mismo comportamiento
dentro de cada área y elimina el problema de raíz:
- el host tiene suelo en todo el mapa: los props, NPCs y vehículos que simula no caen estén donde estén;
- cada cliente tiene el suyo para su predicción, sin depender de su cámara;
- sobran los centros por jugador (§ 5.2), congelar props lejanos (§ 5.3) y mandar el área de cada jugador por red (§ 5.5);
- funciona igual en una partida sola, en el host, en un cliente y en un servidor dedicado.

Cómo (fork, `GTA/Resource/World/Collision/`):
- **`WorldCollision`** (componente, lo crea `WorldLoader.BuildStreamedWorld` solo para SA; `NotSaved`/`NotNetworked`): en la
  pantalla de carga (`ISceneLoadingEvents.OnLoad`) arma el `WorldMap`, los edificios grandes (`SanAndreasLodRules.Link`) y el
  `CollisionStore` con `GTAMount.CollisionArchives` (cada `.col` de los IMG con sus modelos, en orden de carga). En un hilo de
  trabajo hace el `CollisionMesh` de cada modelo distinto; en el principal, un modelo de solo colisión por modelo
  (`<modelo>.collision`, sin DFF ni texturas) y un `GameObject` por archivo (tag `world`) con un `ArchiveCollider`. Cede el hilo
  cada 50 ms y pone el título de la pantalla de carga.
- **`ArchiveCollider : Collider`** (estático, cóncavo): `CreatePhysicsShapes` agrega a su cuerpo las mallas (`AddShape( MeshPart,
  transform )`) y cascos de cada instancia con su transformación, con la superficie de la parte y las de cada material, como el
  `ModelCollider` con `UseShapeSurface`.
- **Superficies del juego**: `CollisionSurfaces.RegisterShape( forma, tabla, modelo→cuerpo )`; `FromTrace` busca primero la
  forma tocada. El mapa triángulo → superficie se arma comparando los centros de `PhysicsShape.Triangulate` con los del COL; si
  no coinciden en el espacio del modelo prueba deshaciendo la transformación de la instancia (no está documentado en qué espacio
  devuelve los vértices el motor; con las dos pruebas todas las superficies salen bien).
- **`WorldStreamer`**: solo les pone `ModelCollider` a las instancias de object.dat (los `CObject` del juego, con su
  `DynamicObject`); al resto ya no. Edificios grandes (LOD): sin colisión, como en el juego.
- `APPROXIMATION: collision isn't streamed` en el comentario de `WorldCollision`.

Queda igual: lo de la 04e (las farolas y demás objetos de object.dat siguen locales a cada cliente y cerca de su cámara: en el
host no existen junto a un cliente lejano, y un prop del host los atraviesa).

### 5.1 Alternativa sin usar: la colisión por áreas (port de `CColStore`)
- **`CollisionStore`** (sin motor, hecho): slots, áreas, `Update` para varios centros, `HasCollisionLoaded`, `Missing`
  (`EnsureCollisionIsInMemory`), `LookAhead`, referencias.
- **`WorldCollision`** (componente nuevo, `GTA/Resource/World/Collision/`): lo crea el `WorldLoader` junto al streamer. Cada cuadro
  junta los centros (§ 5.2), llama a `Update` y aplica: por cada archivo que entra, **un `GameObject` con un `Collider` propio
  (`ArchiveCollider : Collider`, estático, tag `world`)** cuyas formas son las del COL de cada instancia del archivo con su
  transformación (`PhysicsBody.AddShape( MeshPart, transform )` sobre un modelo de solo colisión, sin DFF ni texturas); por cada
  archivo que sale, se destruye. Así son ~15–25 objetos en vez de ~12 000.
  - Modelos de solo colisión: `CollisionMesh` del COL (lo mismo que hoy lleva el modelo del mundo), en caché por modelo con cuenta
    de referencias por archivo.
  - Superficies: `CollisionSurfaces.FromTrace` hoy saca el modelo del `ModelCollider` del objeto tocado; se agrega la búsqueda
    forma → modelo para el `ArchiveCollider` (cambio chico en `CollisionSurfaces`).
  - Edificios grandes (LOD): sin colisión, como ahora. Instancias de object.dat: su colisión sigue en el `DynamicObject` del
    streamer (en el juego son `CObject` que aparecen cerca del jugador).
- **El `WorldStreamer` deja de poner `ModelCollider`** a las instancias normales (solo lo conserva el `DynamicObject`). Su
  `NearGround` sigue funcionando: traza contra el tag `world`.
- **Carga inicial y cambios de área**: el `OnLoad` (pantalla de carga) y `SwitchAreaAsync` llaman a `Missing` en el destino y crean
  esos archivos antes de soltar al jugador (`EnsureCollisionIsInMemory`). El `AddCollisionNeededAtPosn` del enex (EntryExit.cpp)
  es lo mismo.
- Alternativa más simple, si el `ArchiveCollider` diera problemas: un objeto con `ModelCollider` por instancia (como hoy), pero
  ~12 000 objetos por jugador. Se decide midiendo (§ 6).

### 5.2 Centros: dónde se carga colisión en cada máquina
| Máquina | Centros (regla del jugador: área entera) | Centros (regla reducida, −80) |
|---|---|---|
| **Host** (y una partida sola, y el editor) | **cada jugador conectado** (su `PlayerController`, local o proxy), con su área; la cámara local si no hay jugador | cada cuerpo **despierto** que simula el host (props, NPCs, vehículos): las "entidades de misión" del juego |
| **Cliente** | su jugador (y su cámara) | sus cuerpos despiertos (lo que simule él mismo) |
| Servidor dedicado | cada jugador | cuerpos despiertos |

Con esto un cliente lejos del host tiene suelo en el host alrededor suyo (para los props que deje ahí), y él mismo tiene el suyo
para su predicción. Lo que se dibuja sigue local y sigue a la cámara de cada uno, como hoy.

### 5.3 Lo que queda sin colisión: quieto hasta que vuelva (port de `m_bIsStaticWaitingForCollision`)
En el que simula (`!IsProxy`), un `Rigidbody` dormido cuya posición no tiene colisión cargada (`HasCollisionLoaded` falso) se
pone `MotionEnabled = false` antes de que se borre el archivo, y se suelta cuando vuelve a estar (el chequeo de 0x4652D0).
Así un prop que quedó lejos de todos los jugadores no cae ni gasta física: queda donde estaba hasta que alguien vuelve. Los
despiertos no lo necesitan: son centros (§ 5.2) y tienen su suelo.

### 5.4 Limpieza de caídas (port de `RemoveFallenPeds`/`RemoveFallenCars`, hecho en `WorldCollision`)
Cada 8 cuadros como el juego (cuadro % 8 == 1 los jugadores, == 5 lo demás), solo sobre lo que simula esta máquina
(`!IsProxy`), con z ≤ −100 unidades del juego (`MAP_Z_LOW_LIMIT`):
- **jugador** (`PlayerController` local): el juego lo pone en el nodo de camino de peatones más cercano + 2. `APPROXIMATION`
  hasta portar los caminos (`nodes*.dat`, `CPathFind`): al suelo bajo su (x, y) (`CWorld::FindGroundZForCoord`, 0x569660: línea
  vertical de 1000 a −1000 contra `world`) + 2, y si no hay suelo, al punto de aparición; velocidad a cero. Aviso en la consola;
- **props, NPCs y ragdolls** (`Rigidbody` sin jugador; `ModelPhysics` por su centro de masa): se destruyen, como los peds y autos
  aleatorios del juego;
- **objetos del mapa** (`DynamicObject`): `ResetToDummy()`, vuelven a su lugar (lo mismo que su `ManageObject` a 80 m);
- **vehículos**, cuando existan: `RemoveFallenCars` tal cual (los de misión o del jugador al nodo + 3; los aleatorios se borran).

### 5.5 Qué va por red
| Qué | ¿Viaja? |
|---|---|
| Mapa estático (dibujo y colisión) | No: cada uno lo arma desde su instalación |
| Hora y clima | Ya viaja (03e) |
| Props, NPCs y su posición | Ya viaja (Sandbox / s&box) |
| Área (interior) de cada jugador | No hace falta con el mapa entero: los archivos de interiores están cargados siempre |
| Huella del mapa del host | Sin hacer (opcional): un número (instancias y hash de IPL/IDE) para avisar si el mapa del cliente no es el del host. s&box solo exige que el cliente tenga el mount |
| Objetos dinámicos del mapa: vida y rotura | **Sí, el golpe** (04e, `ObjectNet`, RPC estáticos; ver [vida_objetos.md](vida_objetos.md)): cada máquina aplica los mismos golpes a su objeto y todos ven el mismo resultado |
| Objetos dinámicos del mapa: posición de lo suelto | No (locales). El host no tiene las farolas cerca de un cliente lejano (un prop del host las atraviesa, y sus armas no las dañan) |

### 5.6 III y VC
VC tiene el mismo `CColStore` por áreas (reVC `collision/ColStore.cpp`: `LoadCollision` con el área entera para el jugador, −80
para las entidades de misión, −110/−115 para pedir y esperar); III carga toda la colisión al empezar (re3 no tiene `ColStore`). En
el fork III y VC arman su mundo por celdas con la colisión horneada, así que el componente se agrega solo para SA; `CollisionStore`
sirve para VC cuando se porten sus reglas (otro PR).

## 6. Pruebas y costo

`_scripts/sbox/fork_colision_red.py` (editor del fork en Play, Sandbox, cámara en Grove Street; log en
`_scripts/sbox/logs/`, sin versionar). Segunda pasada (editor ya abierto; la primera, en frío, dio 7,7 s de armado):

| Qué | Resultado |
|---|---|
| Armado en la pantalla de carga | **3,7 s**: mallas 0,7 s (hilo de trabajo), 6 634 modelos 1,4 s, 248 archivos 1,6 s |
| Objetos y formas | 248 objetos, 23 012 instancias, 23 012 formas (una malla por instancia); antes ~1 900 objetos con `ModelCollider` solo alrededor de la cámara (ahora 268, los de object.dat) |
| Física por cuadro (con / sin) | **0,65 / 0,34 ms** (+0,3 ms, en tres alternancias de 4 s); el cuadro no cambia: 13,3 ms |
| Memoria | ~200 MiB del proceso vuelven al destruir toda la colisión (cota baja: el asignador nativo puede no devolver todo) |
| Volver a crear las formas | 1,2 s (al reactivar el objeto raíz) |
| Suelo lejos de la cámara | Las Venturas Strip z 9,7 `TARMAC`, Downtown SF z 34,0 `DEFAULT`, Chiliad z 482,7 `P_DIRTROCKY`, desierto z 41,4 `P_SAND_COMPACT`; mar abierto sin suelo |
| Caja suelta en Las Venturas (el streamer no tiene nada ahí) | no cae: a los 6 s, dormida a 0,5 m del suelo (su medio lado) |
| Caja en mar abierto bajo el agua | borrada al llegar a z −100, a los 3,2 s |
| Jugador en z −150 | devuelto al suelo + 2 a los 2 s, en el suelo 2 s después. También cada vez que la prueba apagó la colisión |

Falta (lo hace el usuario): **dos clientes**. El cliente camina a otra ciudad sin caer; deja un prop ahí y no cae en ninguno de
los dos; un prop tirado al mar abierto desaparece en los dos. s&box no deja abrir un segundo cliente por script.

## 7. Decisiones del usuario (18-12-2026)

1. Colisión **por archivo** (`ArchiveCollider`), con la de instancia de respaldo. Elegido.
2. Props lejos de todos: quietos hasta que vuelva alguien. Elegido, pero con el mapa entero (§ 5.0) ya no hace falta.
3. Jugador que cae: suelo bajo él o punto de aparición ahora (`APPROXIMATION`), nodos de camino cuando se porten. Elegido.
4. Área por red y huella del mapa: sin respuesta. Con el mapa entero el área ya no hace falta; la huella queda como aviso opcional.
5. **El usuario propone el mapa entero con colisión** (§ 5.0), con la colisión en todas las máquinas y lo que se dibuja local a
   cada cliente, "como siempre lo ha hecho s&box". Implementado.
