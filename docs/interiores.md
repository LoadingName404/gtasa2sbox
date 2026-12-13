# Interiores y entradas (ENEX) — tarea 02j

Port de `CEntryExit` / `CEntryExitManager` (gta-reversed `EntryExit.cpp`, `EntryExitManager.cpp`) y del cambio de área
(`CGame::currArea`). Biblioteca: `src/GtaSaFormats/Formats/World/EntryExits.cs`. Mount: `Code/World/Interiors/GtaInteriors.cs`
y `GtaWorldStreamer.SwitchAreaAsync`. Herramienta: `GtaSaTool enex-census [--lista]`. Prueba en Play:
`_scripts/sbox/interiores_capturas.py`.

## Los datos
- **Áreas.** El byte bajo del `InstanceType` de cada `inst` es el área (0 = San Andreas, 1–18 = interiores, 13 = todas las áreas).
  Censo (Steam): 19 áreas con instancias; 44 804 en el área 0, 5 000 en interiores (las del IMG `gta_int.img` cuelgan de los IPL de
  `data/maps/interior/`), 284 en el 13. Los interiores están lejos de la ciudad (z ≈ 1000, x/y de 200–500) pero dentro de la misma
  caja del mundo, así que **no se mezclan con el mundo abierto** gracias al área, como en el juego (`IsInCurrentArea`).
- **`enex`** (sección de los IPL de texto, 18 campos): `x y z ángulo rangoX rangoY ? | xSalida ySalida zSalida ángSalida | área flags
  "nombre" cielo peatones horaOn horaOff`. 376 entradas en 37 IPL.
- **Pares.** Con `CreateLinkedPair` (bit 4, 230 entradas) la entrada se enlaza con la primera, del mismo nombre, que no la tenga
  (`LinkEntryExit`). La del mundo abierto (con bandera, área 0) **lleva a la salida de la otra** (`ms_SpawnPoint = m_Link`): la
  posición, el rumbo y el área de llegada son los de `m_Link->m_ExitPos`, `m_ExitAngle` y `m_Area`. La otra mitad recuerda por cuál
  se entró (`m_Link->m_Link = this` en `TransitionStarted`): varios exteriores comparten un interior (Ammu-Nation, Burger Shot) y la
  salida vuelve a la puerta usada. `EntryExitTable.Use` hace ese paso.
- Sin enlace (66 entradas): la propia entrada lleva a su `Exit` y su `Area`.
- Posición de llegada = `Exit + (0,0,1)` (centro del ped), la entrada tiene `z + 1`; `FindValidTeleportPoint` busca un punto libre
  (esfera de 0,35 m) en 8 direcciones a 1,25 y a 2 m.

## Lo que hace el juego y cómo queda aquí
| Juego | Aquí |
|---|---|
| `CEntryExitManager::Update`: marcador cono a < 40 m de la cámara si `bEnableAccess`, abierta a esa hora y (con enlace y de esta área, o sin enlace y de otra) | `EntryExitTable.ShowsMarker` + `GtaInteriors.UpdateMarkers`: estrella amarilla (`coronastar`) que late; hasta 16 |
| `CEntryExit::IsInArea`: punto dentro del rectángulo (girado por el ángulo de entrada) y `|z − EntranceZ| < 1` | `EntryExit.IsInArea` (el jugador cuenta 1 m sobre los pies) |
| `TransitionStarted` (camina a la puerta, abre) | **No portado**: se cruza al pisar el rectángulo |
| `TransitionFinished`: fundido 1 s, `CGame::currArea`, `LoadScene`, teletransporte, rumbo, `StartExtraColour(cielo − 1)` o `StopExtraColour` | fundido de 0,5 s a negro (`HudPainter`), `SwitchAreaAsync`, teletransporte con `FindValidTeleportPoint`, `GameTimeCycle.StartExtraColour/StopExtraColour` (agregados a la 02g) |
| `ms_exitEnterState`: no vuelve a disparar hasta salir de todos los rectángulos | `_armed` |
| `CGame::CanSeeWaterFromCurrArea` | `GtaInteriors.CanSeeWater` apaga el agua (`GtaWater`) fuera del área 0/5 |

### `SwitchAreaAsync` (cambio de área del streamer)
1. `WorldLayout( map, área )` por área (se guarda: ~10 ms los interiores, 53 ms el mundo; incluye las instancias del área y las del 13).
2. `LoadSceneRequests` en el punto de llegada y carga de esos modelos **con el mundo anterior todavía en pie**.
3. En un solo paso (sin ceder el hilo): destruye los objetos de antes, cambia layout y escáner, `Scan` + `Apply(sin presupuesto)`.
   La colisión del destino existe antes de mover al jugador. Durante 1,5 s la cámara que sigue el streamer es el punto de destino
   (la de Sandbox tarda unos cuadros en llegar al jugador).
Medido (editor, Play): 0,4–0,7 s por cambio incluido el fundido; casa de CJ 36 objetos, Ammu-Nation 161, bar 141; el mundo de
vuelta tarda ~2 s en llenarse (los modelos siguen en caché, solo se recrean los objetos).

## Cómo probar
- `GtaSaTool enex-census [--lista]`: cuentas, banderas, pares, destinos sin objetos (0), salidas a menos de 30 m de un objeto de su área (278 de 285).
- En el juego: elegir "San Andreas" y pisar la puerta de una casa/tienda (la de CJ está frente al spawn). Consola: `gtasa_enex` lista las
  entradas; `gtasa_enex AMMUN1` cruza esa (si ya estás dentro, sale por ella).
- `python -I _scripts/sbox/interiores_capturas.py [--solo caso]`: entra y sale por CARLS, AMMUN1, FDBURG, POLICE1, BAR1 y por pisar
  la entrada; comprueba área, posición, suelo y objetos; capturas en `extracted/capturas/02j/`.

## APROXIMACIONES / sin portar
- No camina hasta la puerta ni abre puertas (`CTaskComplexGotoDoorAndOpen`), ni cámara fija durante la transición.
- Sin vehículos (el juego deja pasar coches/motos según `CarsAndAircraft`/`BikesAndMotorcycles`), sin peatones de interior
  (`GenerateAmbientPeds`, `NumPeds`), sin el nombre de la zona en pantalla, sin `AcceptNpcGroup`, `RewardInterior` (tienda de ropa/armas del script).
- Las entradas que el script mantiene cerradas (`BurglaryAccess`, 37 casas) están abiertas; `UnknownBurglary` no se sortea.
  Entradas habilitadas/deshabilitadas por misión: todas habilitadas.
- Marcador: estrella aditiva amarilla, no el cono 3D giratorio.
- Referencia del alpha test en interiores (`CGame::currArea ≠ 0` no pone 140): los materiales siguen con la referencia de fuera
  (02f). Visible como techos de Ammu-Nation con textura salpicada: pendiente de comparar con el juego.
- Luz: los interiores usan el timecyc con el color extra de la entrada (`SkyColor − 1`); el sol de s&box sigue prendido (APROXIMACIÓN).
  Sin nubes/lluvia: la lluvia no está portada.
- 2DFX `enex` de los DFF (entradas de interiores de modelos, p. ej. tiendas con cartel): no leídas, solo las de los IPL.
- Cada cliente lleva su propio jugador y su propia área; los objetos del mundo son locales, otro jugador en otro interior se ve con
  su transform pero sin el interior.
