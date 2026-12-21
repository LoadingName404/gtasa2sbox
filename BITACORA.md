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

## Fusión con la rama `renderware` de Facepunch (03a, 03b)

Detalle en `docs/fusion_renderware.md`. 03a: fork clonado en `C:\Users\wilia\proyectos\sbox-mounts`, rama `renderware-gtasa`,
compila y carga SA en el editor. 03b (2026-12-14): `src/ForkHarness` compila sus lectores **enlazados desde el clon** (no se
copian) con las DLL de s&box y los corre al lado de `GtaSaFormats` sobre toda la instalación: IMG, TXD (32 869 texturas),
DFF (15 347), COL (10 161 modelos), IPL (50 769 instancias) y `water.dat` dan **igual**. Difieren `DYN_SALE_POST` (regla
`LoadObject` con distancia < 4) y la fila mal formada del timecyc (línea 320): gana la regla del juego, la nuestra. Su mount
oculta 111 instancias de SA (LOD por nombre) y carga 5 IPL de script. Decidido: se quedan sus lectores ampliados con lo nuestro; SA
con nuestro streaming (un objeto por instancia), III/VC con sus celdas; `Units.Scale = 40`; 10 PRs (03c–03f). Su mundo horneado:
~68 s de carga, 562 celdas + 15 514 props + 7 477 luces; **no se puede recargar en la misma sesión** (la escena queda
referenciada y se agotan las texturas del motor: Play se cae). Falta su tiempo de cuadro (`fork_recorrido.py`, 03d).

03c (2026-12-14): sus lectores ampliados con los nuestros (PR 1: plugins de RW; PR 2: datos de GTA), en el clon y sin commit
(detalle y cifras en `docs/fusion_renderware.md` § 03c). `ForkHarness all` da 0 diferencias y los 8 `_scripts/*_validate.py`
pasan con `--tool fork`. Ahora el fork lee el LOD de SA solo por enlace, sin los 5 IPL de script, y `DYN_SALE_POST` y la línea 320
del timecyc ya coinciden. El arnés encontró 3 errores del fork (atómicos sin extensiones, relleno en los nombres, flags de COLL).

03d (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03d). PR 3: la escena no queda viva (comprobado con `WeakReference`); lo que fallaba es la **recarga**: `SceneLoader` reconstruye la escena guardada buscando los recursos por nombre y los modelos de celda ya no existían (562/562 celdas sin modelo ni colisión). Arreglo: el `WorldLoader` guarda lo que la escena referencia (`Keep`) hasta `OnSceneUnloaded`, y los materiales variantes son del mount, no estáticos. PR 4: SA con el streaming del juego en el fork (`GTA/Game/Streaming/` sin motor + `WorldStreamer`), un `SpawnPoint` en Grove Street, modelos leídos y decodificados en otro hilo y colisión de un lado con superficie por triángulo. `ForkHarness world-stream` = `GtaSaTool world-stream`. En el editor: escena en 1,9 s (horneado ~68 s), Grove → Downtown con mediana 13,3 ms, GPU 2,5 ms y **0 huecos**.

03e (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03e). PR 5: hora, clima y cielo de SA en el fork (`GTA/Game/Weather/` sin motor + componente `TimeOfDay`, con hora y clima editables desde el inspector y sincronizados) y el pipeline de edificios de la 02f como combo `F_GTA_BUILDING` de su `renderware.shader` (prelight día/noche, `Amb`, color del material, alfa del juego: 140/100/0, profundidad al mezclar, dos caras por flag), más `F_GTA_SKY` en `renderware_sky.shader`. III/VC siguen con su ambiente fijo. API mínima en archivos de la 03c/03d: `Material.cs` (`SurfaceAmbient/Specular/Diffuse`), `DffFile.GetStaticParts( …, splitByShading )`, `ModelLoader` (flags de edificio), `GTAMount.Data` (`TimeCycleBoxes`). En el editor: 1476 materiales de edificio, far clip 800/400 (LA día/noche) y 1000 (Vegas), sin errores de shader; capturas de Grove, Downtown y el Strip a las 12:00, 19:30 y 0:00 en `extracted/capturas/03e_fork/` (`_scripts/sbox/hora_clima_capturas.py`).

03f, PR 6 (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03f). Agua de SA en el fork: `GTA/Game/Water/` sin motor (`WaterLevel` = `CWaterLevel`: bloques, `GetWaterLevel`, olas; `WaterGeometry`; `WaterTextureShift`) + componente `WaterSurface` (malla plana y malla de olas de 2 m siguiendo a la cámara, color y alfa del timecyc vía `TimeOfDay`) + `WaterVolumes` (nado) + rama `F_GTA_WATER` de `renderware_water.shader`; `WorldLoader.BuildWater` la usa en SA y deja la malla de antes en III/VC. `ForkHarness water` compara el port con el nuestro (0 diferencias: 399 675 puntos de nivel, 11 cámaras de geometría, 4 000 pasos de textura) y `water_validate.py --tool fork` da TODO OK. En el editor: compila, el jugador nada (`MoveModeSwim`), 75 FPS con y sin agua; capturas en `extracted/capturas/03f_agua_fork/`.
03f, PR 7 (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03f, PR 7). Luces 2DFX y coronas de SA en el fork: `GTA/Game/Effects/Lights2d.cs` sin motor (`Light2dLogic`, `CoronaPool`, 64 coronas) y `Resource/World/Effects/Coronas.cs` + `ModelLights.cs` (se llena en `ModelLoader`); `WorldStreamer.ForEachDrawn` (API mínima) y una línea en `WorldLoader`. `SpawnLight` de III/VC no cambia: su destello no coincide 1 a 1 con el de SA (hora fija, sin fundido ni tipos 10 a 13). `ForkHarness fx2d` (0 diferencias en 51 336 evaluaciones y 3 000 cuadros de pool) y `fx2d-census` (igual que `GtaSaTool`). En el editor: 6 cámaras de noche, ~0,4 ms por cuadro, sin cambio de FPS.
03f, PR 8 (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03f, PR 8). Interiores y entradas de SA en el fork: `GTA/Game/Interiors/EntryExits.cs` sin motor (`EntryExit`, `EntryExitTable`, de las `EntryExitPlacement` de la 03c) y `Resource/World/Interiors/Interiors.cs` (marcadores, cruce al pisar, fundido, `SwitchAreaAsync`, color extra del cielo, agua oculta dentro = pendiente del PR 6) con una línea en `WorldLoader`; no se tocó `WorldStreamer` ni `GTAMount`. `ForkHarness enex` (0 diferencias: 376 entradas, 16 168 puntos de `IsInArea`, 2 000 usos) y `enex-census` (igual que `GtaSaTool`). En el editor: casa de CJ, Ammu-Nation, Burger Shot, comisaría y bar, entrar y salir, y pisar la entrada; 0,4 a 0,6 s por cruce.

03f, PR 9 (2026-12-14, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03f, PR 9). Vegetación procedural de SA en el fork: `GTA/Game/Plants/PlantScatter.cs` y `PlantField.cs` sin motor (`MsvcRand`, `CPlantLocTri::Add`, `DrawTriPlants`, viento, `ProcSurfaceInfo_c::AddObjects`), `Resource/World/Plants/Plants.cs` (hilo de armado, 8 mallas dinámicas, viento, objetos procedurales con colisión) y `PlantsResources.cs` (datos, modelos de hierba, materiales), una línea en `WorldLoader`, la propiedad `WorldStreamer.Map`, el montaje de `plant1.txd` y los `grass*.dff` en `GTAMount.Data.cs` y `F_GTA_CUTOUT` en `renderware.shader` (la variante mezclada de edificios se dibujaba en la capa opaca sobre el fondo azul y tapaba el suelo). `ForkHarness plants-port` (0 diferencias: 721 triángulos, 8 232 plantas, 189 objetos, viento y `rand()` de MSVC) y `plants-census` (igual que `GtaSaTool`). En el editor: mismas cifras que la 02l (592 plantas en Grove, 144 en la pradera de Flint, objetos en el desierto).

03f, PR 10 (2026-12-17, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03f, PR 10). Objetos dinámicos y rompibles de SA en el fork: `GTA/Game/Objects/DynamicObjects.cs` sin motor (`DynamicObjectRules`, `DynamicObjectState` = `CObject::ObjectDamage`/choques/balas/explosiones, `BreakPieceBuilder` = `BreakObject_c::Init`) y `Resource/World/Objects/` (`DynamicObject` = el `CObject` con `Rigidbody` al soltarse, `BreakPieces`, `ObjectKits` [la tarea decía `ObjectInfo.cs`, que ya es la clase de object.dat], `ObjectFx`); el streamer pone el componente a cada instancia con datos en object.dat. `ForkHarness objects-port`: 0 diferencias con gtasa2sbox (869 modelos × 8 combinaciones, 97 328 eventos, 264 Breakable PLG, 127 026 grupos). En el editor (`fork_objetos_capturas.py`): 268 objetos dinámicos en Grove; farola rota por un choque, hidrante suelto, empuje del jugador, balas (29 pedazos), explosión y reaparición como en la 02o. APROXIMACIONES: las de la 02o más pedazos a dos caras con el ambiente por el shader. Cambios mínimos en archivos ajenos: `DffFile` (atómico `_dam`), `ModelLoader.StaticFlags` y `WorldStreamer`.

03h (2026-12-17, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03h y `docs/diagnostico_cliente_fork.md`). Hojas, rejas, cables y niebla en el cliente: lo que mezcla usa `F_TRANSLUCENT` (Borealis no cuenta `F_ALPHA_BLEND` como translúcido y la variante con mezcla no pasaba la prepasada), las plantas `F_ALPHA_TEST` (fuera `F_GTA_CUTOUT`) y `renderware.shader` pasa la posición a `Material::Init` (la niebla y las luces de s&box se evaluaban en la cámara); con `F_ALPHA_TEST`, opacidad 1 tras el recorte (el *alpha to coverage* de s&box recortaba la hierba en la prepasada). Probado por script en cliente y editor; falta la confirmación del usuario (punto 31).

03j (2026-12-17, en el clon y sin commit; detalle en `docs/fusion_renderware.md` § 03j y `docs/borealis.md` § Superficies Slang). Con la build 26.12.17 los shaders VFX legacy del fork no servían (cabecera 9/12, ~5 min cada uno, el mapa no cargaba): `renderware.shader`, `renderware_world.shader` y `renderware_water.shader` son superficies Slang (`import sbox.surface.v1`), `renderware_sky.shader` módulo autónomo; el pipeline de edificios, el alfa del juego, la niebla, el agua de SA y el cielo `F_GTA_SKY` se conservan. El C# usa las features de estado del motor: `F_TRANSLUCENT` (antes `F_ALPHA_BLEND`), `F_RENDER_BACKFACES` (antes `F_GTA_TWO_SIDED` y el `CullMode None` del shader), `F_WRITE_DEPTH 0` (antes `F_GTA_NO_DEPTH_WRITE`). Compilan en 28-45 s los cuatro (`ShaderCompiler.exe -slang -assets`). Dos cuelgues de la 26.12.17 que no eran de los shaders: `Model.Load` síncrono contra el `LoadAsync` de `ModelLoader` (ahora `Load` + `ModelLoader.LoadAsync( mount, path )`, como `Source1.ModelLoader`) y los volúmenes de nado creados al cargar la escena (ahora en el primer `OnUpdate` de `WaterSurface`). `GTAMount.Find` cae en `Sandbox.Mounting.Directory.Get` como los mounts de Facepunch. El mapa carga en el cliente (5,5 s) y en el editor, sin avisos legacy; capturas en `extracted/capturas/03j_*` (`_scripts/sbox/fork_slang_capturas.py`, aislamiento: `fork_slang_aislar.py`).

04a (2026-12-17, en el clon y sin commit; detalle en `docs/mapa.md` § Tarea 04a). Fundido LOD ↔ detalle como en SA: el alfa es del **modelo** (`CBaseModelInfo::m_nAlpha`, 0 al cargar o 255 si lo pide `LoadScene`, +16 por cuadro en `CEntity::PreRender`: 16 pasos = 0,53 s con el limitador de 30); mientras el detalle se funde su LOD sigue opaco debajo, y en el borde de la distancia el detalle se desvanece sobre el LOD (`CalculateFadingAtomicAlpha`). Port en `GTA/Game/Streaming/ModelAlphas.cs` (nuevo) y `WorldScanner` (`Fade`, `PreRender`, `DrawAlpha`); `WorldStreamer.FadeModels` pone el alfa en `ModelRenderer.Tint` y Borealis dibuja tramado lo opaco con `Tint.a < 1` (`D_OPAQUE_FADE`, sin ordenar); `renderware.shader` mete el fundido en `Opacity` y escala lo que mezcla (`min( a, f ) / a`, ref 0). Cliente: duración real 0,50 s de mediana, recorrido a 30 m/s con 0 huecos y 0 semihuecos, cuadro 13,3 ms igual que sin fundido (GPU +0,1 ms). APROXIMACIONES: tramado en vez de mezcla; pasos con reloj de 30 Hz; sin la rama culled. El `ForkHarness.csproj` necesitó `Sandbox.Graphics.dll` (build 26.12.17).

04f (2026-12-20, en el clon y sin commit; detalle en `docs/iluminacion.md`). Iluminación entre el mapa, el jugador y los props. Antes el sol y el ambiente de s&box daban a peds y props `mult` = 1 (de noche brillaban: esfera (233, 224, 130) contra suelo (40, 29, 14)), los objetos del mapa sin prelight no recibían sol (`GtaObjectLightScale` sin fijar, leía 0) y la linterna no tocaba el mapa. Ahora: `TimeOfDay.UpdateEntityLighting` porta `SetupLightingForEntity` (brillo de contacto de la colisión bajo la cámara, `tColLighting`, a razón 0,1; antiluces de `Coronas`) y el sol/ambiente usan `Amb_Obj × mult` y `Illumination × mult`, pasados de gamma a lineal con `TimeOfDay.LinearLight` (igual que el juego en la sombra y a N·L 0,5). `Coronas` prende hasta 8 `PointLight` sin sombra de las farolas cercanas (port de `CPointLights::AddLight`: radio + 15 m, fundido del 25 %, 2DFX fuera de pantalla a menos de 30 m). La variante de edificios salió a `renderware_building.shader` (el compilador no acepta `Shade` con el gancho `Light`): luz del juego en la emisión y, encima, las luces puntuales y focos del motor que no son farolas (`APPROXIMATION` pedida; opción `TimeOfDay.DynamicLightsOnMap`, prendida). Medido (`_scripts/sbox/fork_iluminacion.py`): esfera y ped como el juego en el lado en sombra; la linterna sube el suelo de (39, 28, 14) a (57, 48, 37); el mapa sin luces dinámicas igual que antes (< 1,3 % de píxeles, follaje). Recorrido Grove → Downtown de día y de noche (`fork_recorrido.py --hora`, `--sin-04f`): mismo cuadro (13,3 ms, tope de 75 Hz) y GPU (1,7-1,8 ms) con y sin; sombras del sol +0,7 ms de GPU, apagadas.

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
| `src/ForkHarness` | 03b: compila los lectores del fork desde el clon (enlazados, no copiados) y los compara con `GtaSaFormats` sobre toda la instalación | `dotnet build -c Release src/ForkHarness`; `dotnet src/ForkHarness/bin/Release/net11.0/ForkHarness.dll <img\|txd\|dff\|col\|map\|timecyc\|water\|ifp\|all>` |
| `_scripts/sbox/fork_recorrido.py` | 03b: el recorrido Grove → Downtown con el mundo del fork en el editor con `RenderWare/.sbproj` (carga, memoria, cuadro, GPU) | `python -I _scripts/sbox/fork_recorrido.py [--vel m/s]` con el editor **recién abierto** |
| `_scripts/sbox/fork_agua_capturas.py` | 03f (PR 6): las capturas de agua de 02h con el fork en el editor con `RenderWare/.sbproj` (+ nado y FPS con y sin agua); capturas en `extracted/capturas/03f_agua_fork/` | `python -I _scripts/sbox/fork_agua_capturas.py` |
| `_scripts/sbox/fork_luces_capturas.py` | 03f (PR 7): las capturas de luces de 02i con el fork en el editor con `RenderWare/.sbproj` (+ FPS con y sin coronas) |
| `_scripts/sbox/fork_interiores_capturas.py` | 03f (PR 8): entrar y salir de cinco interiores y pisar una entrada con el fork en el editor con `RenderWare/.sbproj` (área, suelo, agua) |
| `_scripts/sbox/fork_plantas_capturas.py` | 03f (PR 9): hierba y objetos procedurales con el fork en el editor con `RenderWare/.sbproj` (Grove, Flint, desierto; cifras y capturas) |
| `_scripts/sbox/fork_objetos_capturas.py` | 03f (PR 10): objetos dinámicos y rompibles con el fork en Play con `RenderWare/.sbproj` (choque, empuje, balas, explosión, reaparición; capturas en `extracted/capturas/03f_objetos_fork/`) | `python -I _scripts/sbox/fork_objetos_capturas.py` |
| `_scripts/sbox/fork_transparencias.py` | 03h: hojas, rejas y niebla del fork en el cliente (`--game facepunch.sandbox`) o el editor (`--editor`); capturas de cámara y de pantalla (F12), volcado de materiales, `--niebla` (niebla roja de prueba), `--seguidas N` (capturas seguidas para el parpadeo); salida en `extracted/capturas/03h_<nombre>/` | `python -I _scripts/sbox/fork_transparencias.py [--editor] --nombre X` |
| `_scripts/sbox/fork_colision_red.py` | 04d: colisión del mapa entero en el editor del fork (costo de armado, física por cuadro, memoria, suelo y superficie lejos de la cámara, caja lejos y en el mar, jugador bajo el mapa) | `python -I _scripts/sbox/fork_colision_red.py` |
| `ForkHarness col-areas` | 04d: las áreas de `CColStore` con el port del fork (`CollisionStore`): archivos COL, tamaño de sus áreas, qué carga un jugador en nueve puntos del mapa, lo que suma un segundo jugador lejos, un recorrido y el costo de `Update`; salida en `extracted/04d/` | `dotnet src/ForkHarness/bin/Release/net11.0/ForkHarness.dll col-areas [--lista]` |
| `_scripts/sbox/fork_vida_objetos.py` | 04e: vida de los objetos del fork en Play por el camino real de las armas (`BaseCombatWeapon.ShootBullet` con etiquetas `melee` y `bullet`), `Health`/`MaxHealth`, choque y formato de red | `python -I _scripts/sbox/fork_vida_objetos.py` |
| `ForkHarness object-health` | 04e: la escala del daño (golpe × 10, 1000 = 100 de un peatón), `Take` contra cada regla, la réplica entre máquinas y la tabla de golpes hasta el efecto por clase de object.dat | `dotnet src/ForkHarness/bin/Release/net11.0/ForkHarness.dll object-health "<carpeta del juego>" [--tsv]` |
| `_scripts/sbox/png_diff.py` | Compara PNG (Python puro): píxeles distintos entre capturas seguidas | `python -I _scripts/sbox/png_diff.py a.png b.png [--alto 0.55]` |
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
21. (03b) Falta el tiempo de cuadro del mundo **horneado** del fork (03d: hay que medirlo con el editor recién abierto).
   En el fork se adopta su `Units.Scale = 40` en vez de 39,37 (mundo 1,6 % más grande): confirmar con el
   usuario si molesta al comparar con el juego.
22. (03c) Falta que el usuario cargue `map mount://gtasa/maps/sanandreas.scene` en el editor recién abierto y confirme que el mapa se ve
   igual que al final de la 03a, salvo que las 111 instancias que el fork ocultaba por llevar «lod» en el nombre se dibujan otra vez y
   faltan las 166 de los IPL de script.
   Dudas: (a) el vértice `SimpleVertex` del fork lleva ahora `Night` (`TexCoord(4)`) y ningún shader lo lee: no se ha comprobado en el
   editor que un atributo extra sin usar sea inocuo; (b) III y VC no están instalados: solo se probó con datos sintéticos que sus
   rutas no cambiaron; (c) `txd-hash --tool fork` comprueba que los mips del fork sean iguales a los nuestros y usa nuestro
   decodificador para el MD5 (el fork deja la decodificación al motor); (d) el fork no guarda los triángulos del Struct del DFF.
23. (03d) Falta: medir con el editor recién abierto (el mundo horneado del fork para la tabla de la 03b y la recarga ×3 con el
   arreglo del PR 3) y en el cliente (hace falta un junction `mounts\gtasa` al clon del fork: lo crea el usuario); que el usuario
   recorra SA desde el fork a pie y en vehículo y lo compare con gtasa2sbox y el juego. Dudas: (a) en SA ya no hay luces 2DFX ni
   coronas (venían con el horneado; vuelven en la 03f); (b) `ModelLoader` hace los objetos del mapa con la colisión entera como
   malla (cajas y esferas en triángulos, como la 02c) y los vehículos y peds con primitivas: si la 03f hace dinámicos los objetos
   de `object.dat` necesitará primitivas o casco para ellos; (c) III y VC no están instalados: su `BuildMap` no cambió, pero su
   colisión de props pasó a un solo lado y no se probó.
24. (03e) Falta: la prueba en el cliente (junction `mounts\gtasa` al clon del fork, lo crea el usuario) y que el usuario compare las capturas de Grove, Downtown y el Strip con el juego. Dudas: (a) [**resuelta en la 03h, punto 31**: Borealis no cuenta `F_ALPHA_BLEND` como translúcido] Borealis no clasifica como translúcida una variante legacy de `renderware.shader` con `F_GTA_BUILDING` + `F_ALPHA_BLEND` (la misma sin `F_GTA_BUILDING` sí; no es el estado de profundidad, ni las reglas de combos, ni las dos caras, ni `g_flOpacityScale`): se dibuja en la capa opaca, antes del cielo, y lo que mezcla tomaba el color de limpieza (bordes claros en las hojas de noche). APPROXIMATION: `TimeOfDay` pone el color de fondo de la cámara = horizonte (el juego pinta el cielo antes del mundo); queda la diferencia del degradado en lo alto del cielo. Arreglo de verdad: pasar el shader al formato de módulo de Borealis (como `gtasa_world.shader`) o saber qué lee Borealis; (b) los `.shader.legacy` y `* copy.shader_c` de `Assets/shaders/` aparecieron con el editor del 14-12 a las 06:54/07:12 (copias de la conversión de shaders; no son de la tarea ni van al PR); (c) III/VC siguen fijos a las 13:00 y no están instalados para probarlos.
25. (03f, PR 6) Falta que el usuario pruebe el agua del fork en el editor/cliente y la compare con el juego y con gtasa2sbox, y la prueba en el cliente (junction al clon: el shader es legacy). Dudas: (a) como la variante de edificios de la 03e, comprobar que `F_GTA_WATER` cae en la capa translúcida de Borealis (en el editor sí: el agua se mezcla con el cielo y los objetos, sin escribir profundidad); (b) `WaterSurface.Hidden` ya lo pone `Interiors` (PR 8: `CanSeeWaterFromCurrArea`); (c) el volumen de nado sigue siendo una caja sin olas (APPROXIMATION heredada de la 02h); (d) en la captura del embalse de Vinewood se ve una franja clara diagonal en el agua plana (posible costura entre la malla plana y la de olas o terreno bajo el agua): sin mirar con el juego al lado; (e) los avisos de `audio/city.wav` y `audio/water.wav` son del ambiente de su loader (SA guarda el sonido en bancos), no del agua.
26. (03f, PR 7) Falta que el usuario pruebe las coronas del fork de noche (Grove, Downtown, Strip) y las compare con el juego y con gtasa2sbox, y la prueba en el cliente (junction al clon). Dudas: (a) la semilla de cada entidad sale del índice de instancia, no de `m_nRandomSeed` del juego (solo cambia qué farolas parpadean); (b) el recorte por frustum ×1,5 sustituye a la lista de dibujo del juego; (c) `WorldStreamer.ForEachDrawn` es un añadido a un archivo de la 03d; (d) los semáforos y pasos a nivel no encienden (dependen del script); (e) la textura `coronastar` aditiva y saturada da hexágonos blancos en las farolas de cerca, igual que en gtasa2sbox (02i).
27. (03f, PR 8) Falta que el usuario pruebe los interiores del fork (entrar pisando la puerta, el fundido, el cielo de cada interior y que el agua se oculte dentro) y la prueba en el cliente (junction al clon). Dudas: (a) con vehículos o varios clientes no se probó (el mundo es local a cada jugador, como en 02j); (b) el cielo de cada interior usa `StartExtraColour` de la 03e: comparar con el juego; (c) `Interiors.CanSeeWater` solo se aplica a `WaterSurface` (el agua de III/VC no se oculta, y no tiene interiores); (d) el PR 10 (objetos dinámicos y rompibles) sigue pendiente.
28. (03f, PR 9) Falta que el usuario pruebe la hierba y los objetos procedurales del fork (Grove Street, pradera de Flint, desierto de Bone County; con viento y de noche) y los compare con el juego y con gtasa2sbox, y la prueba en el cliente (junction al clon). Dudas: (a) `F_GTA_CUTOUT` es un añadido al shader del 03e: hojas sin borde blando, no mezcladas; (b) el color usa `0.5 + 0.5 * luz` como la 02l (APPROXIMATION); (c) `WorldStreamer.Map` es un añadido a un archivo de la 03d; (d) el componente lee `surfinfo.dat`, `plants.dat` y `procobj.dat` por su cuenta; (e) sin empuje de la hierba por peatones o vehículos; (f) el PR 10 (objetos dinámicos y rompibles) ya está hecho: pendiente 30.
29. (03f, tras PR 9) El usuario probó el mapa del fork: en el editor las hojas de los árboles parpadean; en el cliente no se ven las texturas de las hojas, no hay niebla y no se ve el sol (lo de las hojas, ya antes del PR 9; con el mount original no pasaba). Datos recogidos, sin diagnóstico cerrado: `docs/diagnostico_cliente_fork.md`. **Diagnosticado y arreglado en la 03h (punto 31).**
30. (03f, PR 10) Falta que el usuario pruebe los objetos del fork en Grove Street y el centro de LS (chocar farolas, hidrantes, vallas y cajas con un vehículo, empujarlos caminando, dispararles, explotar cerca) y los compare con el juego y con gtasa2sbox, y la prueba en el cliente (junction al clon). Dudas: (a) `ObjectKits.cs` en lugar de `ObjectInfo.cs` (el nombre ya existe en 03c); (b) los pedazos usan el pipeline de edificios a dos caras con el ambiente por el shader, no el color horneado de la 02o; (c) cambios en archivos de otras tareas: `DffFile.DamagedAtomics`/`GetStaticParts(damaged)`, `ModelLoader.StaticFlags` y `WorldStreamer` (`DynamicObjects`, `CameraGta`, `Entity.Dynamic`); (d) las aproximaciones de la 02o siguen (explosiones de Sandbox como granada, efectos con prefabs del motor, sin desvanecido ni humo en los pedazos); (e) con vehículos de Sandbox (motos) y varios clientes no se probó (el mundo es local a cada cliente); (f) con esto se cierra la 03f; sigue 03g (preparar los PR).
31. (03h) Hojas, rejas, cables y niebla del fork, arreglados en el clon (sin commit; `docs/diagnostico_cliente_fork.md`, segunda parte). (1) Borealis solo pone en la capa translúcida `F_TRANSLUCENT`/`F_ADDITIVE_BLEND`/atributo `translucent`, no `F_ALPHA_BLEND`, y la capa opaca prueba profundidad "igual" tras la prepasada: la variante de edificios con mezcla (que hacía `discard` en la prepasada) no se dibujaba en la vista del jugador; en `camera_screenshot` del editor sí. Ahora `F_TRANSLUCENT` (mezcla + profundidad + recorte, como el juego y `gtasa_world.shader`) y las plantas `F_ALPHA_TEST` (se quita `F_GTA_CUTOUT`). (2) La niebla nunca llegó a los edificios del fork, tampoco en el editor: con `CUSTOM_MATERIAL_INPUTS`, `Material::Init( i )` deja la posición en el origen; ahora `Material::Init( i.vPositionWithOffsetWs.xyz, i.vPositionSs )` (arregla también las luces de s&box sobre edificios). (3) La hierba procedural con `F_ALPHA_TEST` no salía: *alpha to coverage* recortaba su opacidad a 0,5 en la prepasada; ahora `m.Opacity = 1` tras el recorte. Probado por script en el cliente (`_scripts/sbox/fork_transparencias.py`, `extracted/capturas/03h_*`) y en el editor (5 capturas seguidas: 0 píxeles distintos). Falta: que el usuario lo confirme en el cliente; el `renderware.shader_c` ya es de la fuente final (lo regeneró el editor); volver a regenerarlo si cambia antes del PR. Dudas: (a) a contraluz, las copas cercanas toman bastante azul del cielo al mezclar (igual que gtasa2sbox): comparar con el juego; (b) a mediodía la hierba sale gris blanquecina (las luces de s&box sobre la textura sin el color de `plants.dat`; ya pasaba en el editor): revisar con la 02l/PR 9; (c) III y VC usan el camino de Facepunch (`F_ALPHA_BLEND` sin `F_GTA_BUILDING`), que según la 03e sí va a la capa translúcida: no se tocó ni se probó (no están instalados).
32. (03j) Shaders del fork en Slang y mapa cargando con la 26.12.17 (sin commit). Falta: que el usuario lo confirme en el cliente y el editor contra el juego (Grove a mediodía y de noche, reja del puente del canal, sol, agua). Dudas: (a) III y VC no están instalados: `renderware_world.shader` (horneado, índice de textura por vértice) y el agua de III/VC compilan pero no se probaron; (b) en el muelle de Santa María aparecen una caja negra y techos flotando: no hay captura de la 03h ahí para saber si es de la 03j; (c) no se sabe por qué los 311 disparadores `WaterVolume` creados durante la carga de la escena cuelgan el motor (rodeado, no explicado); (d) el editor avisó una vez "compiled, but doesn't load here: Resource header version 9, expected 12" al recompilar los shaders desfasados al arrancar: inocuo según el código del motor (`sbox-public`), no volvió a salir; (e) una vez el streamer no encontró el mount en el modo de juego del editor (no se repitió; `Find` ya tiene el respaldo).
33. (04a) Fundido LOD ↔ detalle del fork (sin commit). Falta que el usuario lo compare con GTA SA grabado: acercarse a pie y a
   30 m/s a edificios con LOD (Grove → centro de LS) y teletransportarse a una zona sin cargar, mirando que el detalle aparezca
   sobre el LOD en ~0,5 s y que en el borde de la distancia se desvanezca sobre él. Dudas: (a) el tramado de Borealis (ruido
   azul) en vez de la mezcla del juego puede verse granulado mientras dura, sobre todo sin TAA; (b) ~150–180 instancias quedan
   siempre en una banda de fundido (sobre todo LOD lejanos en el borde del far clip, como en el juego) y se dibujan tramadas;
   (c) los materiales recortados (`F_ALPHA_TEST`, solo las plantas) no se funden; (d) la 04b también toca `renderware.shader`.
34. (04d) Colisión del mapa entero y caídas, **hecho en el fork (sin commit)**, diseño y medidas en `docs/red.md`. Por propuesta
   del usuario la colisión ya no va pegada al dibujo: `WorldCollision` arma en la pantalla de carga un `ArchiveCollider` por
   archivo COL (248 objetos, 23 012 instancias, 3,7 s; +0,3 ms de física por cuadro; ~200 MiB), en todas las máquinas; lo que se
   dibuja sigue local a cada cliente. El streamer solo deja `ModelCollider` en los objetos de object.dat. Limpieza de caídas
   (`RemoveFallenPeds`/`Cars`, z ≤ −100 cada 8 cuadros): el jugador vuelve al suelo bajo él + 2 o al spawn (`APPROXIMATION` hasta
   portar los nodos de camino), props/NPCs se borran, `DynamicObject` vuelve a su lugar. Probado en el editor
   (`fork_colision_red.py`): suelo y superficies del juego en LV/SF/Chiliad con la cámara en Grove, una caja en LV no cae, una en el
   mar se borra, el jugador vuelve. Pendiente: **prueba con dos clientes** (el usuario); los objetos de object.dat siguen locales a
   cada cliente (04e); `CollisionStore` (áreas de `CColStore`) queda portado pero sin usar.
35. (04e) Vida de los objetos dinámicos, **hecho en el fork (sin commit)**, detalle y tablas en `docs/vida_objetos.md`. La vida (1000) y
   `ObjectDamage` ya estaban del PR 10; lo que faltaba era la escala: `FightHitObj` (0x61D400) hace `ObjectDamage( GetStrikeDamage × 10 )`, así
   que los 1000 del objeto son los 100 del peatón (y de Sandbox); el puño de Sandbox (12) se rompe una reja de multiplicador 1 al 9.º golpe
   (antes, sin el ×10, a los 84: parecía que no hacía nada). Todo golpe entra por `DynamicObjectState.Take( ObjectHit )`; los golpes viajan por
   red (`ObjectNet`, RPC estáticos: quien simula al que golpea lo aplica y avisa al host, que lo retransmite). `APPROXIMATION`: el daño de
   Sandbox cuenta como el del juego (sin grasa/músculo ni adrenalina). Probado: `object-health` (0 diferencias) y `fork_vida_objetos.py` en
   Play. Pendiente: **dos clientes** (el usuario), las posiciones de lo suelto no se sincronizan, el host no tiene los objetos cerca de un
   cliente lejano (sus armas no los dañan) y los vidrios de `CGlass` (ventanas) siguen sin portar.
36. (04f) Iluminación entre el mapa, el jugador y los props, **hecha en el fork (sin commit)**, `docs/iluminacion.md`. Falta que el usuario la pruebe de día y de noche contra el juego: CJ/ped y props en Grove a mediodía (al sol y bajo el puente), al atardecer y de noche junto a una farola; la linterna sobre paredes y suelo; y `TimeOfDay.DynamicLightsOnMap` apagada (el mapa debe verse igual). Dudas: (a) el lado al sol de la esfera sale algo más claro que el juego a N·L medio (196 contra 163 a N·L 0,44): la caída de s&box no es Lambert puro y el material de prueba tiene especular; (b) un solo `mult` por cuadro (el de la colisión bajo la cámara) para todas las entidades; (c) sombras del sol (`SunShadows`) apagadas: el juego no tiene y su direccional es fija, no sigue al sol del cielo; (d) tras un hotload del código en el editor, el brillo de contacto se queda fijo y las coronas no ven luces hasta volver a abrir la escena (sólo en desarrollo); (e) el editor quedó con ~14 GB privados y avisos de "Scene 'sanandreas' is still referenced 30 s after it was destroyed" tras varias recargas (sin aislar; no se vio una referencia estática en el código de la 04f); (f) el brillo de la physgun de Sandbox es una luz dinámica más y ahora ilumina el suelo cercano; (g) III/VC no se tocaron (`renderware.shader` sin la variante de edificios sigue igual) y no están instalados para probarlos.
