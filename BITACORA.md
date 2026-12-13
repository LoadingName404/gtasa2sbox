# BITÁCORA técnica

Estado técnico por sistema. Cada chat edita solo su sección, con cambios pequeños.

## Instalaciones de GTA SA (revisado 2026-12-10, solo lectura)

| | Steam (principal) | Copia con mods |
|---|---|---|
| Ruta | `E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas` | `E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas` |
| AppID / build | 12120 / buildid 459558 (`appmanifest_12120.acf`) | — |
| Ejecutable | `gta-sa.exe` 5 971 456 B (versión Steam nueva) | `gta-sa.exe` igual + `gta_sa.exe` 14 383 616 B (md5 `2b5066bd4097ac2944ce6a9cf8fe5677`, probable 1.0 US por downgrader, verificar) + `gta_sa.pdb` (origen desconocido, verificar) |
| `models/gta3.img` | 937 680 896 B, cabecera `VER2` | mismo tamaño |
| `models/gta_int.img` | 150 024 192 B | idéntico (md5) |
| `models/player.img`, `cutscene.img` | 66 738 176 / 26 947 584 B | mismos tamaños |
| `anim/` | `anim.img` 10 688 512, `cuts.img` 270 096 384, `ped.ifp` 1 433 248 | idénticos |
| `audio/streams` | AA ADVERTS AMBIENCE BEATS CH CO CR CUTSCENE DS HC MH MR NJ RE RG TK | solo AA AMBIENCE BEATS CUTSCENE (radios quitadas) |
| Mods | — | modloader (`modloader/`), CLEO, `_noDEP.asi`, CrashInfo, "Essentials Pack" |

- `data/handling.cfg`, `vehicles.ide`, `peds.ide`, `timecyc.dat`, `gta.dat`, `carcols.dat`, `weapon.dat`: **idénticos
  (md5)** en las dos. Los mods de la segunda van por modloader, así que sus archivos base son los de Steam.
- Conclusión: el mount apunta a la de **Steam** (AppID 12120, sin junction). La copia con mods sirve para Ghidra
  (`gta_sa.exe` 1.0) y para comparar en juego.

## Mount (`sbox/gtasa_mount`)

Esqueleto creado el 2026-12-10: `.sbproj` tipo `mount`, `GtaSaMount` (ident `gtasa`, AppID 12120, comprueba
`models/gta3.img`, registra en el log qué ejecutable encontró). Todavía no registra recursos. Montado por la prueba de humo el 2026-12-10 (engine 26.12.08a): `instalado=True montado=True`.

- 2026-12-12: registra la escena `mount://gtasa/maps/sanandreas.scene` (tarea 02e, ver su sección): San Andreas sale en
  la pantalla de mapas de s&box (Mounts → GTA SA).

## Biblioteca de formatos (`src/GtaSaFormats`)

Proyecto creado el 2026-12-10. **IMG v2 hecho** (`Formats/Img/ImgArchive.cs`, validado contra DragonFF en 6 IMG; `GtaSaTool img-list/img-extract`; ver `docs/formatos.md`). Orden previsto: IMG (01c, hecho) → TXD (02a, hecho) → DFF (02b, hecho) → COL (02c, hecho) → gta.dat/IDE/IPL
(02d, hecho) → timecyc, water.dat… (02g, 02h). Vehículos, IFP y audio, en categorías posteriores.

## Texturas / TXD (tarea 02a)

Hecho el 2026-12-10 (`docs/formatos.md`). Lector RW+TXD en `Formats/Rw/` y `Formats/Txd/` (D3D8/D3D9: DXT1/2/3/4/5, 8888, 888,
565, 1555, 555, 4444, L8, A8L8, PAL8, PAL4). `txd-survey`: 3720 TXD, 32 234 texturas, 0 errores. Validado contra DragonFF (2 337
mips iguales). Mount: `mount://gtasa/txd/<txd>/<textura>.vtex` por demanda; índice de 32 229 texturas al montar (~5,6 s). Probado en
el editor con DXT1/DXT3/PAL8/mips/BGRX/BGRA (`_scripts/sbox/pasos/textura.cs`). Lo que la instalación no tiene (DXT5, 565, 1555,
4444, L8, PAL4) no se probó. Los mips DXT de menos de 4 px vienen con tamaño 0 y se descartan.

## Modelos / DFF y ejes (tarea 02b)

Hecho el 2026-12-10 (`docs/formatos.md` → DFF y Ejes). Lector en `Formats/Dff/` (Clump, frames, geometrías, materiales,
atómicos; Bin Mesh, prelight nocturno, 2DFX decodificado, MatFX, reflexión/especular, UV anim; el resto se cuenta y se salta).
`dff-survey`: 15 347 DFF, 0 errores. Validado contra DragonFF: 2 562 DFF, 54 289 campos iguales, 0 distintos
(`_scripts/dff_validate.py`). **Ejes verificados:** GTA y s&box son dextrógiros con Z arriba y cara frontal antihoraria →
solo escala metros→pulgadas (`GtaSpace` / `GtaSpaceSbox`), sin invertir triángulos. Mount:
`mount://gtasa/models/<modelo>.vmdl` (14 876 en 17 ms), regla del juego para objetos (último atómico no `_dam`, sin su
frame), prelight de día en `Color` y de noche en `TexCoord(4)`. Material provisional `complex` reemplazado por el shader del mundo
en la 02f (TXD ahora del IDE + `txdp`). Probado en el editor (edificio, reja con alfa, árbol, cartel legible;
300 modelos sin error). APROXIMACIONES: normales suaves calculadas cuando el DFF no las trae; alpha test 0,5; TXD por nombre.

## Colisión / COL y superficies (tarea 02c)

Hecho el 2026-12-10 (`docs/formatos.md` → COL y Superficies del juego). Lector en `Formats/Col/ColFile.cs` (COLL, COL2, COL3,
COL4; esferas, cajas, malla con vértices comprimidos, superficie por triángulo, grupos de caras, malla de sombra; las
líneas se saltan) y `Formats/Data/SurfInfo.cs` (`surfinfo.dat` 179 filas, `surfaud.dat`, `surface.dat`; ids = `eSurfaceType`
con la tabla de nombres fija del ejecutable). `col-survey`: 253 archivos, 10 161 modelos, 0 errores, todos los materiales
dentro de 0..178. Validado contra DragonFF: 10 161 modelos, 0 distintos (`_scripts/col_validate.py`). **Las caras de COL son
horarias** vista desde la normal (581 148 arriba vs 53 028 abajo) → el mount las emite (A, C, B) (`GtaSpace.ColFrontFaceCounterClockwise`).
`models/coll/peds.col` no es colisión (señuelo de `ValidateVersion`): se salta. Mount: `ColIndex` (10 161 colisiones + 179
superficies en 72 ms), la colisión va en el mismo `Model` (`DffModelLoader.Build(…, col)`), cada triángulo con su superficie del
juego consultable con `CollisionSurfaces.FromTrace( tr )`. Probado en el editor (`pasos/colision.cs`): trazas al suelo con la
altura y superficie del COL (terreno, suelo con cajas, cajas, esferas), un solo lado, esferas físicas apoyadas.
APROXIMACIONES: esferas como icosfera inscrita de 80 triángulos; cajas y esferas como malla (el builder no da superficie por
primitiva); líneas de COL2+ sin leer. `SurfaceMap.Sbox(nombreGta)` es el contrato con la 02n (hoy todo `default`).

## gta.dat, IDE e IPL (tarea 02d)

Hecho el 2026-12-10 (`docs/formatos.md` → gta.dat, IDE e IPL). `Formats/Data/GtaDat.cs` + `Formats/Map/` (`IdeFile`, `IplFile`
texto y binario `bnry`, `MapData.Load( IGameFiles )`). Orden del juego: `default.dat` y `gta.dat`; cada IPL de texto seguido de sus
`<nombre>_stream*.ipl` de `gta3.img`; el `lod` de una instancia indexa la lista de `inst` del IPL de texto. `map-census` (0,4 s):
**50 769 instancias** (9 268 texto + 41 501 en 185 binarios), 14 045 objs + 160 tobj + 54 anim, 0 instancias sin modelo, 0 sin
DFF/TXD, 0 LOD rotos. Validado contra DragonFF (`_scripts/map_validate.py`): 294 archivos, 0 diferencias. Los IPL `paths*.ipl` se
cortan en su sección `path` como el juego; garajes sin nombre se descartan como el juego (2 en `SFe.ipl`). `cars/peds/weap/hier` del
IDE y `2dfx` quedan como filas crudas. **Rotación:** `RotationFile` es el cuaternión inverso; `RotationGame` = conjugado (derivado de
`LoadObjectInstance`; falta verlo sobre el mapa en la 02e). No hay `IGameFiles` del mount todavía (lo escribe la 02e).

## Shader del mundo (tarea 02f)

Hecho el 2026-12-12 (`docs/shaders.md`, `docs/borealis.md`). `Assets/shaders/gtasa_world.shader` (módulo autónomo de
Borealis, 5 combos de píxel podados, vértice sin combos ni globales): port del pipeline de edificios de PC (prelight
día/noche con `GtaDNBalance`, `Amb` × `surfProps.ambient` si hay `rpGEOMETRYLIGHT`, color del material, negro sin
prelight ni luz) y alfa del juego (mezcla + recorte en 140 / 100 DrawLast / 0 NoZBufferWrite, dos caras con
DisableBackfaceCulling). `Code/Materials/`: `ModelMaterials` (reemplaza al provisional de la 02b, movido de `Models/`),
`WorldShader` (compila en el hilo principal; los modelos lo esperan en `DffModelLoader.LoadAsync`), `GtaWorldLighting`
(API de globales para la 02g), `IdeModelInfo` (flags y TXD del IDE al montar, 14 823 modelos, API mínima que la 02e
puede reemplazar). Fuente incrustada: `_scripts/embed_mount_shaders.py` (correrlo tras cada cambio del `.shader`).
Compila en el cliente en ~34 s. Probado en el editor: edificio, reja, árboles, Ammu-Nation de día y de noche; paso
`shader` de la prueba de humo. APROXIMACIONES: luces de s&box sobre el albedo con escalas (`GtaPrelitLightScale` 0,
`GtaObjectLightScale` 1, decidido con el usuario); `CutoutInsteadOfBlend` (02k); referencia de interiores sin portar.

## Hora, clima y cielo (tarea 02g)

Hecho el 2026-12-12 (`docs/cielo_clima.md`, `docs/formatos.md` § timecyc.dat). Lector `Formats/Data/TimeCyc.cs`
(igual al `sscanf` de la CRT en las 184 filas, `_scripts/timecyc_validate.py`). Port de `CClock`, `CWeather`,
`CColourSet`, `CTimeCycle` (cajas `tcyc` incluidas) y del cielo (`CClouds`, coronas del sol, `LightsMult`) en
`src/GtaSaFormats/Formats/Weather/` (fuera de las carpetas de la tarea: va en la biblioteca para simularlo sin editor,
`GtaSaTool timecyc-sim`). Mount: `Code/Weather/` (`GtaWeatherData` lee timecyc y cajas al montar, `SkyShader`,
componente `GtaTimeOfDay`) y `Assets/shaders/gtasa_sky.shader`. El componente pone balance día/noche y ambiente del
shader del mundo (02f), luz direccional fija del juego, `AmbientLight`, niebla lineal (horizonte, `FogStart`→`FarClip`),
ZFar de la cámara, cielo propio en un `SkyBox2D` y Tonemapping lineal sin autoexposición. Hora, minuto, reloj detenido,
velocidad y clima son `ClientEditable` y van del host a los clientes. API para la 02e: `GtaTimeOfDay.Current`,
`FarClipMeters`, `LodDistMult`. APROXIMACIONES: `DirectionalMult` 1,0 (no está en el timecyc de PC), relámpagos y
parpadeo de estrellas a 25 Hz fijos, desvanecido de coronas en float, tamaño de sprites = FOV 70 en 4:3, degradado sin
bordes de los planos, niebla mezclada en lineal, `AmbientLight` para lo que no es del juego.

## Agua (tarea 02h)

Hecho el 2026-12-13 (`docs/agua.md`, `docs/formatos.md` § water.dat). Lector `Formats/Data/WaterDat.cs`; port de `CWaterLevel` en
`src/GtaSaFormats/Formats/Water/` (`GameWater`: tablas de 1021 vértices / 301 cuadriláteros / 6 triángulos como el juego, bloques de
500 m, nivel con y sin olas y normal; `WaterGeometry`: agua plana + malla con olas de 2 m en ±48 m, desplazamiento de texturas).
Mount: `Code/Water/` (`GtaWaterData` al montar, `WaterShader`, componente `GtaWater` en la escena de San Andreas) y
`Assets/shaders/gtasa_water.shader` (dos capas de `waterclear256` de `particle.txd`, color y alfa del timecyc 02g, niebla de 02g).
API: `GtaWater.TryGetWaterLevel( posSbox, out surfaceZ, out normal )`. Validado: `water_validate.py` (OK) y en el editor en Play
(`_scripts/sbox/agua_capturas.py`: costa de Santa María, mar abierto, embalse, fuera del mundo; 74 FPS con agua / 75 sin ella).
APROXIMACIONES: dos capas en un solo paso del shader, cuadrícula global de 2 m en vez de `BigPolySize`, sin fondo marino, estelas,
reflejo del sol ni niebla bajo el agua, flujo no portado (0 en Steam), reloj propio. Nadar (decidido con el usuario): `GtaWaterVolumes`, un trigger `water`
+ `WaterVolume` por polígono (307) y 4 placas de mar fuera del mundo; el jugador de Sandbox entra en `MoveModeSwim` al caer al mar (probado en Play). Cajas de bbox, sin olas.

## Escena de San Andreas y streaming (tarea 02e)

Paso 1 hecho el 2026-12-12 y paso 2 el 2026-12-13 (`docs/mapa.md`). `Code/World/`: `SanAndreasScene` (`SceneLoader`,
título "San Andreas", miniatura `loadscs/loadsc1`), `GtaWorldStreamer` (componente "Mundo"), `GtaMap` (`MapData` del mount
por `MountGameFiles : IGameFiles`, leído al cargar la escena, ~0,5 s). Biblioteca `Formats/World/` (fuera de las carpetas de
la tarea, como la 02g: se mide sin editor): `WorldRules` (área 0/13, rotación de `LoadObjectInstance`, invisibles con
dist < 2, `tobj` por hora), `SpawnChoice`, `WorldLayout` (lo que dejan `LoadScene` + `LinkLods` + `CEntity::Add`: enlaces de
LOD, edificios grandes, sectores de 50 m y listas de LOD de 200 m), `WorldScanner` (`CRenderer::ScanWorld`,
`SetupEntityVisibility`/`SetupMapEntityVisibility`/`SetupBigBuildingVisibility`, `ProcessLodRenderLists`,
`CStreaming::AddModelsToRequestList`/`AddLodsToRequestList`/`LoadScene`) y `StreamingMemory` (LRU de 50 MB,
`CStreaming::Init2` pisa los 13 500 kB de `stream.ini`). La zona provisional del paso 1 (`ProvisionalZone`,
`GtaProvisionalZone`) se borró.

El streamer sigue a `Scene.Camera` con el far clip y `LodDistMult` de `GtaTimeOfDay`, carga en `OnLoad` lo que pide
`LoadScene` en el spawn (colisión antes de soltar al jugador), y después un modelo a la vez (`Model.LoadAsync`, 6 ms de
hilo principal) y crea/destruye un `GameObject` por instancia (3 ms por cuadro). Medido en Play (editor 26.12.11, Grove →
Downtown, 985 m, `_scripts/sbox/mundo_recorrido.py`): 13,3 ms de mediana y p95 a pie, GPU 1,5 ms, ~2000 objetos y ~2000
llamadas de dibujo, escaneo 0,85 ms, 0 huecos, jugador siempre en el suelo, ~1650 modelos en 49 MB; picos aislados de ~45
ms. En el cliente (`sbox-cli --game`, abierto desde el menú) igual: 13,3 ms, GPU 3 ms, 0 huecos; abrir/cancelar/remontar
sin errores. Con eso **un renderer por instancia** (como el juego), sin agrupar por celda. El streamer sigue al punto de
aparición hasta que la cámara llega a 100 m de él (o 20 s): la de Sandbox tarda ~2,6 s en ponerse sobre el jugador en el
cliente, y seguirla antes tiraba lo cargado (y la colisión) justo antes de soltar al jugador.

APIs mínimas en archivos de otras tareas: `ColFile.ReadBounds`/`ColBounds` y `ColIndex.Bounds` (02c: caja del COL leída
con el encabezado, 72 B), `GtaTimeOfDay.HasColours` y `FindFarClipForCoors` (02g: far clip antes del primer cuadro, como
el juego antes de `LoadScene`), `GtaMap.ImgEntrySize` (tamaño del DFF/TXD para la memoria), `GtaSpaceSbox.ToSbox(GtaQuat)`
y `HeadingToSbox` (02b).

APROXIMACIONES: spawn en Grove Street (salida de la ENEX `CARLS` + 3 m, elección de diseño); círculo en vez de frustum; sin
fundido (en la banda se ve el LOD; sin LOD se dibuja hasta el final); `tobj` fuera de hora sin dibujar; sin túneles ni
oclusores; invisibles pedidos dentro de 80 m por su colisión y sin `object.dat`; todos los IPL binarios cargados; FOV del
juego = horizontal 4:3 sacado del vertical de s&box; `acos(w)` recortado.

## Rendimiento, LOD sin huecos y distancia de dibujo (tarea 02k)

Hecho el 2026-12-13 (`docs/mapa.md` § "Tarea 02k"). Distancia de dibujo = **el máximo del menú del juego** (corrección del
usuario: no más allá): `GtaWorldStreamer.MenuDrawDistance` 1,8 por defecto (el deslizador va de 0,925 a 1,8 y solo escala
`m_fLODDistMultiplier`; niebla, far clip y los 50 MB de memoria quedan como el juego). Cabe en 50 MB (~1600 modelos, 49 MB).
LOD sin huecos: `WorldScanner.Scan( …, instanceReady )` separa modelo cargado de objeto listo (un LOD espera al objeto de su
detalle y al revés) y `HideDelayFrames` 2; `LodWaitsForObject` apagado vuelve a lo de antes. Picos: el DFF, su COL, los vértices
y las texturas se leen y decodifican en un hilo de trabajo (máx. 4–9 ms de hilo principal por modelo, antes 47), hasta 4
modelos en vuelo, destrucción con presupuesto. Medido en editor y **cliente** a 7 y 30 m/s: 0 huecos, mediana 13,3 ms, p99
14–30 ms; quedan 1–7 cuadros de 34–52 ms por tramo de 200 m, casi todos con una recolección gen0 del motor.

APIs mínimas en archivos de otras tareas: `DffModelLoader` (02b) partido en `Geometry` (cualquier hilo) y `Finish` (principal)
con `LoadAsync` en un hilo de trabajo, y medidas `MainThreadMsMax`/`MainThreadOver8Ms`/`BuiltCount`/`ResetStats`;
`TxdTextureLoader.PrepareAhead` y texturas preparadas (02a); `TxdIndex.TryGetLocation` (02a). Herramientas:
`world-stream --menu/--crear/--sin-regla`, `mundo_recorrido.py --menu/--antes/--hasta/--crear-ms/--cliente/--nombre`,
`lod_hueco_capturas.py`. APROXIMACIONES: el detalle sigue mientras su LOD no está listo (el juego dejaría el hueco); retardo
de 2 cuadros en vez del cruce con alfa.

## Luces 2DFX y coronas (tarea 02i)

Detalle en [docs/luces_2dfx.md](docs/luces_2dfx.md). `Light2dLogic` (cuándo prende cada luz 2DFX: horario, destellos, parpadeos) y
`CoronaPool` (64 coronas, desvanecido, línea de vista) en `Formats/World/Lights2d.cs`; en el mount `ModelLights` (luces por modelo,
las llena `DffModelLoader.Build`) y `GtaCoronas` (componente de la escena de San Andreas: 64 `SpriteRenderer` aditivos con
`coronastar`). Censo: 2 139 luces en 297 modelos de objeto (todas `coronastar`), 1 555 con luz puntual. Probado en Play
(`_scripts/sbox/luces_capturas.py`, capturas en `extracted/capturas/02i/`): a las 23 h salen coronas en Grove Street, el centro de LS
y el Strip; a las 12 h ninguna; 0,3–0,5 ms por cuadro, 0 coronas sin hueco. `tobj` ya lo hacía la 02e. Luces puntuales de s&box
hechas pero apagadas (`GtaCoronas.PointLights`). **Sin portar:** partículas 2DFX (`effects.fxp`), sombras estáticas de luz,
semáforos y cruces de tren, reflejos en calle mojada, flares de faros.

## Interiores y entradas (tarea 02j)

Hecho el 2026-12-13, detalle en [docs/interiores.md](docs/interiores.md). Port de `CEntryExit`/`CEntryExitManager` en
`Formats/World/EntryExits.cs` (376 `enex`, pares enlazados, rectángulo girado, horarios) y del cambio de área: `GtaWorldStreamer.SwitchAreaAsync`
arma un `WorldLayout` por área (solo sus instancias y las del 13), carga lo de `LoadScene` con el mundo anterior en pie y cambia los objetos de un
golpe. `GtaInteriors` (componente de la escena de San Andreas): marcadores (estrella amarilla), cruzar al pisar la entrada con fundido a negro,
teletransporte con `FindValidTeleportPoint` y rumbo, `StartExtraColour(cielo − 1)` (métodos nuevos en `GameTimeCycle`), sin agua dentro
(`GtaWater`). Consola: `gtasa_enex [NOMBRE]`. Probado en Play (`_scripts/sbox/interiores_capturas.py`): CARLS, AMMUN1, FDBURG, POLICE1, BAR1
y entrada por pisar, ida y vuelta, siempre en el suelo del destino, 0,4–0,7 s por cambio. APROXIMACIONES: no camina a la puerta, sin vehículos
ni peatones de interior ni nombre de zona, casas de robo abiertas, marcador 2D, alpha ref de interiores sin portar.

## Vegetación procedural (tarea 02l) — HECHA

Detalle en `docs/vegetacion.md`. Biblioteca `Formats/Plants/` (`GtaSaTool plants-census`; 42 superficies de plants.dat = las 42 con ProcPlant). Mount: `Code/World/Plants/` (`GtaPlants` en la escena), `ModelMaterials.ForPlants`. Hierba y objetos procedurales funcionan en Play. APROXIMACIONES: recorte por alfa en vez de mezcla (la variante translúcida no se dibuja con mallas dinámicas) con la luz de superficie levantada hacia 1; 256 triángulos más cercanos; viento a ~6 Hz; sin opciones gráficas (calidad fija Alta). Pendiente: investigar por qué F_TRANSLUCENT no dibuja las mallas dinámicas para mezclar como el juego; matas visibles sobre algunas aceras (triángulos COL de césped bajo el pavimento, a revisar contra el juego).

## Objetos dinámicos y rompibles (tarea 02o)

Hecho el 2026-12-13. Detalle en `docs/objetos.md`; formatos en `docs/formatos.md`. Biblioteca: `Formats/Data/ObjectDat.cs`
(156 entradas, 869 modelos; validado con `_scripts/objectdat_validate.py` contra el `sscanf` de `msvcrt`: 0 distintos),
`Formats/Dff/DffBreakable.cs` (264 geometrías; contra DragonFF con `_scripts/breakable_validate.py`: 0 distintas) y
`Formats/World/DynamicObjects.cs` (reglas portadas de `CPhysical::ApplyCollision`, `CObject::ObjectDamage`/`TryToExplode`/
`Explode`, `CWeapon`, `CWorld::TriggerExplosionSectorList`, `CPopulation::ManageObject` y `BreakObject_c`). Mount:
`Code/World/Objects/` (`GtaDynamicObject` = el `CObject`, quieto con la colisión exacta hasta que se suelta y pasa a `Rigidbody`
con la masa de object.dat y formas convexas del COL; `GtaBreakPieces`; `GtaObjectFx`; `GtaObjectData`). El streamer le pone
`GtaDynamicObject` a cada instancia con datos (`DynamicObjects`, apagable para comparar). Probado en Play por script
(`objetos_capturas.py`): coche contra farola → se parte y los pedazos caen y se acuestan; jugador contra caja → se suelta;
balas contra valla → 29 pedazos; reaparición al alejarse. Local a cada cliente (el mundo del streamer no va por red).

APIs mínimas en archivos de otras tareas: `GtaMap.ReadFile`/`ReadImgEntry` (02e), `GtaWorldLighting.Ambient` (02f),
`GtaSpaceSbox.SpeedToGta`/`DegreesPerStepToSbox` y `GtaSpace.TimeStepSeconds`, y en `GtaWorldStreamer` (02e/02k) la
creación del componente, `Entity.Dynamic` (un objeto destrozado no se vuelve a mostrar) y `DynamicObjects`.
APROXIMACIONES (detalle en `docs/objetos.md`): masa de choque sin brazo de palanca y elasticidad 0; reparto de velocidad 1D
tras soltar/destrozar; explosiones de Sandbox como granada (300 / 9 m); daño cuerpo a cuerpo de Sandbox; fx con prefabs del
motor (sin `effects.fxp`); pedazos sin desvanecido, humo ni chispas; destrozo por caras con más de 128 triángulos se agrupa.
Rendimiento (criterio de la 02k), `mundo_recorrido.py --vel 30` de Grove al centro de LS, misma sesión del editor, con y sin
`--sin-dinamicos`: mediana 13,3–13,4 ms en los dos; p95 13,8–16,3 con dinámicos frente a 15,6–16,4 sin ellos; 0 huecos; 2–4
cuadros de más de 34 ms por tramo en los dos. No baja.

## Referencias (tarea 01)

11 repos clonados el 2026-12-10 en `references/` (`docs/referencias.md`); re3/reVC desde un espejo, con permiso del usuario. gta-reversed pide el exe
"Compact" de 5 189 632 B, que no tenemos; para Ghidra se usa el 1.0 US HOODLUM de 14 383 616 B (01d).

## Ghidra (tarea 01d)

Hecho el 2026-12-10 (`docs/ghidra.md`). `gta_sa.exe` de la copia con mods = **1.0 US HOODLUM** (firmas de
plugin-sdk; md5 `2b5066bd…5677`), copiado a `ghidra/bin/`. Las direcciones de gta-reversed valen tal cual. El
`gta_sa.pdb` no es de Rockstar: 38 084 símbolos públicos de una base de IDA de la comunidad (probablemente de
CrashInfo), sin tipos. Nombres = PDB + gta-reversed (gana gta-reversed). Proyecto `ghidra/project/gtasa.gpr`;
volcado `re/gtasa_decomp/` con 29 778 funciones (19 388 con nombre) + 821 thunks en `index.tsv`. Sin tipos de
clases importados: los campos salen como offsets.

## Herramientas

| Herramienta | Para qué | Cómo regenerar |
|---|---|---|
| `src/GtaSaTool` | Volcar y validar formatos | `dotnet build src/GtaSaTool -c Release` |
| `_scripts/sbox/smoke_test.py` | Prueba de humo: se conecta al editor abierto (`sbox/sbox_project_base`) o abre uno, monta `gtasa` y lista avisos. Pasos en `_scripts/sbox/pasos/*.cs` (textura 02a, modelo 02b, shader 02f, cielo 02g, colisión 02c, zona_mapa 02e: hechos; captura: aún PENDIENTE). Log en `_scripts/sbox/logs/` | `python -I _scripts/sbox/smoke_test.py [--play] [--solo montar] [--lista]` tras cada update de s&box |
| `_scripts/ghidra/gtasa_decomp.py` | Ghidra headless de `gta_sa.exe`: `func <regex>` imprime el decompilado; `disasm`; `export`; `build` | `python -I _scripts/ghidra/gtasa_decomp.py build` (≈6 min; ver `docs/ghidra.md`) |
| `_scripts/dff_validate.py` | Compara `dff-hash` con DragonFF (MD5 por geometría) | `python -I _scripts/dff_validate.py [N]` (tras compilar `GtaSaTool`) |
| `_scripts/col_validate.py` | Compara `col-hash` con DragonFF (MD5 por bloque de cada modelo COL) | `python -I _scripts/col_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/map_validate.py` | Compara `map-hash` (IDE/IPL) con DragonFF: nº y MD5 de instancias y definiciones por archivo | `python -I _scripts/map_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/txd_validate.py` | Compara `txd-hash` con DragonFF (MD5 por mip) | `python -I _scripts/txd_validate.py` (tras compilar `GtaSaTool`) |
| `GtaSaTool render-survey` | Cuenta flags del IDE, prelight, alfa de vértice/material/textura y MatFX de todos los modelos del mapa (02f) | `GtaSaTool render-survey [carpeta] [--ejemplos]` (≈25 s) |
| `_scripts/embed_mount_shaders.py` | Incrusta `Assets/shaders/*.shader` en `Code/Materials/Generated/ShaderSources.cs` para el cliente | `python -I _scripts/embed_mount_shaders.py` tras cada cambio de un `.shader` |
| `_scripts/timecyc_validate.py` | Compara `timecyc-dump --tsv` con el `sscanf` real de `msvcrt` (52 valores y campos leídos por fila) | `python -I _scripts/timecyc_validate.py [--archivo timecycp.dat]` (tras compilar `GtaSaTool`) |
| `GtaSaTool timecyc-sim` | Simula un día con el port (reloj, clima, timecyc, cielo) en una posición | `GtaSaTool timecyc-sim [carpeta] [--clima N] [--pos x,y,z] [--cada minutos]` |
| `_scripts/sbox/cielo_capturas.py` | Capturas de la 02g en Play (escena de prueba, horas y climas) en `extracted/capturas/02g/` | `python -I _scripts/sbox/cielo_capturas.py [--solo caso]` |
| `GtaSaTool world-zone` | Escena de San Andreas sin editor (02e): spawn, instancias alrededor, suelo bajo el spawn con los COL | `GtaSaTool world-zone [carpeta] [--radio m] [--cerca m] [--pos x,y]` |
| `GtaSaTool world-stream` | Simula el streaming y los LOD del juego (02e, 02k) en un recorrido: dibujados, LOD, pedidos, memoria, huecos; con `--crear n` los objetos se crean con presupuesto | `GtaSaTool world-stream [carpeta] [--hasta x,y] [--vel m/s] [--modelos-s n] [--fov] [--farclip] [--hora] [--cada n] [--menu d] [--crear n] [--sin-regla]` |
| `_scripts/sbox/mundo_recorrido.py` | 02e/02k en Play (o en el cliente con `--cliente`): lleva al jugador de Grove Street al centro de LS (u otro destino) y mide cuadro, GPU, objetos, huecos visibles cada cuadro, modelos armados y su hilo principal, suelo; capturas en `extracted/capturas/<nombre>/` | `python -I _scripts/sbox/mundo_recorrido.py [--vel m/s] [--tramo m] [--menu d] [--antes] [--hasta x,y] [--crear-ms x] [--cliente] [--nombre x]` |
| `_scripts/sbox/lod_hueco_capturas.py` | 02k en Play: con la creación de objetos congelada, cuenta huecos LOD ↔ detalle y captura el mismo punto antes y después de la regla; en `extracted/capturas/02k_hueco/` | `python -I _scripts/sbox/lod_hueco_capturas.py` |
| `_scripts/sbox/mapa_capturas.py` | 02e en Play: cambia a la escena como el menú, comprueba que el jugador de Sandbox quedó en el suelo, capturas en `extracted/capturas/02e/` | `python -I _scripts/sbox/mapa_capturas.py [--solo caso] [--hora H]` |
| `GtaSaTool water-dump` | Lee `water.dat`/`water1.dat`, arma `GameWater`, compara conteos con los arreglos del juego, niveles/olas en puntos y malla del cuadro (02h) | `GtaSaTool water-dump [carpeta] [--archivo water1.dat] [--pos x,y] [--hora-ms n] [--tsv extracted/..]` |
| `_scripts/water_validate.py` | Compara `water-dump --tsv` con una lectura independiente de `water.dat` (polígonos, vértices únicos, flags, olas, orden, cobertura) | `python -I _scripts/water_validate.py` (tras compilar `GtaSaTool` y volcar el tsv) |
| `_scripts/sbox/agua_capturas.py` | 02h en Play: cámara sobre el agua en varios puntos, capturas en `extracted/capturas/02h/` y medida de FPS con/sin agua | `python -I _scripts/sbox/agua_capturas.py [--solo caso\|rendimiento] [--hora H] [--clima N]` |
| `GtaSaTool fx2d-census` | Recorre todos los DFF: luces 2DFX por destello, banderas y textura, y cuántas prenden a una hora con `Light2dLogic` (02i) | `GtaSaTool fx2d-census [carpeta] [--hora h] [--tsv extracted/..]` |
| `_scripts/sbox/luces_capturas.py` | 02i en Play: cámara de noche en Grove Street, centro de LS y el Strip, capturas en `extracted/capturas/02i/` y conteo de coronas | `python -I _scripts/sbox/luces_capturas.py [--solo caso] [--hora H] [--brillo f]` |
| `GtaSaTool enex-census` | Entradas/salidas de los IPL (02j): banderas, pares, destinos sin objetos, áreas con instancias y costo del `WorldLayout` de un interior | `GtaSaTool enex-census [carpeta] [--lista]` |
| `_scripts/sbox/interiores_capturas.py` | 02j en Play: entra y sale por varias entradas con el jugador de Sandbox y por pisar la puerta; capturas en `extracted/capturas/02j/` | `python -I _scripts/sbox/interiores_capturas.py [--solo caso\|pisar] [--hora H]` |
| `GtaSaTool objects` | object.dat (02o): entradas, modelos por efecto, instancias dinámicas del mapa y cuántas con Breakable | `GtaSaTool objects [carpeta] [--modelo m] [--pos x,y --radio m] [--tsv extracted/..]` |
| `_scripts/objectdat_validate.py` / `breakable_validate.py` | Comparan `objects --tsv` con el `sscanf` de `msvcrt` y `breakable-hash` con DragonFF (02o) | `python -I _scripts/objectdat_validate.py`, `python -I _scripts/breakable_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/sbox/objetos_capturas.py` | 02o en Play: choques, empuje del jugador, balas, explosión, pedazos y reaparición en Grove Street; capturas en `extracted/capturas/02o_objetos/` | `python -I _scripts/sbox/objetos_capturas.py` |
| `_scripts/link_formats.bat` | Junction `Code/Formats` → `src/GtaSaFormats/Formats` | ejecutarlo una vez |

## Dudas abiertas / pendientes

1. ~~¿El `gta_sa.exe` de 14 MB es 1.0 US y coinciden las direcciones de gta-reversed?~~ Sí: 1.0 US HOODLUM, las
   direcciones coinciden (01d, `docs/ghidra.md`).
1b. Ghidra: importar los tipos de gta-reversed/plugin-sdk (clases con offsets) para que los campos no salgan como
   `this + 0x128`. Pendiente si hace falta al portar.
2. ¿Qué cambió la versión de Steam actual en `gta3.img` respecto a 1.0 (modelos, IPL binarios)? Los listados de Steam y de la copia con mods son idénticos (01c); falta un `gta3.img` 1.0 real o comparar contenidos.
3. ¿Formato de `audio/sfx` y `audio/streams` en la versión de Steam (OGG en streams)? Verificar.
4. (02b) Modelos que no son de objeto (vehículos, peds, objetos `anim` del IDE) son clumps con jerarquía: hoy el mount
   arma solo el atómico de objeto. Pendiente para sus fases (y la 02e para los `anim` del mapa). Los modelos `_dam`
   (206 DFF) no se registran todavía: `DffModelLoader.Build( …, damaged: true )` existe para quien los necesite.
5. (02b → 02f) ~~Prelight día/noche, caras traseras, alfa~~ hechos en la 02f. Faltan: reflexión/MatFX envmap y
   reflexión SA (propuesta en `tareas/README.md`), UV anim, 2º juego UV, y el orden de los DrawLast (el juego los ordena
   por distancia).
5b. ~~(02f) Cuánto sol de s&box sobre el prelight~~: decidido 0 con prelight, 1 sin prelight (2026-12-12).
5c. (02f → 02e/02g/02j) La 02e pide la variante de desvanecido con `ModelMaterials.Get( …, fading: true )` (aditivo del IDE);
   ~~la 02g pone `GtaDNBalance`, `GtaAmbient` y `GtaAmbientObj`~~ (hecho, `GtaTimeOfDay`); la 02j, referencia 0
   en interiores. `IdeModelInfo` duplica la lectura de IDE que hará `MapData` (02e): reemplazarlo entonces.
6. (02c) Colisión de vehículos: 214 DFF la traen incrustada (extensión `col` del clump) y `vehicles.col` solo tiene el
   `airtrain`; el mount aún no la lee (fase de vehículos). Peds y armas, igual (`weapons.col`).
7. (02c) ~~Falta probar a pie con el controlador de jugador de Sandbox~~: en Play (02e) el jugador de Sandbox aparece y queda
   apoyado en la colisión del COL (z 12,52 m en Grove Street). Falta caminar (lo prueba el usuario). La 02e (paso 2) debe
   decidir el COL por zona/IPL (`ColStore`) además de por nombre. Tras recompilar el mount,
   el editor conserva los cargadores viejos (`LECCIONES_NFSC.md` §1.6): reiniciar para que `mount://…vmdl` lleve colisión.
8. (02c → 02n) `SurfaceMap.Sbox()` está vacío: la 02n lo llena con las 179 superficies (`SurfaceTable.Names`).
9. (02d → 02e) ~~`IGameFiles` para el mount~~ (`MountGameFiles`, 02e) y ~~la rotación~~: verificada sobre el mapa en Grove Street
   (capturas aéreas de `mapa_capturas.py`: casas, calles y autopista alineadas). Ojo: el juego **no** usa siempre el conjugado;
   con |x|,|y| ≤ 0,05 aplana a solo rumbo (`WorldRules.EntityRotation`). 5 IPL del IMG no cuelgan de ningún texto (`crack`,
   `carter`, `barriers1/2`, `truthsfarm`): decidir si Sandbox los quiere (los carga el script de misiones; paso 2 de la 02e).
10. (02d) `occl`, `cull`, `auzo`, `tcyc`, `enex`, `grge` y `cars` se leen y cuentan, pero ningún sistema los usa aún (cada uno es de su fase).
11. (02g) Sin portar: túneles y bajo el agua (`InTunnelness`/`UnderWaterness`, cull zones: dependen de 02e/02h), colores
   extra de interiores (02j), nubes volumétricas y de abajo, destellos de lente, partículas de lluvia/arena y calima,
   trueno. `DirectionalMult` del timecyc de PC no existe: se usa 1,0 (APROXIMACIÓN).
12. (02g → 02e) ~~El streamer debe leer `FarClipMeters` y `LodDistMult`~~: los lee (2026-12-13).
13. (02e) Paso 2 hecho (streamer, LOD ↔ detalle, memoria). Falta: ~~objetos de `object.dat`~~ (02o), cruce
   de tren, vidrios (`CGlass`), IPL que quita/pone el script, fundido de LOD (necesita alfa por instancia en el shader del
   mundo, 02f), túneles y oclusores (`CCullZones`, `occl`), IPL binarios por zonas (`CIplStore`). ~~Picos de ~45 ms al armar
   un modelo grande en el hilo principal~~: el DFF y sus texturas se leen en un hilo de trabajo (02k).
14. (02e) Avisos vistos al cargar Grove Street: `nitelites_lae2: texturas no encontradas: nitwin01_LA_m` (un `tobj` de luces
   nocturnas; revisar el TXD que le toca, 02a/02f). Y el paso `modelo` de la prueba de humo pasa los 600 s de
   `--request-timeout` de `sbox-cli` con el editor en frío (2026-12-12): correrlo solo con el editor ya caliente o subir el límite.
15. (02e) ~~El cliente se cerraba o se trababa al abrir "San Andreas"~~ (crashes 6120eb6f, 6d376f70, aa4dcbfc y otros,
   2026-12-12/13; todos `ObjectDisposedException` sin capturar). Causa: los shaders del mundo y del cielo se compilaban en
   `Mount()`, que corre en el menú; al abrir/cancelar una partida `GameInstance.Shutdown` llama a `GameShaders.Shutdown`
   (cancela y **libera** el token de las compilaciones en curso y borra `.source2/shadercache/compiled`): la compilación
   quedaba colgada (carga trabada en 96–98 %) o reventaba al cancelar, y un fallo quedaba guardado como "sin shader".
   Arreglo (`Code/Materials/MountShader.cs`, toca 02f/02g): compilar al pedirlo la escena, token propio cancelado al
   destruirse el mundo, reintento si lo interrumpe el apagado. Además la miniatura ahora es una textura propia
   (`SceneLoader.Shutdown` la destruye). Probado en el **cliente** con `sbox-cli --game facepunch.sandbox` (menú →
   remontar → abrir desde el menú, cancelar a 2/3/6 s con la compilación en curso, remontar ×3): sin crashes, shader del
   mundo en los modelos. **Confirmado por el usuario en el cliente (2026-12-13).**
16. (02h) Volumen de agua hecho (nada con `MoveModeSwim`; falta que el usuario lo pruebe: salir del agua, entrar desde la orilla, barcos/vehículos
   que flotan no están). `WaterVolume` es obsoleto en Sandbox (`WaterBody` dibuja su propia agua): si lo quitan, adaptar `GtaWaterVolumes`. Sin portar: fondo marino (`seabd32`) en los bordes del mundo, estelas/espuma, niebla y color
   bajo el agua (`UnderWaterness`, 02g), reflejo del sol, flujo, `BigPolySize`. Falta comparar colores y olas con el juego original
   (lo hace el usuario). Visto en las capturas, no es del agua: el terreno lejano sale en azul saturado (niebla del shader del mundo,
   02f/02g) frente a un cielo gris azulado en el horizonte; revisar la mezcla de niebla con el cielo.
17. (02i) Falta que el usuario compare las coronas con el juego de noche (tamaño, brillo, qué tan pronto aparecen al girar) y decida
   si prender las luces puntuales de s&box (`GtaCoronas.PointLights`, apagadas: el prelight nocturno ya trae la luz horneada y se
   doblaría). Pendiente: partículas 2DFX (`effects.fxp`; 64 en el mapa), sombras estáticas de luz, semáforos (`CTrafficLights`),
   `bChangeBrightnessImmediately` al girar la cámara, y el frustum real del juego en vez del filtro de `InView`.
18. (02j) Falta que el usuario pruebe a pie: pisar puertas (casa de CJ, tiendas, comisaría), orientación de llegada, luz del interior frente al juego
   y la salida por la puerta correcta en interiores compartidos. Pendiente: caminar a la puerta y abrirla (`CTaskComplexGotoDoorAndOpen`),
   vehículos por las entradas con bandera, peatones de interior (`NumPeds`), nombre de la zona, 2DFX `enex` de los DFF, referencia del alpha
   test en interiores (techos de Ammu-Nation con textura salpicada, comparar) y que el sol de s&box no entre a los interiores.
19. (02k) Falta la prueba del usuario: cruzar el mapa a pie y volando rápido mirando la transición LOD → detalle (ya no debería
   quedar el hueco), y comparar con GTA SA con el deslizador de distancia al máximo. Si la niebla todavía se siente más cerca
   que en el juego con la distancia al máximo, es de la niebla (02f/02g: el juego no la cambia con el deslizador; ver también
   el punto 16). Quedan cuadros de 34–52 ms sueltos con recolecciones gen0 del motor; uno de 28 ms de hilo principal al armar
   `airpurt2_las` (no medido por fase). En el cliente, al abrir el mapa se vio una vez `InvalidOperationException: This command
   list isn't recording` y un `NullReferenceException` en `EngineLoop.OnClientOutput` (del motor, antes de cargar el mundo).
20. (02o) Falta la prueba del usuario en Grove Street y el centro de LS: chocar farolas, hidrantes, vallas y cajas con un
   vehículo de Sandbox, empujar bolsas y cajas a pie, disparar y explotar al lado, y comparar con GTA SA (qué se rompe, qué se
   suelta, cuánto vuela, pedazos). Dudas: si los vehículos de Sandbox se reconocen como vehículo (por el nombre del tipo de
   componente) y si la masa de su cuerpo da intensidades como las del juego; los fx son prefabs del motor (comparar a ojo).
   Sin portar: `CGlass`, puertas, colgantes, bolas de pool, farola caída que deja pasar, `effects.fxp` (propuesta en
   `tareas/README.md`). La red: objetos locales a cada cliente (en multijugador cada uno ve su propia física).
