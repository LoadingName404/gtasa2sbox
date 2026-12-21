---
modelo: opus
esfuerzo: high
depende: [03d]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Streaming/ (colisión por área), RenderWare/Code/GTA/Resource/World/Streaming/, RenderWare/Code/GTA/Resource/World/Collision/ (nuevo); docs: fusion_renderware.md o docs/red.md (nuevo)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04d: colisión, caídas al vacío y el mapa en multijugador

Lee antes `tareas/04_fidelidad/README.md`, `LECCIONES_NFSMW.md` (red) y `docs/fusion_renderware.md` § 03d.

## Qué reporta el usuario
- Al alejarse de una zona su colisión desaparece. Lo que quedó ahí (un prop de Sandbox, un objeto del mapa) **cae al
  vacío**. En SA pasa lo mismo, pero el juego tiene cómo limpiarlo: borra lo que cae y reaparece al jugador. Así nada
  queda cayendo para siempre ni gasta recursos.
- **s&box es multijugador**: no está claro cómo se carga el mapa para los que no son el host. Hay que estar preparado.

## El problema de fondo
El streamer actual es **local y sigue a la cámara de cada cliente**: cada uno carga lo que ve. Pero la física de s&box la
simula el host (o el dueño de cada objeto). Entonces:
- un objeto o un jugador remoto lejos del host no tiene colisión en el host y cae;
- un cliente lejos del host ve el suelo, pero la simulación del host no lo tiene.

En SA la colisión **no** va atada a lo que se dibuja: `CColStore` carga la colisión por áreas alrededor del jugador
(`LoadCollision`, `RequestCollision`), aparte de los modelos (`CStreaming`). Hay que portarlo.

## Qué hacer
1. **Investigar el juego** en gta-reversed y re3:
   - `CColStore` (áreas, `LoadCollision`, `EnsureCollisionIsInMemory`, `HasCollisionLoaded`);
   - qué pasa con lo que queda fuera: `CWorld::RemoveFallenPeds` y `CWorld::RemoveFallenCars` (reaparecer en el nodo de
     camino más cercano o borrar), y cómo se borran los `CObject` caídos;
   - el límite de altura y el tiempo.

   Documentarlo con direcciones de 1.0 US.
2. **Diseñar la colisión para varios jugadores** y escribirlo en `docs/red.md` antes de programar. Propuesta a evaluar:
   - en el **host**, colisión del mapa (`ModelCollider` estáticos, sin renderer) alrededor de **todos los jugadores** y
     de los objetos físicos despiertos, con las áreas de `CColStore`. Lo visual sigue igual, local por cliente;
   - en cada **cliente**, colisión alrededor de su propio jugador, para su predicción de movimiento;
   - qué va por red y qué no:
     - el mundo estático no va por red, cada uno lo arma desde su instalación;
     - los objetos dinámicos movidos sí van (coordinar con la 04e y el PR 10);
     - la hora y el clima ya se sincronizan.
   - qué pasa si un cliente no tiene la misma versión del juego o no tiene el juego. Sandbox exige el mount, así que hay
     que verificar cómo lo maneja s&box.
3. **Limpieza de caídas** como el juego:
   - jugador (pawn de Sandbox) por debajo del límite: reaparece en el suelo más cercano o en el punto de aparición;
   - props y objetos dinámicos: se borran, o se reponen si son del mapa;
   - vehículos, cuando existan, como `RemoveFallenCars`.
4. Probar con **dos clientes** (host + uno) por script si se puede, o guiando al usuario:
   - el cliente se va lejos del host y camina sin caer;
   - deja un prop allí y no cae;
   - un prop tirado al vacío se borra;
   - el jugador que cae reaparece.

## Criterio
- Con dos jugadores separados por varios kilómetros, ninguno cae y los props quedan en su lugar en los dos.
- Lo que cae al vacío se limpia como en SA.
- El costo de la colisión extra en el host está medido.

## Estado
- [x] Comportamiento del juego documentado (`CColStore`, caídas): `docs/red.md` § 2, con direcciones 1.0 US
- [x] Diseño escrito (`docs/red.md` § 5): por propuesta del usuario, **el mapa entero con colisión** en todas las máquinas y lo
  que se dibuja local a cada cliente (§ 5.0)
- [x] Port sin motor de las áreas (`GTA/Game/Streaming/CollisionStore.cs` en el fork, sin commit) y medida con
  `ForkHarness col-areas` (`docs/red.md` § 3). Agrupa la colisión por archivo; la carga por áreas queda sin usar
- [x] Colisión del mapa entero (fork, sin commit): `WorldCollision` + `ArchiveCollider` (un objeto por archivo COL), superficies
  por forma en `CollisionSurfaces`, el streamer solo con `ModelCollider` en los objetos de object.dat
- [x] Limpieza de caídas (`RemoveFallenPeds`/`Cars`): jugador al suelo o spawn (`APPROXIMATION` hasta los nodos de camino), props
  y NPCs borrados, `DynamicObject` a su lugar
- [x] Probado y medido en el editor (`_scripts/sbox/fork_colision_red.py`, `docs/red.md` § 6): 3,7 s de armado, +0,3 ms de física
  por cuadro, ~200 MiB
- [ ] Probado con dos clientes (lo hace el usuario: `docs/red.md` § 6)
