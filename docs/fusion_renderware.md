# Fusión con la rama `renderware` de Facepunch (03a, 03b, 03c)

Entorno y estado inicial (03a) arriba; comparación, mediciones y diseño de la fusión (03b) desde [§ 03b](#03b-comparación-y-diseño-de-la-fusión).

## Estado (14-12-2026)
- Fork: https://github.com/LoadingName404/sbox-mounts, clonado en `C:\Users\wilia\proyectos\sbox-mounts`.
- Rama `renderware-gtasa` creada desde `origin/renderware` (3 commits propios, 688 detrás de `main`). Sin upstream de
  seguimiento (no empujar a `origin/renderware`).
- **No se agregó el remoto `upstream`**: el `main` del fork ya estaba al día con Facepunch (16:58 del 13-12-2026), así
  que se fusionó `origin/main`. Si hace falta sincronizar más adelante, preguntar antes de agregarlo.
- Merge `origin/main` → `renderware-gtasa`: **sin conflictos** (commit `d06ab368`).
- `RenderWare/.sbproj`: `"Type": "addon"` → `"mount"` (los demás proyectos, p. ej. `Quake/.sbproj`, ya son `mount`;
  `UnrealEngine2` lo tiene sin `ParentPackage`/`StartupScene`; se dejaron los de RenderWare). Commit `5147c832`.

## Conflictos
Ninguno.

## Prueba inicial del usuario (14-12-2026)
- Compila sin errores; el mount GTA San Andreas aparece. Los 4 shaders avisan de formato VFX legacy: se ignoró (no se migró).
- Se pueden spawnear modelos de SA en flatgrass.
- El mapa se registraba como `world` (sin extensión) y `map mount://gtasa/world` fallaba: "it isn't a .scene...".
  `map mount://gtasa/world.scene` **sí carga**. Cambiado a `maps/sanandreas.scene` (sin probar aún) para que el selector lo muestre.
- Diferencias frente a nuestro mount: nubes por defecto de s&box (sin cielo del timecyc); sin agua; texturas del mapa en
  versión noche (vertex colors nocturnos, sin shader día/noche); sombras e iluminación del mapa horneadas (estilo Source);
  personaje, linterna y objetos externos (p. ej. vehículo bmwm3gtr) sí tienen luz dinámica y se ven mejor en nuestro
  mount; sin clima ni hora (hora fija 13:00 SUNNY) y el sol no se ve aunque proyecta sombra.

## Pendiente
- Medir tiempo de carga y memoria; comprobar peds y vehículos en el mapa; probar III/VC si están instalados.
- Probar la ruta `maps/sanandreas.scene` y que aparezca en el selector de mapas.
- Mientras se prueba el mount de RenderWare, el junction `mounts\gtasa` de gtasa2sbox no debe existir (mismo ident `gtasa`);
  el usuario lo borró. Recrearlo con `mklink /J` para volver a nuestro mount.

## Caminos para compilar
1. Abrir `RenderWare/.sbproj` en el editor de s&box (compila en el editor).
2. `BuildMounts.bat`: necesita `FACEPUNCH_ENGINE` apuntando a un `sbox-public` compilado
   (`dotnet run --project engine\Tools\SboxBuild\SboxBuild.csproj -- build-mount --project ...`).
   Hoy `FACEPUNCH_ENGINE` apunta a la instalación de Steam de s&box, no a `sbox-public`.

## Mensaje para Facepunch (borrador, lo publica el usuario)
Contexto: el usuario ya preguntó en el canal de mounts del Discord de s&box; solo respondió un usuario de la comunidad
(no de Facepunch), que le pasó la rama. Mejor publicarlo como **issue en `Facepunch/sbox-mounts`** (queda público y lo ve
el autor de la rama), mencionando al autor de los commits de `renderware` si se identifica.

Título: `RenderWare mount: merging a more complete San Andreas port into the renderware branch`

> Hi! I've been building a San Andreas mount for s&box on my own (it reads the game files at runtime, nothing is
> redistributed). I asked in the #mounts channel on Discord and a community member pointed me to the `renderware`
> branch, which I hadn't seen before.
>
> Rather than keep two parallel mounts, I'd like to merge my work into your branch. I've already forked the repo, brought
> `renderware` up to date with `main` (project type `addon` -> `mount`), and confirmed that it builds and the SA map loads.
>
> What I can bring for San Andreas:
> - map streaming with LODs and no popping, at the game's maximum draw distance
> - dynamic time of day and weather (timecyc), sky, and a day/night world shader
> - interiors (ENEX), vegetation, breakable and dynamic objects
> - 2DFX lights and water
> - format readers validated against community tools over the whole install
>
> My plan is to keep your structure (`RenderWare/` project, `GTAMount`/`GameVersion`, `.editorconfig`), write everything
> in English, keep III and VC working, and add my systems as new pieces on top of it.
>
> Two questions: is the branch still being worked on (the last commits are from November), and how would you prefer to
> receive this: a PR against `renderware`, a new branch, or something else? I'd rather agree on that before opening a
> large PR.

---

# 03b: comparación y diseño de la fusión

Hecho el 14-12-2026 sobre la instalación de Steam (build 459558) y el clon del fork en `renderware-gtasa` (`5147c832`).
Resumen: **en San Andreas los dos juegos de lectores leen los mismos datos**; lo nuestro trae más (plugins, secciones y reglas
del juego) y lo suyo cubre III y VC. Se queda **su estructura y sus lectores, ampliados con lo nuestro**. El mundo de SA pasa
a **nuestro streaming**, con un objeto por instancia; su mapa horneado por celdas queda para III y VC.

## Arnés de comparación (`src/ForkHarness`)

Proyecto de consola en gtasa2sbox que **enlaza** (no copia) `Code/BinaryReaderExtensions.cs`, `Code/RenderWare/Formats/*.cs`
y `Code/GTA/Formats/*.cs` del clon (`$(ForkRoot)`, por defecto `..\..\..\sbox-mounts\RenderWare\Code\`) y referencia las DLL
de s&box de la instalación de Steam (`Sandbox.System`, `Engine`, `Filesystem`, `Mounting`, `Reflection`): sus lectores usan
`Vector3`, `Color32`, `Rotation`, `ImageFormat` y `BaseFileSystem`, y todo eso funciona en una consola (el `LocalFileSystem`
interno se crea por reflexión). Corre los dos lectores sobre la instalación y cuenta diferencias:

```
dotnet build -c Release src/ForkHarness
dotnet src/ForkHarness/bin/Release/net11.0/ForkHarness.dll <img|txd|dff|col|map|timecyc|water|objectdat|surfaces|plants|ifp|all> [carpeta del juego]
```

Desde la 03c además los comandos con la salida de `GtaSaTool` (`dff-hash`, `col-hash`, `txd-hash`, `map-hash`, `breakable-hash`, `timecyc-dump`, `water-dump`, `objects`): ver [§ 03c](#03c-lectores-del-fork-ampliados-pr-1-y-2-14-12-2026).

Salidas de esta tarea en `extracted/03b/` (no se versiona).

## Lectores: tabla de comparación

Sobre **toda** la instalación de SA (los 6 IMG, `models/`, `txd/`, `data/`, `anim/`):

| Formato | Recorrido | Resultado | Solo el nuestro | Solo el suyo |
|---|---|---|---|---|
| IMG | 6 IMG, 20 533 entradas | 20 533 iguales (nombre, offset, tamaño); bytes iguales en la muestra | — | v1 (`.dir`, III/VC); `Open` con `lock` (varios hilos) |
| TXD | 4 037 TXD, 32 869 texturas | mips iguales en todas (29 260 DXT1, 2 265 DXT3, 1 052 BGRX, 291 BGRA, 1 PAL8); 0 errores en los dos | A8L8, 555, DXT2/4 (SA no los trae) | `HasCutoutAlpha`/`HasSoftAlpha`, hash de contenido, mips por demanda con caché débil |
| DFF | 15 347 DFF, 19 243 geometrías | frames, atómicos, posiciones, normales, prelight, UV (bit a bit, NaN incluidos), materiales, bin mesh y skin iguales; 2 203 luces 2DFX iguales; 0 errores en los dos | prelight nocturno (12 968 geometrías), MatFX (8 365 materiales), reflexión SA (17 384), especular SA (8 167), UV anim (29), Breakable (264), 2DFX de todos los tipos (18 795; ellos solo las 2 203 luces), colisión incrustada de vehículos, pipeline | RW 3.0 con la geometría dentro del atómico (III), skin y HAnim usados por su esqueleto |
| COL | 254 archivos, 10 161 modelos | esferas, cajas, caras y vértices iguales en todos (6 COLL, 885 COL2, 9 270 COL3); `peds.col` (señuelo) falla en los dos | grupos de caras (3 612), malla de sombra (578), caja y esfera, lectura solo de cabeceras (`ReadBounds`, la usa el streamer) | — |
| IDE | 14 259 definiciones de objeto | 14 258 iguales; `DYN_SALE_POST`: distancia 0 (nuestro) vs 1 (suyo) | regla de `CFileLoader::LoadObject` (si la distancia de 5 campos es < 4 se lee la forma con nº de objetos: **la nuestra es la del juego**), hora de encendido/apagado de los 160 `tobj` (ellos la descartan: las luces nocturnas se ven siempre), varias distancias, nombre de animación, flags completos | `cars` con rueda y escala (III/VC), `peds`/`weap`/`hier` (573), 2DFX de IDE (III/VC) |
| IPL | 294 IPL, 50 769 instancias | las 50 769 iguales (id, posición, rotación, área/flags, lod); 6 086 LOD enlazados iguales | secciones `zone`, `cull`, `occl`, `grge`, `enex`, `pick`, `cars`, `jump`, `tcyc`, `auzo`; corte en `path`; orden de `CIplStore::SetupRelatedIpls` | III/VC (escala, sin lod) |
| LOD (del mount) | — | ellos marcan LOD además **por el nombre** ("lod" en el modelo): 111 instancias que el juego dibuja (12 modelos, p. ej. `lodlbd3` ×31, `lodseat01_lax` ×9) quedan ocultas en SA; y cargan 5 IPL del IMG que ningún IPL de texto pide (`crack`, `carter`, `barriers1/2`, `truthsfarm`: 166 instancias que pone el script de misiones) | solo enlaces (`lod index`), como el juego | marca por nombre, que hace falta en III/VC (no tienen `lod index`) |
| timecyc.dat | 23 climas × 8 horas | 183 de 184 filas iguales en lo que leen los dos; la fila mal formada de la línea 320 (`Amb` con un solo valor) da distinto: **el nuestro imita el `sscanf` de la CRT** (validado contra `msvcrt`), el suyo parte por espacios | las 52 columnas (post fx, `CloudAlpha`, `HighLightMinIntensity`, `WaterFogAlpha`); `SunSize` guardado como el juego (int8 ×10) | III (4 climas × 24 h) y VC (7 × 24) |
| water.dat | 307 polígonos | los 307 iguales (ellos reordenan los cuadriláteros a orden de vuelta) | bandera de invisible (2 polígonos que ellos dibujan), olas (1 113 vértices), flujo | `waterpro.dat` (III/VC) |
| object.dat | 156 entradas | ellos solo leen la masa (dinámico si < 99 000) | todas las columnas de SA (02o) | III/VC (11 columnas, termina en `*`) |
| IFP | 286 IFP (`ped.ifp` + `anim.img`) | 3 470 clips, 85 428 pistas, 0 errores (solo lo tienen ellos) | — | ANP3 (SA) y ANPK (III/VC) |
| carcols.dat, ADPCM | — | solo ellos | — | primera combinación de colores (incluye `car4`), WAV IMA ADPCM |
| surfinfo/surfaud/surface, plants.dat, procobj.dat, ENEX | — | solo nosotros | todo | — |

**Errores.** Los dos lanzan `InvalidDataException` con datos malos, pero el suyo además se protege por fragmento: cada chunk se
lee de su propio buffer (un chunk roto no arrastra al resto) y el mount atrapa y registra por archivo (`Log.Warning`). El
nuestro valida tamaños y lanza con el detalle (`mip 3 trae N B y necesita M`). Con la instalación sana no hay diferencia.

**Lista blanca de s&box.** Los dos pasan: el suyo compila en el editor (03a) y el nuestro en `gtasa_mount` (02a–02o). Ninguno
usa `System.IO.File`, `unsafe`, P/Invoke ni `Array.Clone()`.

**Rendimiento de lectura** (recorrido completo, una hebra): TXD 0,1 s (nuestro, cabeceras + mips) frente a 1,2 s + 0,1 s
(suyo, cabeceras + hash de contenido + mips); DFF 0,8 s frente a 1,6 s; COL 0,2 s frente a 0,5 s; IDE+IPL 0,54 s frente a
0,52 s. Nada de esto pesa en el montaje.

### Decisión: lectores

**Se quedan los suyos y se amplían con lo nuestro** (reglas 2 y 5 de la categoría: su arquitectura es la base y hay un lector
por formato). Los datos de SA son los mismos, así que lo que decide es otra cosa: los suyos ya leen III y VC y alimentan su
esqueleto, sus animaciones y su pintura de vehículos. Los nuestros no aportan un formato distinto: aportan **plugins, secciones
y reglas del juego**, y eso se agrega a sus clases. Qué entra en cada formato está en la 03c. Casos concretos:

- Donde los dos leen distinto, gana **la regla del juego**, la nuestra: `LoadObject` con distancia < 4, la CRT en timecyc, el
  LOD solo por enlaces en SA y los IPL del script sin cargar. La marca por nombre queda para III y VC.
- `GtaSaFormats` queda congelada como **implementación de referencia** (ya validada contra DragonFF y `msvcrt`). El arnés
  compara los lectores del fork contra ella después de cada cambio.

## Mundo: mediciones

| | Fork (`WorldLoader`, mapa entero por celdas) | gtasa2sbox (streamer, 02e/02k) |
|---|---|---|
| Qué crea | todo al cargar: 562 celdas (opaco, recorte y aditivo por celda, colisión de la celda), **15 514 props** (objetos de `object.dat`, modelos "draw last" con alfa y los que no se pueden agrupar, cada uno con su `ModelRenderer` y su colisión), **7 477 `PointLight`** y 15 puntos de aparición; 23 800 objetos en la escena; 5 638 instancias de interior descartadas | lo que el juego tendría cargado alrededor de la cámara: ~2000 objetos, ~1650 dibujados (~1200 LOD), un renderer por instancia |
| Carga | **~68 s** (log del editor de la prueba de la 03a: 07:23:47 empieza, 07:24:20 termina el mapa, 07:24:55 entra el jugador; cuadros de 19 y 30 s) | 37 s la primera vez con el shader en frío, 10 s la siguiente (cliente) |
| Memoria | todas las texturas del mapa a la vez (cada celda indexa sus texturas sin enlace fijo: hay que tenerlas todas). El heap administrado del editor quedó en 2 543 MiB tras la carga, sin línea base: no se puede atribuir entero al mapa | ~1650 modelos en 49 MB de memoria del juego (LRU de 50 MB de `CStreaming`) |
| Recargar | **falla**: la escena destruida sigue referenciada ("Scene 'world' is still referenced 30 s after it was destroyed", 07:54) y la segunda carga agota las texturas del motor ("Texture manager out of space", 32 774 vivas, 08:03): Play se cae | abrir, cancelar y volver a montar ×3 sin errores (02e, cliente) |
| Cuadro en el recorrido | **sin medir**: el editor quedó sin texturas libres (ver arriba). Falta correr `_scripts/sbox/fork_recorrido.py` con el editor recién abierto | 13,3 ms de mediana (tope de 75 Hz), p95 13,3–22,7, GPU 1,5 ms (editor) o 3 ms (cliente), ~2000 llamadas de dibujo, 0 huecos |
| Hora y clima | fijos (13:00, `EXTRASUNNY_LA` en el log) | dinámicos (02g) |
| Distancia | el mapa entero sin LOD: la niebla corta a 800 unidades | la del juego con el deslizador al máximo (1,8) y LOD sin popping |

Herramienta: `_scripts/sbox/fork_recorrido.py` (se conecta al editor con `RenderWare/.sbproj`, entra en Play, carga la escena y
recorre lo mismo que `mundo_recorrido.py`). Mide memoria del proceso y de .NET, carga, objetos y, por tramo, cuadro, GPU,
llamadas de dibujo y triángulos.

### Decisión: mundo

1. **San Andreas usa nuestro streaming** (el port de `CRenderer`/`CStreaming`: `WorldLayout`, `WorldScanner`,
   `StreamingMemory`, `WorldRules` y el streamer de la 02e/02k), con **un objeto por instancia y sin celdas**. Por qué:
   - Con ~2000 objetos la GPU va en 1,5 ms: agrupar no hace falta (02e).
   - Las celdas cambian lo que se dibuja. El juego decide **por instancia**: la distancia de cada modelo, el LOD contra su
     detalle, los `tobj` por hora, los objetos dinámicos y el área de los interiores. Una celda horneada no puede prender y
     apagar sus partes, y hornear el detalle obliga a renunciar al LOD (ellos lo hacen: sin LOD y niebla a 800).
   - Horneado, el mapa entero necesita todas sus texturas a la vez y tarda ~68 s. Además hoy no se puede recargar en la
     misma sesión (fuga y límite de texturas).
2. **III y VC conservan su `BuildMap` por celdas** hasta que se porten sus reglas. Su streaming es el mismo concepto con otras
   reglas: sectores de 40 m (III) o 50 m (VC), "edificios grandes" con distancia > 300 y modelo relacionado por nombre
   (`CSimpleModelInfo::FindRelatedModel`, que compara el nombre sin las 3 primeras letras) en lugar de `lod index`. El
   `WorldScanner` se escribe con las reglas de enlace aparte (`ILodRules` o similar) para que un PR posterior agregue las de
   III/VC con re3/reVC sin tocar lo de SA.
3. **La escena.** La entrada sigue siendo su `SceneLoader` (`WorldLoader.BuildScene`, una sola ruta `maps/sanandreas.scene`).
   Para SA, `BuildScene` no construye el mapa: crea los componentes (streamer, hora y clima, agua, coronas, interiores,
   vegetación) y ellos crean los objetos al cargar en cada cliente. El streamer implementa `ISceneLoadingEvents.OnLoad` para
   hacer el `LoadScene` del juego alrededor del punto de aparición antes de soltar al jugador. Es lo que ya hace nuestra
   `SanAndreasScene`, y encaja con su forma de serializar la escena (recursos incrustados para sprites y sonidos).
4. **Punto de aparición de SA:** uno solo, en Grove Street (`SpawnChoice`, salida de `CARLS`). El `LoadScene` tiene que saber
   dónde aparece el jugador, y con 15 puntos Sandbox elige cualquiera. Los `RestartPoints` (hospitales y comisarías) siguen
   para III/VC. Para SA quedan como datos, por si la 03d los ofrece como lista de teletransporte.
5. **Arreglar la fuga de la escena** (03d). La escena destruida sigue referenciada desde algo estático; los sospechosos son
   `DffModelBuilder.variants` y `untextured`, y los diccionarios del `WorldLoader`. Afecta también a III/VC. Va en un commit
   propio para poder ofrecérselo a Facepunch aparte.
6. **Unidades:** se adopta su `Units.Scale = 40` (pulgadas por unidad de GTA, redondeado) en lugar de nuestro 39,3701. Todo
   su código (modelos, colisión, cuerpos, animación, puntos de aparición) lo usa, y cambiarlo sería un cambio transversal en
   su repo. El mundo queda 1,6 % más grande que con nuestro valor. Se anota como `APPROXIMATION` (regla 7 de 00_COMUN: un
   solo archivo de conversión, ahora el suyo).

## Hora, clima y shader (diseño para la 03e)

- **SA:** se reemplaza `BuildEnvironment` (fijo a las 13:00) por nuestro componente de hora y clima (`CClock`, `CWeather`,
  `CTimeCycle` con cajas `tcyc`, cielo `CClouds`). En III y VC sigue lo fijo hasta portar sus `CTimeCycle::Update`: tienen
  24 horas sin cajas, y otra lista de climas.
- **Iluminación de edificios en SA: la del juego** (nuestra 02f: prelight día/noche con `DNBalance`, `Amb` del timecyc, sin
  luz direccional, alfa del juego con referencias 140/100/0). Ellos usan el prelight como albedo dentro de la iluminación PBR
  de s&box, con sol, `lerp(0.1, 1, color)` y prelight en gamma tomado como lineal. Eso explica que el usuario vea el mapa
  oscuro y "nocturno" (probable, no medido aparte).
- **Dónde:** se amplía su `renderware.shader`, que usan todos los modelos (`MaterialLoader`, `DffModelBuilder`), con el
  pipeline de edificios de SA como combo. Por defecto queda como hoy, así III y VC no cambian. El segundo color de vértice
  (noche) entra al vértice en la 03c y los shaders lo ignoran hasta la 03e. `renderware_world.shader` (celdas con texturas
  sin enlace fijo) queda solo para III/VC.
- **Entrega del shader en el cliente:** ellos traen `Assets/shaders/*.shader` (formato VFX legacy, aviso de la 03a). Nosotros
  tuvimos que incrustar la fuente y compilar al pedirlo la escena (`MountShader`, crash 15 de la bitácora). La 03e lo prueba
  en el cliente antes de elegir.

## III y VC, sistema por sistema

Revisado con re3 y reVC (`references/engine/`). "Genérico" = el mismo código sirve con datos o reglas por juego.

| Sistema nuestro | SA | III | VC | Decisión |
|---|---|---|---|---|
| Lectores (IMG, TXD, DFF, COL, IDE, IPL) | ✔ | ✔ (suyos) | ✔ (suyos) | los suyos con lo nuestro agregado; lo de SA (plugins, secciones) no molesta a III/VC |
| Streaming y LOD (`WorldLayout`/`WorldScanner`) | `lod index` por instancia, IPL binarios, sectores de 50 m, áreas | sin `lod index`: edificio grande + modelo relacionado por nombre; sectores de 40 m (100×100 desde −2000); sin áreas | igual que III, sectores de 50 m (80×80 desde −2400) y áreas (`m_area`, `IsAreaVisible`) | SA ahora; reglas de enlace aparte para III/VC en un PR posterior |
| `StreamingMemory` | 50 MB (`Init2`) | otro tope (`stream.ini`/`CStreaming::Init`) | ídem | genérico, con el tope por juego |
| timecyc (`GameTimeCycle`, `ColourSet`) | 23 climas × 8 franjas, cajas `tcyc`, 52 columnas | 4 × 24 h, 40 columnas, sin cajas | 7 × 24 h, 52 columnas, colores extra | lector suyo + el nuestro para SA; `Update` por juego |
| Reloj (`GameClock`) | ✔ | igual | igual | genérico |
| Clima (`GameWeather`) | listas por zona (LA/SF/LV/desierto) | una lista de 64 con 4 climas | una lista con 7 climas | por juego (datos del ejecutable) |
| Cielo (`GameSky`) | `CClouds` de SA (sin franja de horizonte) | nubes en franja, arcoíris | ídem | SA nuestro; III/VC su `renderware_sky` |
| Shader día/noche | prelight día y noche | un solo prelight | un solo prelight | combo de SA; III/VC sin cambio |
| Agua (`GameWater`) | `water.dat` con olas | `waterpro.dat` | `waterpro.dat` | SA nuestro (03f); III/VC su malla |
| Luces 2DFX y coronas | en el DFF | en el IDE | en el IDE | la lógica de destellos (`CCoronas`) se parece: genérica cuando se pruebe; SA primero |
| Interiores (ENEX) | ✔ | no hay | hay áreas, pero se entra por script | solo SA |
| Vegetación (`plants.dat`, `procobj.dat`) | ✔ | — | — | solo SA |
| `object.dat` y objetos dinámicos | columnas de SA, Breakable | 11 columnas, sin Breakable | 11 columnas | lector por juego; comportamiento de SA primero, III/VC sigue con su "dinámico si masa < 99 000" |
| Superficies (`surfinfo.dat`) | ✔ | en el código del juego | en el código | solo SA |

## Lo que tienen ellos y nosotros no (queda como está)

- **Esqueleto y modelos con rig** (`DffModelBuilder.Skeleton`/`Bodies`): un hueso por frame en vehículos (puertas, ruedas,
  capó) y por nodo HAnim en peds (con el arreglo para pararlos); cuerpos de física por hueso.
  → **Fase de vehículos:** el manejo portado (`CAutomobile`/`cHandlingDataMgr`) mueve esos huesos (ruedas, suspensión,
  puertas). Sus `PaintVehicle` (carcols, primera combinación) y `AddWheels` ya montan el modelo. Falta elegir la combinación
  como el juego (al azar) y la colisión incrustada del DFF (nuestro lector la lee).
- **Animaciones** (`AnimationPackage`, `DffModelBuilder.Animation`): `ped.ifp` horneado a 30 fps en cada ped, con el
  desplazamiento de la raíz quitado en los ciclos.
  → **Fase de peds:** se usa tal cual. Faltan los IFP por grupo de `anim.img` (el lector los lee: 286 archivos sin errores) y
  elegir clip según el estado del ped.
- **Sonido:** WAV/MP3 sueltos y WAV IMA ADPCM (III/VC). En SA no encuentra `audio/city.wav` ni `audio/water.wav` (aviso en el
  log): SA guarda el sonido en bancos (`audio/SFX`) y streams (`audio/streams`, otro formato).
  → **Fase de sonido:** lectores nuevos de bancos y streams de SA. Su `SoundLoader` sirve de modelo de registro.

## Validación de lo que va al fork

- `src/ForkHarness` **se versiona en gtasa2sbox**. Solo tiene código nuestro y un `.csproj` que enlaza los archivos del clon
  por ruta (`$(ForkRoot)`), sin copiar nada suyo. Si falta el clon, no compila y no afecta al resto (`GtaSaTool` y el mount
  no lo referencian).
- Cada subtarea que cambia un lector corre `ForkHarness all` (debe dar 0 diferencias salvo las que se busquen) y agrega al
  arnés lo nuevo (por ejemplo, los plugins que entran en la 03c).
- Los validadores contra la comunidad (`_scripts/*_validate.py`: DragonFF y `msvcrt`) leen salidas de `GtaSaTool`. La 03c
  agrega al arnés los mismos comandos con la misma salida (`dff-hash`, `col-hash`, `map-hash`, `txd-hash`, `timecyc-dump
  --tsv`, `water-dump --tsv`, `objects --tsv`, `breakable-hash`) y un `--tool` en los scripts para elegir cuál correr.
- Lo que en el fork se porte como lógica del juego (streaming, hora y clima, agua, interiores, objetos) va en una carpeta
  **sin dependencias del motor** salvo los tipos matemáticos (`Code/GTA/Game/`). Así el arnés también la compila y se
  conservan `world-stream`, `timecyc-sim`, `water-dump` y los demás simuladores.

## Mapa de archivos (gtasa2sbox → fork `RenderWare/Code/…`)

`+` = se agrega al archivo suyo; `nuevo` = archivo nuevo; `—` = desaparece (lo cubre lo suyo).

| Nuestro | Destino en el fork | Subtarea |
|---|---|---|
| `Formats/Img/ImgArchive.cs` | — (`GTA/Formats/ImgArchive.cs`, igual) | — |
| `Formats/Rw/RwChunk.cs` | — (`RenderWare/Formats/Chunk.cs`; + ids de los plugins nuevos) | 03c |
| `Formats/Txd/*` | — (`RenderWare/Formats/TxdFile.cs`, `TextureNative.cs`, iguales) | — |
| `Formats/Dff/DffFile.cs` | + `RenderWare/Formats/DffFile.cs` (colisión incrustada, diccionario de UV anim, regla del atómico de objeto) | 03c |
| `Formats/Dff/DffGeometry.cs` | + `RenderWare/Formats/Geometry.cs` (colores nocturnos) | 03c |
| `Formats/Dff/DffMaterial.cs` | + `RenderWare/Formats/Material.cs` (MatFX, reflexión y especular de SA, UV anim) | 03c |
| `Formats/Dff/Dff2dEffect.cs` | + `RenderWare/Formats/Effect2D.cs` y `GTA/Formats/LightEffect.cs` (todos los tipos, flags de luz) | 03c |
| `Formats/Dff/DffBreakable.cs` | nuevo `RenderWare/Formats/Breakable.cs` | 03c |
| `Formats/Col/ColFile.cs` | + `GTA/Formats/ColFile.cs` (grupos de caras, sombra, caja/esfera, cabeceras) | 03c |
| `Formats/Data/GtaDat.cs` | nuevo `GTA/Formats/GameDat.cs` (hoy está dentro de `GTAMount.Data.Load`) | 03c |
| `Formats/Map/IdeFile.cs` | + `GTA/Formats/Scripts.cs` (`ItemDefinitions`: `LoadObject`, `tobj`, distancias, flags) | 03c |
| `Formats/Map/IplFile.cs` | + `GTA/Formats/Scripts.cs` (`ItemPlacements`: flags completos) y nuevo `GTA/Formats/MapSections.cs` (zone, cull, occl, grge, enex, pick, cars, jump, tcyc, auzo) | 03c |
| `Formats/Map/MapData.cs` | + `GTA/GTAMount.Data.cs` (orden de los stream, sin IPL de script, LOD solo por enlace en SA) | 03c |
| `Formats/Data/TimeCyc.cs`, `TextLines.cs` | + `GTA/Formats/TimeCycle.cs` (SA: `sscanf` de la CRT, 52 columnas) | 03c |
| `Formats/Data/WaterDat.cs` | + `GTA/Formats/WaterData.cs` (invisible, olas, flujo) | 03c |
| `Formats/Data/ObjectDat.cs` | nuevo `GTA/Formats/ObjectData.cs` (reemplaza `LoadObjectDat`) | 03c |
| `Formats/Data/SurfInfo.cs` | nuevo `GTA/Formats/SurfaceInfo.cs` | 03c |
| `Formats/Plants/PlantsDat.cs`, `ProcObjDat.cs` | nuevo `GTA/Formats/PlantsData.cs` | 03c |
| `Formats/GtaSpace.cs`, mount `GtaSpaceSbox.cs` | — (`Units` en `BinaryReaderExtensions.cs`); conversiones que falten (velocidad, paso de 1/50 s), nuevo `GTA/GameUnits.cs` | 03d |
| `Formats/World/WorldLayout.cs`, `WorldScanner.cs`, `StreamingMemory.cs`, `WorldRules.cs`, `SpawnChoice.cs` | nuevo `GTA/Game/Streaming/` | 03d |
| mount `World/GtaWorldStreamer.cs`, `GtaMap.cs` | nuevo `GTA/Resource/World/Streaming/WorldStreamer.cs` | 03d |
| mount `World/SanAndreasScene.cs` | + `GTA/Resource/World/WorldLoader.cs` (`BuildScene` de SA), `WorldLoader.Spawns.cs` | 03d |
| mount `Models/DffModelLoader.cs`, `DffIndex.cs` | + `GTA/Resource/ModelLoader.cs` (lectura en otro hilo, 02k) | 03d |
| mount `Textures/TxdTextureLoader.cs`, `TxdIndex.cs` | + `GTA/Resource/TextureLoader.cs` (`TextureLoader`: preparar por adelantado) | 03d |
| mount `Collision/*` | + `GTA/Resource/ModelLoader.cs` (`AddCollision`: un solo lado como el juego) y nuevo `GTA/Resource/Collision/` (superficie por triángulo, `SurfaceMap`) | 03d |
| `Formats/Weather/*` | nuevo `GTA/Game/Weather/` | 03e |
| mount `Weather/*`, `Materials/GtaWorldLighting.cs` | nuevo `GTA/Resource/World/Weather/` y + `GTA/Resource/World/WorldLoader.Environment.cs` | 03e |
| mount `Materials/ModelMaterials.cs`, `WorldShader.cs`, `MountShader.cs`, `Generated/ShaderSources.cs`, `IdeModelInfo.cs` | + `RenderWare/DffModelBuilder.cs` (materiales con el alfa del juego); `IdeModelInfo` desaparece (son sus definiciones); `MountShader` solo si la 03e lo necesita | 03e |
| `Assets/shaders/gtasa_world.shader` | + `Assets/shaders/renderware.shader` | 03e |
| `Assets/shaders/gtasa_sky.shader` | + `Assets/shaders/renderware_sky.shader` | 03e |
| `Formats/Water/*` | nuevo `GTA/Game/Water/` | 03f |
| mount `Water/*`, `Assets/shaders/gtasa_water.shader` | nuevo `GTA/Resource/World/Water/`, + `WorldLoader.Water.cs`, + `Assets/shaders/renderware_water.shader` | 03f |
| `Formats/World/Lights2d.cs`, mount `World/Effects/*` | nuevo `GTA/Game/Effects/`, `GTA/Resource/World/Effects/` | 03f |
| `Formats/World/EntryExits.cs`, mount `World/Interiors/*` | nuevo `GTA/Game/Interiors/`, `GTA/Resource/World/Interiors/` | 03f |
| `Formats/Plants/PlantField.cs`, `PlantScatter.cs`, mount `World/Plants/*` | nuevo `GTA/Game/Plants/`, `GTA/Resource/World/Plants/` | 03f |
| `Formats/World/DynamicObjects.cs`, mount `World/Objects/*` | nuevo `GTA/Game/Objects/`, `GTA/Resource/World/Objects/` | 03f |
| mount `GtaSaMount.cs` | — (`GTA/GameMounts.cs`, `SanAndreasMount`) | — |
| `src/GtaSaTool` | se queda en gtasa2sbox; el arnés del fork es `src/ForkHarness` | 03c |

## PRs

Facepunch pide PRs acotados. Cada uno compila, deja III y VC como estaban y se prueba solo:

| PR | Contenido | Subtarea | Depende de |
|---|---|---|---|
| 1 | Lectores: plugins de RW de SA (DFF, COL) | 03c | — |
| 2 | Lectores: datos de GTA (IDE/IPL completos, `gta.dat`, timecyc de SA, `water.dat`, `object.dat`, superficies, plantas) y LOD solo por enlace en SA | 03c | 1 |
| 3 | Arreglo de la fuga de la escena del `WorldLoader` (sirve también sin lo demás) | 03d | — |
| 4 | San Andreas: streaming y LOD del juego, punto de aparición, colisión de un lado | 03d | 2 |
| 5 | San Andreas: hora, clima, cielo y el pipeline de edificios del juego | 03e | 2 |
| 6 | San Andreas: agua (`CWaterLevel`) y nado | 03f | 4, 5 |
| 7 | Luces 2DFX y coronas | 03f | 4, 5 |
| 8 | Interiores (ENEX) | 03f | 4 |
| 9 | Vegetación procedural | 03f | 4 |
| 10 | Objetos dinámicos y rompibles | 03f | 4 |

La 03d y la 03e pueden ir en paralelo. El único archivo que podrían compartir es `RenderWare/DffModelBuilder.cs`: la 03d solo
lo toca si la fuga está ahí, y ese commit entra primero.

## 03c: lectores del fork ampliados (PR 1 y 2, 14-12-2026)

Todo en el clon `C:\Users\wilia\proyectos\sbox-mounts` (rama `renderware-gtasa`), **sin commit**: los cambios están en el
árbol de trabajo junto con los de la 03a. Código, comentarios y documentación del fork en inglés, con su estilo (tabulaciones,
espacios dentro de paréntesis, LF); las aproximaciones llevan `APPROXIMATION:`.

### Qué entró
**PR 1, plugins de RenderWare** (`RenderWare/Code/RenderWare/Formats/` y `GTA/Formats/`):
- `Chunk.cs`: ids de los plugins nuevos (MatFX, UV anim, pipeline, right to render, especular, reflexión, colores nocturnos,
  colisión incrustada, Breakable), `Chunks.ReadRoot<T>( stream, out before )` (el diccionario de UV anim va antes del clump),
  `Chunks.Peek`, `Atomic` con sus extensiones (`PipelineId`, `RightToRender`, `MatFxEnabled`) y `Clump.Collision`.
- `Geometry.cs`: `NightColors`, `Breakable`, `Effects2D`. `Material.cs`: `MatFx`, `Reflection`, `Specular`, `UvAnimations`,
  filtro y direccionamiento de la textura. `Effect2D.cs`: los 11 tipos de 2DFX (luz, partícula, atractor de peds, brillo del
  sol, interior, ENEX, cartel, disparador, cobertura, escalera), decodificados por tamaño exacto como el nuestro.
  `LightEffect.cs`: reflexión, tipo de destello, multiplicador y distancia de sombra, flags y desfase (forma de 80 bytes).
- `Breakable.cs` (nuevo), `DffFile.cs` (`Collision`, `UvAnimations`, `NameAndDamage`, `ObjectAtomic( damaged )`,
  `ObjectEffects`; el vértice `SimpleVertex` lleva el color nocturno en `Night`, `TexCoord(4)`), `ColFile.cs` (grupos de caras,
  malla de sombra, límites, `ScanHeaders`, `ReadBounds`, versión, id y flags).

**PR 2, datos de GTA** (`GTA/Formats/`, `GTAMount.Data.cs`):
- `Scripts.cs`: `ItemDefinitions` con la regla de `CFileLoader::LoadObject` (si la distancia de 5 campos es < 4 se lee la forma
  de varias mallas), horas de `tobj`, todas las distancias, nombre de la animación, flags completos de SA y las líneas `2dfx`
  del IDE (`Contents.Effects`); `ItemPlacements` con los flags de instancia completos y el corte en la sección `path`.
- Nuevos: `GameDat.cs` (default.dat + gta.dat), `MapInstances.cs` (el orden de instancias y los LOD, extraído de `GTAMount.Data`
  para que el arnés lo compile: **no estaba en la tabla de la 03b**), `MapSections.cs` (zone, cull, occl, grge, enex, pick, cars,
  jump, tcyc, auzo; texto y binario), `CrtScan.cs` (el `sscanf` de la CRT), `ObjectData.cs`, `SurfaceInfo.cs`, `PlantsData.cs`
  (plants.dat y procobj.dat).
- `TimeCycle.cs`: SA con el `sscanf` de la CRT, 52 columnas, `SunSize` como lo guarda el juego, línea de cada fila.
  `WaterData.cs`: `Details` (flags, línea, flujo y olas por vértice). `GTAMount.Data.cs`: arranca de `GameDat`, `MapInstances`
  (cada IPL de texto seguido de sus streams en orden numérico, sin los streams que ningún IPL pide, LOD **solo por enlace** en SA)
  y `ObjectData` (reemplaza a `LoadObjectDat`; `dynamicObjects` = masa < 99000, como antes).

### Errores del fork que apareció el arnés
- `Atomic` no saltaba el cuarto valor sin uso de su Struct y por eso **nunca leía sus extensiones** (tampoco las de antes).
- `StringChunk` solo recortaba los `\0` del final: el relleno que RenderWare deja tras el terminador salía como basura en los
  nombres (visto en las texturas de MatFX). Ahora corta en el primer `\0`.
- COLL no tenía flags; el juego marca "no vacío" (2) cuando el modelo trae algo, igual que nuestro lector.

### Resultado del arnés (`ForkHarness all`)
0 diferencias en: IMG (20 533 entradas), TXD (32 869 texturas), DFF (15 347 archivos, 19 243 geometrías: colores nocturnos,
MatFX en 8 365 materiales, reflexión SA en 17 384, especular SA en 8 167, UV anim, 18 795 efectos 2DFX de todos los tipos,
264 Breakable, 214 colisiones incrustadas, 25 diccionarios de UV anim, plugins del atómico), COL (10 161 modelos: grupos de
caras en 3 612, malla de sombra en 578, `ScanHeaders` y `ReadBounds`), mapa (116 líneas de los .dat, 14 259 definiciones con
todos los campos, 237 IPL en el mismo orden, 50 769 instancias con los flags completos, 6 086 LOD enlazados, 10 secciones de cada
IPL), timecyc (184 filas × 52 valores, línea y campos leídos), `water.dat` (307 polígonos con flujo, olas y flags),
`object.dat` (995 líneas, 156 entradas), superficies (179), plantas (42 superficies) y procobj (95).
Lo que cambió respecto a la 03b, como se esperaba: `DYN_SALE_POST` y la línea 320 del timecyc **ya son iguales**; el fork ya
no marca 111 instancias como LOD por el nombre y ya no carga los 5 IPL de script (166 instancias: crack, carter, barriers1,
barriers2, truthsfarm). `models/coll/peds.col` falla en los dos lectores (no es un archivo de colisión).

### Validadores con `--tool fork`
`python -I _scripts/<x>_validate.py --tool fork` (los 8 aceptan la opción; sin ella corren con `GtaSaTool`): dff 415 DFF,
col 10 161 modelos, map 294 archivos, txd 122 TXD / 2 538 mips, timecyc 184 filas, objectdat 995 líneas, breakable 264
geometrías y water: todos **OK, 0 distintos**. Los comandos del arnés con la misma salida que `GtaSaTool` están en
`src/ForkHarness/Hash.cs` (`dff-hash`, `col-hash`, `txd-hash`, `map-hash`, `breakable-hash`, `timecyc-dump`, `water-dump`,
`objects`). Tres matices, dichos en los comentarios del código:
- El fork no guarda los triángulos del Struct del DFF (arma los suyos del Bin Mesh): `dff-hash` deja esa columna en `-` y
  `dff_validate.py --tool fork` la omite.
- El fork entrega los mips del TXD tal cual vienen (el motor los decodifica): `txd-hash` comprueba que sean **idénticos** a los de
  nuestro lector y imprime el MD5 que saca nuestro decodificador (si fueran distintos imprime `DISTINTO`).
- El fork no tiene `GameWater` (el port de `CWaterLevel` es de la 03f): `water-dump` arma la nuestra con los polígonos que leyó
  el fork, así que se validan sus vértices, flujo, olas, flags y líneas.

### Decisiones y aproximaciones
- APROXIMACIÓN: el color nocturno viaja en `SimpleVertex.Night` (`TexCoord(4)`, igual que nuestro `GtaModelVertex`) y se tiñe con el
  color del material como el diurno. **Ningún shader lo lee todavía** (la 03e) y no se ha comprobado en el editor que un atributo
  de vértice extra sin usar sea inocuo.
- La luz 2DFX del fork sigue sin guardar el alfa del color (siempre 255, como estaba); el nuestro sí. El arnés compara RGB.
- III y VC no están instalados: se verificó que compila todo el fork y, con IDE e IPL sintéticos (`ForkHarness diag-iii-vc`), que
  `objs`, `tobj`, las instancias, el LOD por nombre y el orden de los IPL siguen igual. Falta probar con los datos reales.
- Herramientas de depuración del arnés: `diag-dff <archivo>`, `diag-col <archivo> <modelo>`, `diag-iii-vc` (`src/ForkHarness/Diag.cs`).

## 03d: mundo y streaming del fork (PR 3 y 4, 14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, como la 03c. Código y comentarios del fork en inglés.

### PR 3: recursos de la escena del `WorldLoader`
- **Lo que de verdad fallaba.** En el editor 26.12.11 la escena destruida **no** queda viva (con `WeakReference`: muerta al
  parar Play y a los 40 s, dos ciclos; sin el aviso "still referenced"). Lo que sí falla es la **segunda carga**: `SceneLoader`
  guarda la escena serializada (`SceneFile`) y la reconstruye en cada carga buscando los recursos **por nombre**; los modelos
  procedurales de las celdas (`world_cell_x_y`) no los tenía nadie, el GC los recogía y la recarga salía con **562 de 562
  celdas sin modelo** ("Error loading resource file world_cell_….vmdl_c" ×494) y 561 colisionadores vacíos: sin mapa ni suelo.
  Los modelos "blended" sobrevivían porque estaban en un diccionario. Probablemente es lo mismo que vio la 03a como "Texture
  manager out of space" (las cargas repetidas sobre un editor que ya tenía todas las texturas del mapa).
- **Arreglo** (`WorldLoader.cs`): `Keep()` guarda lo que la escena referencia por nombre (modelos de celda, blended y agua,
  material del cielo) mientras viva la escena; se suelta en `OnSceneUnloaded` (también al desmontar: el `Shutdown` sellado de
  `SceneLoader` destruye la escena y llega ahí). `mapModels` y `sprites` se vacían al terminar `BuildScene` (la geometría
  parseada de todo el mapa era la mayor parte del heap administrado).
- **Materiales por mount** (`DffModelBuilder.cs`, `GTAMount.cs`): `variants` y `untextured` eran estáticos y retenían texturas
  entre montajes; ahora son de `GTAMount.Materials` y se renuevan en `Shutdown`. Este es el único cambio en `DffModelBuilder.cs`
  junto con `StaticParts` (PR 4): va antes que la 03e.

### PR 4: streaming y LOD de San Andreas
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Streaming/` (`WorldMap`, `LodRules`, `WorldLayout`, `WorldScanner`, `StreamingMemory`, `WorldRules`, `SpawnChoice`) | el port sin motor (lo compila el arnés). `WorldMap` arma el índice global de LOD desde `MapInstances` (LOD local al IPL de texto; los streams siguen a su IPL). `ILodRules` + `SanAndreasLodRules` (`LinkLods`, `SetupBigBuilding`, colisión del hijo): III/VC pondrán las suyas |
| `GTA/Resource/World/Streaming/WorldStreamer.cs` | el componente (port de `GtaWorldStreamer` sin objetos dinámicos, sin esperar shaders propios y sin `GtaTimeOfDay`): `FarClip`, `TimeCycleLodDistMult` y `Hour` son propiedades que hoy pone el `WorldLoader` (13 h, far clip del timecyc) y que la 03e moverá con la hora |
| `GTA/Resource/World/WorldLoader.cs`, `WorldLoader.Spawns.cs` | SA: entorno, agua y ambiente como antes + `WorldStreamer` + un `SpawnPoint` (`SpawnChoice`, enex `CARLS`); III/VC: `BuildMap` y sus `RestartPoints` sin cambios |
| `GTA/Resource/ModelLoader.cs` | `LoadAsync`: leer y parsear el DFF, sus partes estáticas, la colisión y decodificar sus texturas en un hilo de trabajo; en el principal solo materiales, mallas y modelo. Colisión de los objetos del mapa: malla **de un lado** (A, C, B) con superficie por triángulo, cajas como 12 triángulos y esferas como icosfera (APPROXIMATION, como la 02c). Vehículos y peds: esferas y cajas primitivas (un cuerpo móvil no puede tener malla) y la malla también de un lado |
| `GTA/Resource/TextureLoader.cs` | `TextureLoader.Prepare()`: decodifica el mip chain por adelantado; `Load` solo sube |
| `GTA/Resource/Collision/` (`CollisionMesh`, `CollisionSurfaces`, `SurfaceMap`) | superficie del juego por triángulo consultable con `CollisionSurfaces.FromTrace` (03f) |
| `GTA/GameUnits.cs` | velocidad, paso de 1/50 s, impulso y rumbo sobre `Units.Scale = 40` |
| API mínima en `GTAMount` | `Map` (`MapInstances`), `EntryExits` (enex de los IPL de texto, solo SA), `GetArchiveSize` (tamaños del IMG para la memoria de streaming), `GTAMount.Find( ident )` (registro de mounts montados, para componentes) y `CollisionSurfaces.Clear()` al desmontar |
| `RenderWare/DffModelBuilder.cs` | `StaticParts`: partes estáticas calculadas fuera del hilo principal |

Lo que queda fuera (va en la 03e/03f): luces 2DFX y coronas del mapa de SA (con el horneado venían 7 477 `PointLight`; ahora
ninguna), objetos de `object.dat` (estáticos), interiores (el streamer ya tiene `SwitchAreaAsync`), hora y clima dinámicos y
`LodDistMult` de las cajas del timecyc (`TimeCycleLodDistMult` = 1).

### Medidas
- **Arnés:** `ForkHarness world-stream` da las mismas cifras que `GtaSaTool world-stream` en los tres casos (por defecto;
  `--menu 1.8 --crear 40`; `--menu 1.8 --vel 30 --crear 40`): dibujados, LOD, visitadas, pedidos, cargados, MB, 0 huecos;
  `LoadScene` de 518 modelos y 12,5 MB; 45 088 instancias, 6050 edificios grandes, 4291 LOD con la colisión del hijo; 1288 /
  1571 / 1512 cargas en total. Salidas en `extracted/03d/`.
- **Editor** (26.12.11, el mismo editor de la 03c, no recién abierto; mount remontado por reflexión tras el hotload):
  escena en **1,9 s** (horneado: ~68 s) y streamer quieto a los 4–5 s: `LoadScene` de 627 modelos (13,6 MB) en 0,65 s,
  1869 objetos, 1543 dibujados (856 LOD), 892 modelos (36,4 MB), 2373 `GameObject` en la escena (horneado: 23 800).
  Recorrido Grove → Downtown a 7 m/s (`fork_recorrido.py --nombre 03d_fork --tramo 250`):

| Tramo | Mediana | p95 | p99 | > 34 ms | GPU | Llamadas de dibujo (máx) | Objetos | Huecos |
|---|---|---|---|---|---|---|---|---|
| 0–250 m | 13,3 | 13,4 | 13,8 | 6 | 2,6 | 3588 | 2275 | 0 |
| 250–500 m | 13,3 | 13,4 | 13,9 | 3 | 2,5 | 2149 | 2052 | 0 |
| 500–750 m | 13,3 | 13,4 | 13,8 | 3 | 2,5 | 1775 | 1873 | 0 |
| 750–985 m | 13,3 | 13,4 | 14,1 | 1 | 2,4 | 1766 | 1453 | 0 |

  Escaneo ~0,9 ms y aplicar ~0,4 ms por cuadro; memoria del juego al tope de 49 MB. Los picos de más de 34 ms son el primero
  de cada tramo (64–65 ms: el script y la captura entre tramos) y unos pocos de 34–41 ms; el de 94 ms al arrancar coincide con
  una recolección gen0. La recarga en el mismo Play sale bien (`LoadScene` en 1 ms: los modelos siguen cargados) y, al parar
  Play, la escena muere (`WeakReference`).

## 03e: hora, clima y shader de edificios en el fork (PR 5, 14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre la 03c y la 03d. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Weather/` (`GameClock`, `GameWeather`, `ColourSet`, `GameTimeCycle`, `GameSky`) | port sin motor de `CClock`, `CWeather` (listas por zona), `CTimeCycle` (cajas `tcyc`, colores extra, `FindFarClipForCoors`) y `CClouds`/coronas del sol. Lee su `TimeCycle` (floats 0–1) y vuelve a los enteros del juego (`ColourSet( Entry )`). `Vector3` en vez de `RwV3`, `Random` por parámetro. Lo compila el arnés (`timecyc-sim`) |
| `GTA/Resource/World/Weather/TimeOfDay.cs` | el componente (de `GtaTimeOfDay`): hora, minuto, reloj detenido, segundos por minuto y clima (`WeatherChoice`, automático = lista de la región) con `[Sync( FromHost ), ClientEditable]`; luz direccional fija (`m_vecDirnLightToSun`) con `Illumination · LightsMult`, `AmbientLight` con `Amb_Obj`, `Fog` lineal por profundidad de vista (exponente 1, color constante del horizonte), `Tonemapping` lineal sin autoexposición, `SkyBox2D` con el cielo; ZFar de la cámara = `FarClip`; cada cuadro pone `FarClip`, `TimeCycleLodDistMult` y `Hour` en los `WorldStreamer` de su mount. `Game` = ident del mount (`GTAMount.Find`) |
| `GTA/Resource/World/Weather/WeatherData.cs` | `IsSupported` (SA con timecyc de 8 franjas), `CreateCycle`, `FarClipAt` (far clip en el spawn antes del primer cuadro) |
| `GTA/Resource/World/Weather/WorldLighting.cs` | globales de escena del shader (`GtaDNBalance`, `GtaAmbient`, `GtaAmbientObj`, escalas de luz) y `DayNightBalance` |
| `GTA/Resource/World/Weather/SkyMaterial.cs` | material del cielo de SA (`F_GTA_SKY`) con `coronastar`, `coronamoon` y `cloud1` en sus entradas `Star`, `Moon` y `Cloud1` |
| `GTA/Resource/World/WorldLoader.cs`, `WorldLoader.Environment.cs` | SA (`WeatherData.IsSupported`): `BuildTimeOfDay` en vez de `BuildEnvironment`; el far clip inicial del streamer sale de `FarClipAt` en el spawn. III/VC: igual que antes |
| `Assets/shaders/renderware.shader` | combos `F_GTA_BUILDING`, `F_GTA_NO_DEPTH_WRITE`, `F_GTA_TWO_SIDED` (port de `gtasa_world.shader`, ver abajo). Sin ellos, el código de III/VC es el mismo |
| `Assets/shaders/renderware_sky.shader` | combo `F_GTA_SKY` (port de `gtasa_sky.shader`): degradado de `RenderSkyPolys`, luna, estrellas del logo, 12 nubes bajas, arcoíris y las dos coronas del sol, con el cielo al fondo de la profundidad (el ZFar de la distancia de dibujo lo recortaba). Sin el combo, igual |
| `RenderWare/DffModelBuilder.cs` | flags `GtaBuilding`, `NoZWrite`, `TwoSided` y `GetBuildingMaterial` (port de `ModelMaterials.Get`): un material por textura, modo de luz, color del material, `surfProps.ambient` y estado de alfa, en `GTAMount.Materials.Variants` |

**API mínima en archivos de otras tareas** (anotado aquí y en la bitácora):
- `GTAMount.Data.cs` (03c): `TimeCycleBoxes` (cajas `tcyc` de los IPL de texto de SA, de `MapSections`, que ya se leía para los enex).
- `RenderWare/Formats/Material.cs` (03c): `SurfaceAmbient/Specular/Diffuse` (propiedades de superficie; antes se saltaban). El
  arnés las compara con `DffMaterial`: iguales en los 15 347 DFF.
- `RenderWare/Formats/DffFile.cs` (03c): `GetStaticParts( …, splitByShading )` con `PartShading` (modo de luz, ambient, color del
  material) en `StaticPart.Shading`: solo para los objetos del mapa de SA; sin la opción, como antes.
- `GTA/Resource/ModelLoader.cs` (03d): los objetos del mapa de SA (`IsMapObject`) llevan `GtaBuilding` (+ `NoZWrite` con el flag
  0x40, `TwoSided` con 0x200000) y piden las partes separadas por sombreado.

### Shader de edificios (`F_GTA_BUILDING`)
- Formato VFX legacy, como el resto de sus shaders (compila con aviso en este s&box). Combos en el VS y el PS; la entrada
  `vNight` (`TEXCOORD4`, `SimpleVertex.Night`) solo existe con el combo, así los modelos con `SkinnedVertex` no la piden.
- Igual que la 02f, en gamma: `prelight = lerp( día, noche, DNBalance )`; `saturate( prelight + Amb · ambient ) · color del
  material · textura`. Su vértice ya trae el color del material multiplicado (`MeshUtil.Vertex`), así que se calcula como
  `min( v + Amb · ambient · c, c )`, que es lo mismo. Modos de luz: 0 prelight, 1 prelight + `Amb`, 2 sin prelight
  (`Amb_Obj` + luces de s&box), 3 negro. Textura sin conversión sRGB al leer; el resultado pasa a lineal (sRGB exacto) y lleva
  la niebla de s&box (`Fog::Apply`), como nuestro shader.
- Alfa del juego: mezcla si la textura tiene alfa (`TextureHasAlpha`, el flag del raster), si algún vértice (día o noche) tiene
  alfa < 255 (ya incluye el del material) o con NoZBufferWrite; recorte en la referencia 140 (normales), 100 (DrawLast: flags
  0x4 y 0x8) o 0 (NoZBufferWrite, sin escribir profundidad). Escribe profundidad al mezclar. Cara trasera recortada salvo
  `F_GTA_TWO_SIDED`. APPROXIMATION: sin el desvanecido por distancia (el aditivo del juego solo actúa ahí) y sin las referencias
  de los interiores.
- Luces de s&box: escala 0 con prelight, 1 sin prelight, indirecta 0 (lo decidido en la 02f).

### Desvíos de la tarea
- **Niebla:** se usa la de s&box (lineal, exponente 1, por profundidad de vista) en vez de su exponente 2,2; igual que gtasa2sbox.
- **`MaterialLoader` no cambia:** sus materiales por textura los usan vehículos, peds y armas (PBR de su shader). Los objetos del
  mapa de SA tienen sus propias variantes (`GetBuildingMaterial`).
- **`MountShader` no se trajo:** sus `.shader` del proyecto compilan en el editor; falta la prueba en el cliente (junction).
- **III y VC siguen fijos a las 13:00:** hacerlos dinámicos necesita su `CTimeCycle::Update` de 24 horas y sus listas de clima
  (re3/reVC); queda para un PR posterior.

### En el editor
- Sus `.shader` son VFX legacy: el editor los compila con el aviso "compiled, but doesn't load here: Resource header version 7,
  expected 12" y Borealis compila cada variante al dibujarla ("run-time shader compile … (stale _c)", 1–8 s cada una). Funciona.
- **Arranque del clima:** en `OnEnabled` la cámara aún está en el origen (región Default, far clip 1500 en el primer
  `LoadScene`). `StartWeather` usa el `SpawnGta` del streamer y se repite en el primer cuadro; `WorldLoader` le da al streamer el
  far clip de `WeatherData.FarClipAt( spawn, hora )`. Ahora el primer `LoadScene` de Grove sale con far clip 800 (627 modelos,
  13,6 MB, 548 ms).
- Capturas (`_scripts/sbox/hora_clima_capturas.py --proyecto fork`, en `extracted/capturas/03e_fork/`): Grove, Downtown y el
  Strip a las 12:00, 19:30 y 0:00 con el clima soleado de la región. Far clip 800 de día y 400 de noche en LA, 1000 en Vegas;
  1476 materiales de edificio (101 con mezcla, 5 sin profundidad, 150 de dos caras). Prelight de noche (ventanas encendidas),
  neones del Strip y cielo como en gtasa2sbox. Nuestro mount no se pudo capturar en la misma sesión (sin junction `mounts\gtasa`).

### Bordes claros en la vegetación (APPROXIMATION)
> **Superado en la 03h** (ver al final): Borealis no cuenta `F_ALPHA_BLEND` como translúcido; ahora lo que mezcla usa `F_TRANSLUCENT`
> y va a la capa translúcida, después del cielo. El color de fondo = horizonte se queda para donde no se dibuja nada.

De noche las hojas de las palmeras tenían bordes punteados claros. Con el fondo de la cámara en rojo los bordes salían rojos: los
texeles semitransparentes (alfa entre 100 y 255) se mezclaban con el **color de limpieza**, no con el cielo. Borealis dibuja el
`SkyBox2D` después de la capa opaca, y nuestra variante (`F_GTA_BUILDING` + `F_ALPHA_BLEND`) cae en la capa opaca: la misma
variante sin `F_GTA_BUILDING` sí va a la translúcida. Descartado (probado en el editor): el estado de profundidad propio, las
`StaticComboRule`, `F_GTA_TWO_SIDED`, usar `g_flOpacityScale` y poner `F_TRANSLUCENT` en el material. Borealis dice que lee "el
atributo `translucent` del shader o una feature que selecciona código", y desde C# no se llega a su material.
Arreglo: el juego pinta el cielo antes que el mundo (`DoRWStuffStartOfFrame_Horizon`), así que `TimeOfDay` pone
`BackgroundColor` de la cámara = color del horizonte (el de la niebla). Las palmeras quedan oscuras como en el juego.
APPROXIMATION: color plano, no el degradado del cielo. El arreglo completo sería pasar `renderware.shader` al formato de módulo de
Borealis o saber qué lee para clasificar; queda como duda (bitácora, punto 24). Prueba: `_scripts/sbox/fork_palmeras_debug.py`
(`--fondo`, `--sonda`).

### Archivos que no son de la tarea
`Assets/shaders/*.shader.legacy` y `* copy.shader_c` aparecieron con el editor del 14-12 (06:54 y 07:12): no van al PR.

## 03f, PR 6: agua de San Andreas en el fork (14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre la 03c, 03d y 03e. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Water/WaterLevel.cs` (nuevo) | port sin motor de `CWaterLevel` (de `GameWater`): vértices únicos, cuadriláteros y triángulos, lista por bloque de 500 m (12 × 12), `GetWaterLevelNoWaves`, `GetWaterLevel` con olas y normal, `CalculateWaves`, `AddWaveToResult`, `LayerAlphas`. Lee `WaterData.Details` (03c). Los tipos se llaman `WaterLevelVertex` y `WaterLevelPolygon` porque `WaterVertex` y `WaterPolygon` ya son los del lector |
| `GTA/Game/Water/WaterGeometry.cs` (nuevo) | `WaterGeometry` (agua plana recortada contra el rectángulo de la cámara, océano de los bloques fuera del mundo, malla de olas de 2 m), `WaterRange`, `WaterMeshVertex`, `WaterTextureShift` |
| `GTA/Resource/World/Water/WaterSurface.cs` (nuevo) | el componente: dos mallas dinámicas que siguen a la cámara, color y alfa del timecyc, `Wavyness` y `SunGlare` del clima (de `TimeOfDay`), `TryGetWaterLevel` (nivel con olas para otros sistemas) y `Hidden` (lo pondrán los interiores, PR 8) |
| `GTA/Resource/World/Water/WaterVolumes.cs` (nuevo) | un trigger `water` + `WaterVolume` por polígono y cuatro placas de mar fuera del mundo (el jugador de Sandbox nada) |
| `GTA/Resource/World/WorldLoader.Water.cs` | SA con `water.dat` crea el `WaterSurface`; III/VC siguen con su malla. Ahora también guarda su modelo con `Keep` (lo necesita la recarga de la escena, PR 3) |
| `Assets/shaders/renderware_water.shader` | `F_GTA_WATER`: dos capas de `waterclear256` (25 m y 12,5 m) con el desplazamiento del juego, color del vértice × tinte, mezcla en una sola pasada con el alfa total, textura sin conversión sRGB, niebla de s&box. Sin el combo, igual que antes |

Su ambiente de agua (`BuildAmbience`) no cambia. Los 2 polígonos invisibles no se dibujan (`Invisible`) pero siguen dando nivel y volumen de nado.

### Validación
- `ForkHarness water`: el port del fork contra `GameWater`/`WaterGeometry` nuestros sobre los mismos polígonos del fork. **0 diferencias**:
  1 021 vértices únicos, 301 cuadriláteros y 6 triángulos (orden, flags, línea), `GetWaterLevelNoWaves` en 399 675 puntos (3 alturas de
  cuerpo), `FindPolygon` (estricto y no), `GetWaterLevel` con olas y normal (5 instantes × 2 `Wavyness`), `CalculateWaves`, `LayerAlphas`
  (0 a 255), geometría plana y malla de olas en 11 cámaras (tierra, costa, mar, esquinas y fuera del mundo) y `WaterTextureShift`
  (4 000 pasos). Antes, `ForkHarness all` sigue sin diferencias nuevas (solo el `peds.col` que falla en los dos).
- `water-dump` del arnés ahora usa el `WaterLevel` del fork y `python -I _scripts/water_validate.py --tool fork` da **TODO OK**
  (cobertura 26 933 de 90 000 puntos cada 20 m).

### En el editor (`_scripts/sbox/fork_agua_capturas.py`)
Compila sin errores ni avisos nuevos. 9 cámaras de 02h en `extracted/capturas/03f_agua_fork/`: costa de Santa María, olas de cerca, aérea,
mar lejano, embalse de Vinewood, fuera del mundo, cenitales y horizonte. Agua translúcida con la textura del juego, olas dentro de
48 m, mar más allá de ±3000 m y niebla del timecyc. Mallas: ~650 triángulos planos y hasta 4 608 con olas. El jugador cae al mar
y pasa a `MoveModeSwim` con 311 volúmenes (307 polígonos + 4 placas). Cuadro: 75 FPS (13,4 ms) con agua y 13,3 ms sin ella.

### Desvíos y aproximaciones
- Escala: `Units.Scale = 40` (decisión de la 03b), sin cambio de ejes (los dos espacios comparten ejes).
- La rama de SA va en el `renderware_water.shader` legacy del fork (formato VFX), no como módulo de Borealis como en gtasa2sbox. La mezcla
  usa el estado translúcido por defecto de `common/pixel.hlsl` en lugar de los `RenderState` propios.
- APPROXIMATION (heredadas de la 02h): sin fondo marino `seabd32`, sin niebla bajo el agua ni estelas, sin reflejos ni refracción; el
  nado y la flotación usan cajas sin olas; la triangulación de la malla no es la del juego (mismo resultado).

## 03f, PR 7: luces 2DFX y coronas de San Andreas en el fork (14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre el PR 6. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Effects/Lights2d.cs` (nuevo) | sin motor: `CoronaFlashType`, `Light2dFlags` (métodos de extensión sobre `LightEffect.Flags`), `Light2dLogic.Process` (`CEntity::ProcessLightsForEntity` 0x6FC7A0: horas de día/noche con fundido, tipos de destello 0 a 13, parpadeos 1 a 3, `OnlyRain`, `CheckDirection`) y `CoronaPool` (64 coronas: `RegisterCorona`, `UpdateCoronaCoors`, `CRegisteredCorona::Update`, `Intensity`) |
| `GTA/Resource/World/Effects/Coronas.cs` (nuevo) | el componente: cada cuadro evalúa las luces de lo que dibuja el streamer, registra las coronas, las actualiza (línea de vista con `Scene.Trace`) y dibuja un `SpriteRenderer` aditivo por corona; brillos de sol en vidrio (`SunGlare`); luces puntuales de s&box opcionales (apagadas) |
| `GTA/Resource/World/Effects/ModelLights.cs` (nuevo) | las luces y brillos de sol de cada modelo, con su índice entre **todos** los 2DFX (lo usa `Process`); una instancia por montaje (`GTAMount.ModelLights`, se vacía en `Shutdown`) |
| `GTA/Resource/ModelLoader.cs` | en SA, al leer el DFF de un objeto del mapa registra `dff.ObjectEffects()` en `ModelLights` (la API del lector 03c ya existía) |
| `GTA/Resource/World/Streaming/WorldStreamer.cs` | API mínima: `ForEachDrawn( Action<int, string, Transform> )`, lo que el juego dibuja y tiene objeto (instancia, modelo, transformación). Es un archivo de la 03d: avisar si hay conflicto |
| `GTA/Resource/World/WorldLoader.cs` | una línea: crea el componente `Coronas` (solo SA; en `BuildStreamedWorld`) |
| `GTAMount.cs` | la propiedad `ModelLights` y su vaciado en `Shutdown` |

`WorldLoader.SpawnLight` (III/VC: 7 477 `PointLight` con coronas apagadas, `Coronas => false`) **no se toca**. En SA mandan las 64 coronas
del juego y las luces puntuales quedan apagadas como decidió la 02i (la luz de noche ya va en el prelit de los edificios).

### Lógica de destellos contra III/VC (`CCoronas` de re3/reVC)
Se comparó con `references/engine/re3/src/render/Coronas.cpp`. Los patrones de destello son los mismos (parpadeo aleatorio con
`(ms ^ semilla) & 0x60` y `& 3`, temporizadores `0x200`/`0x400`/`0x800` desfasados `0x80`/`0x100`/`0x200` por efecto, semilla mayor
que 16 siempre encendida), y el desvanecimiento de `CRegisteredCorona::Update` (15 por paso, a 0 se libera) también. Pero **no
coincide 1 a 1**: en III/VC son un enum fijo con la hora como condición (`> 18 || < 7`), sin fundido día/noche, sin los tipos 10 a 13
ni `CheckDirection`/neón/`OnlyFromBelow`, y su `RegisterCorona` es otro (la línea de vista va dentro de `Update`). Por eso la lógica se
queda **de San Andreas** y III/VC conservan su `SpawnLight`. `CoronaPool` es lo único que se podría compartir.

### Validación
- `ForkHarness fx2d`: `Light2dLogic.Process` y `CoronaPool` del fork contra los de gtasa2sbox, con las 2 139 luces reales (leídas
  con cada lector): datos (destello, banderas, tamaño, distancia, luz puntual, color, textura) y bits de las banderas iguales;
  51 336 evaluaciones de `Process` (24 entradas por luz: semillas, tiempos, balance día/noche, lluvia, posición, dirección) con
  **0 diferencias**; pool: 3 000 cuadros con 40 registros cada uno, **0 diferencias**.
- `ForkHarness fx2d-census` (recuperado de `GtaSaTool`, con el lector y la lógica del fork): 15 347 DFF, 297 con luces, 2 139 luces; a las
  22 h: prendidas 1 732, apagadas (versión off) 26, solo posición 111, nada 270. Igual que `GtaSaTool fx2d-census`; el TSV (`--tsv`) es
  idéntico salvo el alfa del color, que el lector del fork guarda siempre en 255 (no se usa).
- `ForkHarness all`: sin diferencias nuevas (solo el `peds.col` que falla en los dos).

### En el editor (`_scripts/sbox/fork_luces_capturas.py`)
Compila sin errores. Seis cámaras de 02i, de noche (23 h) y clima 0, en `extracted/capturas/03f_luces_fork/`: calle de Grove, junto
a una pared, Downtown, Strip, neones y aérea. Hasta 16 coronas dibujadas (de 93 luces evaluadas, 45 prendidas) y 0 sin hueco en el
pool; el componente cuesta ~0,4 ms por cuadro y los FPS no cambian (75 con y sin él). Las farolas de Downtown se dibujan igual que
en gtasa2sbox (coronas blancas saturadas con la textura `coronastar`).

### Desvíos y aproximaciones
- Escala `Units.Scale = 40` (03b); la lógica sigue en metros del juego y el componente convierte.
- APPROXIMATION: sin sombras estáticas de luces, luces de niebla, reflejos en calles mojadas ni destellos de faros; los semáforos y
  pasos a nivel dependen del script (sin tráfico), así que no encienden; el sprite siempre prueba profundidad contra el mundo;
  el recorte por cámara (×1,5 del frustum) sustituye a la lista de dibujo del juego; la semilla de cada entidad (`m_nRandomSeed`) sale
  del índice de instancia.
- Se mantiene la APPROXIMATION de gta-reversed para los tipos 11 a 13 (`9 * (offset % 10000) / 10000`, el original divide enteros).

## 03f, PR 8: interiores y entradas (enex) de San Andreas en el fork (14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre el PR 7. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Interiors/EntryExits.cs` (nuevo) | sin motor: `EntryExit` (`CEntryExit`: rectángulo girado, `IsInArea` 0x43E460, `Bounds`, horario) y `EntryExitTable` (constructor del juego 0x43FA00, `LinkEntryExit`, `At`, `ShowsMarker`, `Destination`, `Use`). Se arma con las `EntryExitPlacement` de `MapSections` (03c), las mismas que reúne `GTAMount.EntryExits` en el orden de los IPL |
| `GTA/Resource/World/Interiors/Interiors.cs` (nuevo) | el componente: marcadores (16 sprites aditivos), cruce al pisar la entrada, fundido a negro (`BeginHud`), `WorldStreamer.SwitchAreaAsync` (03d), `FindValidTeleportPoint`, color extra del cielo (`TimeCycle.StartExtraColour`/`StopExtraColour`, 03e), agua oculta dentro (`WaterSurface.Hidden` = `CGame::CanSeeWaterFromCurrArea`, el pendiente del PR 6) y el comando `gtasa_enex [NOMBRE]` |
| `GTA/Resource/World/WorldLoader.cs` | una línea: crea el componente `Interiors` (solo SA; en `BuildStreamedWorld`) |

No hizo falta tocar `WorldStreamer` ni `GTAMount`: `Area`, `SwitchAreaAsync`, `SceneLoaded` y `EntryExits` ya existían. Nada fijo: posiciones, ángulos, horarios, pares y cielo salen de las `enex`.

### Validación
- `ForkHarness enex`: la `EntryExitTable` del fork contra la de gtasa2sbox (hecha con `IplFile`). **0 diferencias**: 376 entradas
  (campos, enlaces, horario en las 24 horas, `Center`, `Bounds`), 37 `BurglaryAccess` abiertas, `IsInArea` y `Distance2D` en
  16 168 puntos (centro, ±1 m de z y puntos al azar), `ShowsMarker` en seis áreas, `At()` sobre cada centro y 2 000 usos al azar
  de `Destination`/`Use` (la mitad de destino recuerda por cuál se entró).
- `ForkHarness enex-census` (recuperado de `GtaSaTool`, con la tabla y el `WorldLayout` del fork): mismas cifras que `GtaSaTool enex-census`:
  376 enex, 310 mitades enlazadas, 32 áreas con instancias (19 de interior), 0 destinos sin objetos, 278 salidas a menos de 30 m
  de un objeto de su área y 7 más lejos; `WorldLayout` del área 0 con 45 088 instancias y de las áreas 1 a 3 con 1 113, 717 y 1 218.
- `ForkHarness all`: sin diferencias nuevas (solo el `peds.col` que falla en los dos).

### En el editor (`_scripts/sbox/fork_interiores_capturas.py`)
Compila sin errores. Con el jugador de Sandbox: entrar y salir por `gtasa_enex` de la casa de CJ (`CARLS`), Ammu-Nation (`AMMUN1`),
Burger Shot (`FDBURG`), la comisaría (`POLICE1`) y el bar (`BAR1`), y pisar la entrada de `CARLS`. Cada cruce cambia de área
(3, 1, 10, 6 y 17), deja al jugador sobre el suelo del interior (z ≈ 1000 m del juego) en 0,4 a 0,6 s, y la salida lo
devuelve a la calle y al suelo del mundo; el cruce por pisar dispara solo. El agua del mundo queda **oculta dentro y visible fuera**.
Capturas de los cinco interiores en `extracted/capturas/03f_interiores_fork/`.

### Desvíos y aproximaciones
- Escala `Units.Scale = 40` (03b); la lógica sigue en metros del juego y el componente convierte.
- APPROXIMATION (heredadas de la 02j): el marcador es una estrella amarilla y no el cono giratorio; el jugador no camina hasta
  la puerta ni la abre; sin vehículos, peatones de interior ni nombre de zona; las entradas que el script cierra (`BurglaryAccess`)
  están abiertas y `UnknownBurglary` no se sortea.
- El fork ya tenía `SpawnChoice` (de la `enex` `CARLS`): no cambia.

## 03f, PR 9: vegetación procedural (hierba, plantas y objetos) de San Andreas en el fork (14-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre el PR 8. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Plants/PlantScatter.cs` (nuevo) | sin motor: `MsvcRand` (el `rand()` de MSVC), `PlantTri` (`CPlantLocTri`), `PlantInstance`, `PlantScatter` (`CPlantLocTri::Add`: cuántas plantas por triángulo; `DrawTriPlants`: dónde, con `srand( 0 )` por triángulo; `BaseColor` con el alfa que se desvanece de 60 a 80 m; `WindBending` = `CPlantMgr::CalculateWindBending` con su tabla de árboles) |
| `GTA/Game/Plants/PlantField.cs` (nuevo) | sin motor: `PlantSource` (los triángulos de colisión de una instancia cuya superficie crea plantas u objetos, ya en el mundo), `PlantField` (`BuildSource`, `NearSources` ≤ 340 m y 40 entidades, `Collect` ≤ 100 m y 256 triángulos) y `ProcObjects.Place` (`ProcSurfaceInfo_c::AddObjects`, 0x5A3850, con rejilla y `IsPtInTriangle2D`) |
| `GTA/Resource/World/Plants/PlantsResources.cs` (nuevo) | lee `surfinfo.dat`, `plants.dat`, `procobj.dat` y los cinco modelos de `models/grass/` (los de la ranura 0 y la tabla `{ g01, g11, g01, g11 }` de las otras, como `CPlantMgr::Initialise`); el material de cada `txgrass{set}_{uv}` con el `renderware.shader` (`F_GTA_BUILDING` prelit + `F_ALPHA_BLEND` con corte bajo + `F_GTA_TWO_SIDED`) |
| `GTA/Resource/World/Plants/Plants.cs` (nuevo) | el componente: un hilo arma fuentes, triángulos y vértices de las plantas; el principal los sube a 8 mallas dinámicas (ranura × textura) cuando la cámara se mueve 4 m (mínimo 0,25 s); el viento reescribe los vértices cada 0,15 s; los objetos de `procobj.dat` salen como entidades con `ModelCollider` (máx. 300, 4 por cuadro); en interiores se apaga |
| `GTA/Resource/World/WorldLoader.cs` | una línea: crea el componente `Plants` (solo SA; en `BuildStreamedWorld`) |
| `GTA/GTAMount.Data.cs` | un bloque (solo SA): monta `models/grass/plant1.txd` y los cinco `grass*.dff` por su ruta fija, como `particle.txd`; así se leen con `OpenModel`/`LoadTexture` y no hace falta otro cargador |
| `GTA/Resource/World/Streaming/WorldStreamer.cs` | una propiedad de solo lectura, `Map` (el `WorldMap`), que el componente necesita para las instancias y sus definiciones |
| `Assets/shaders/renderware.shader` | una característica nueva, `F_GTA_CUTOUT` (solo con `F_GTA_BUILDING` y `F_ALPHA_BLEND`): lo que pasa la prueba de alfa se dibuja sólido (alfa 1). Ver "Desvíos" |

Nada fijo: qué superficies crean plantas, cuántas y de qué modelo y color (`plants.dat`), qué objetos y dónde (`procobj.dat`), y las instancias salen
de los datos. Usa `PlantsData`/`ProcObjectData` (03c) y `SurfaceTable`/`ColModel.MeshFaces` (03d).

### Validación
- `ForkHarness plants-port` (nuevo, `src/ForkHarness/PlantsPort.cs`): la lógica del fork contra la de gtasa2sbox sobre los COL e instancias reales,
  desde nueve puntos del mapa (Grove Street, centro de LS, Chiliad, Bone County, Palomino Creek, Las Venturas, Flint, San Fierro y Red County).
  **0 diferencias**: los mismos 1 014 modelos amigos de plantas entre 8 255 COL, 1 913 `BuildSource` iguales (triángulos, índices, materiales, luz,
  centro, radio y vértices), `NearSources` igual en las nueve posiciones, 721 triángulos de `Collect` iguales (campos, plantas por definición
  y esfera), 780 `Generate` iguales (8 232 plantas: posición, escalas y factor de viento), `BaseColor` a cinco distancias, 417 `ProcObjects.Place`
  iguales (189 objetos: modelo, posición, normal, giro, escalas, desfase y alineado), `WindBending` en 20 000 entradas y `MsvcRand` en 100 000 llamadas.
- `ForkHarness plants-census` (recuperado de `GtaSaTool`, con los lectores y la lógica del fork): la misma salida que `GtaSaTool plants-census`
  (68 filas de `plants.dat` en 42 superficies, 95 de `procobj.dat` en 17 superficies y 56 modelos; en Grove Street 24 entidades cercanas,
  69 triángulos, 1 688 plantas) salvo cómo se escribe la posición.

### En el editor (`_scripts/sbox/fork_plantas_capturas.py`)
Compila sin errores. Cinco puntos con una cámara a 1,8 m del suelo (Grove Street, Flint County y el desierto de Bone County, a 12:00 y clima 0).
Las cifras salen **iguales a las de gtasa2sbox (02l)**: en Grove 592 plantas en 66 triángulos de 22 entidades (752 al acercarse a la planta más cercana),
en la pradera de Flint 144 en 14 triángulos de 18 entidades; en el desierto 80 plantas y 44 a 88 objetos procedurales (cactus y rocas). El armado cuesta
0,1 a 2,2 ms en el hilo y 0,4 a 5,5 ms al subir las mallas. La hierba de cerca se ve como en la 02l (verde oscuro con detalle de la textura).
Capturas en `extracted/capturas/03f_plantas_fork/`.

### Desvíos y aproximaciones
> **Cambiado en la 03h:** `F_GTA_CUTOUT` se quitó; las plantas usan `F_ALPHA_TEST` (recorte también en la prepasada de profundidad:
> con `F_GTA_CUTOUT` el cliente no las dibujaba).

- **`F_GTA_CUTOUT`** (lo único que se añadió al shader del mundo). Primero la hierba salió **azul plana**: la variante mezclada de edificios
  (`F_GTA_BUILDING` + `F_ALPHA_BLEND`) no la clasifica Borealis como translúcida, así que se dibuja en la capa opaca **antes del cielo**, sobre el color de
  fondo (el del horizonte, 03e) y **escribiendo profundidad**: el borde blando de cada hoja (alfa 160/255 × textura) quedaba mezclado con el azul del fondo y
  tapaba el terreno de detrás. Probado en el editor con tres variantes (iluminación `PrelitAmbient`, sin mezcla, shader plano) hasta dar con la causa. La
  solución es la misma de la 02l: recorte por alfa (referencia 5/255) y alfa 1 en lo que pasa. APPROXIMATION: las hojas no tienen borde blando.
- APPROXIMATION (heredadas de la 02l): el color día/noche usa `0.5 + 0.5 * luz de la superficie` en vez de la luz tal cual (con el alfa recortado, la luz del
  juego dejaría el verde casi negro); el juego guarda los primeros 256 triángulos que encuentra y aquí son los más cercanos a la cámara; no se hace el empuje de
  la hierba al pasar peatones o vehículos.
- Las texturas y los modelos de hierba salen del mismo montaje que el resto (`plant1.txd` y `grass*.dff` por su ruta fija en `GTAMount.Data.cs`): no hay
  cargador propio ni se lee nada con `System.IO`.
- El componente lee `surfinfo.dat`, `plants.dat` y `procobj.dat` él mismo (`PlantsResources.Load`) porque el montaje del fork aún no los expone.


## 03f, PR 10: objetos dinámicos y rompibles de San Andreas en el fork (17-12-2026)

En el clon (`renderware-gtasa`), **sin commit**, sobre el PR 9. Código y comentarios del fork en inglés.

### Qué entró
| Archivo del fork | Qué |
|---|---|
| `GTA/Game/Objects/DynamicObjects.cs` (nuevo) | sin motor: `DynamicObjectRules` (distancia de vuelta a dummy, fuerza e impulso de explosión, frenado del aire, intensidad del choque), `DynamicObjectState` (`CObject::ObjectDamage`, la parte de objetos de `ProcessCollisionSectorList`, `CWeapon::FireInstantHit`, `TriggerExplosionSectorList`, `TryToExplode`/`Explode`), `BreakGroup` y `BreakPieceBuilder` (`BreakObject_c::Init`: `SetBreakInfo`, `CalcGroupCenter`, `SetGroupData`). Los mismos números y reglas que `GtaSa.Formats.World.DynamicObjects` con los tipos del fork (`ObjectInfo`, `Breakable`, `Vector3`) |
| `GTA/Resource/World/Objects/DynamicObject.cs` (nuevo) | el componente (el `CObject`): quieto con la colisión exacta del streamer hasta que un golpe pasa su uproot limit; entonces `Rigidbody` con la masa de object.dat, el frenado de su resistencia del aire, el centro de masa de árboles y palmeras y formas convexas del COL. Choques (`ICollisionListener`), balas, golpes y explosiones de Sandbox (`IDamageable`), modelo `_dam`, destrozado/roto, explosión y efecto, y vuelta a dummy a más de 80 m (`CPopulation::ManageObject`) |
| `GTA/Resource/World/Objects/BreakPieces.cs` (nuevo) | los pedazos (`BreakObject_c::Update`): gravedad 1/125, giro libre 5 cuadros y luego se acuestan sobre su eje más delgado, rebote contra el suelo (línea vertical al romperse) y vida de 256–288 cuadros. Cada grupo es un modelo de un `StaticPart` hecho con `DffModelBuilder` y el pipeline de edificios (iluminación `PrelitAmbient`: el ambiente del timecyc lo suma el shader) |
| `GTA/Resource/World/Objects/ObjectKits.cs` (nuevo; en la tarea, `ObjectInfo.cs`) | por modelo y al primer golpe: el Breakable del atómico, el modelo `_dam` y la colisión del juego. Se llama `ObjectKits` porque `ObjectInfo` ya es la clase de object.dat (03c) |
| `GTA/Resource/World/Objects/ObjectFx.cs` (nuevo) | efectos de object.dat con prefabs del motor (APPROXIMATION, como en la 02o) y la explosión de `CObject::Explode` |
| `GTA/Resource/World/Streaming/WorldStreamer.cs` | `DynamicObjects` (apagable), `Entity.Dynamic`, `CameraGta` (solo lectura) y el componente a cada instancia con datos en object.dat (no los edificios grandes); un destrozado o roto no se vuelve a mostrar |
| `RenderWare/Formats/DffFile.cs` | `DamagedAtomics()` y `GetStaticParts(..., damaged)`: la geometría del atómico `_dam` (hasta ahora se ignoraba) |
| `GTA/Resource/ModelLoader.cs` | los flags de un modelo estático salen a `StaticFlags( host, definition )` (mismo código; lo usan también el modelo dañado y los pedazos) |

Nada fijo: qué instancias son dinámicas y cómo reaccionan (masa, uproot, efecto de daño, rompible o no, efecto de partículas, velocidad de los
pedazos) sale de `object.dat` (`ObjectData`, 03c), el Breakable del DFF y el COL. En III/VC no cambia nada (su mundo son celdas; los objetos con
masa < 99 000 siguen fuera de ellas como hasta ahora).

### Validación
- `ForkHarness objects-port` (nuevo, `src/ForkHarness/ObjectsPort.cs`): la lógica del fork contra la de gtasa2sbox. **0 diferencias**: las funciones sueltas
  en 20 000 entradas cada una (`ShouldRevertToDummy`, `BlastStrength`, `BlastImpulse`, `DampingPerSecond`, `HitIntensity`) y `DummyDistanceFor`;
  `DynamicObjectState` en los 869 modelos de object.dat × 8 combinaciones (con o sin Breakable, `_dam` y vidrio) = 6 952 estados, 97 328 eventos al azar
  con semilla (choques de peatón, vehículo y moto con seis intensidades, balas, atropello, golpes, explosiones y reinicio): mismas banderas de
  resultado y mismo estado (vida, quieto, dañado, quitado, roto, explotado) tras cada uno; `BreakPieceBuilder` en los 264 Breakable PLG de toda la instalación
  (por material y por caras, con tres velocidades): 127 026 grupos y 235 416 triángulos iguales (material, vida, centro, caja, eje más delgado, velocidad, giro,
  posiciones, UV y colores).
- `ForkHarness all`: sin diferencias nuevas (solo el error conocido de `peds.col`, igual en los dos).

### En el editor (`_scripts/sbox/fork_objetos_capturas.py`)
Compila sin errores. En Play, alrededor de Grove Street, a las 12:00: 268 objetos dinámicos creados (106 a menos de 120 m del spawn: farolas, semáforos,
vallas, cajas, hidrantes). Un cuerpo de 1 500 kg a 15 m/s contra una farola (`lamppost3`, uproot 240, Breakable) la rompe; a 4 m/s contra un hidrante lo suelta
sin romperlo (vida 826); el jugador empuja una bolsa y la suelta; balas sobre una bolsa (se destroza) y sobre una valla Breakable (29 pedazos vivos);
una explosión destroza la bolsa ya suelta; al alejarse 200 m se reponen 2 de los 5 tocados y al volver los tocados están como nuevos (las repuestas
son los que quedaron a más de 80 m con su posición original; el resto se repone al alejarse más). Capturas en `extracted/capturas/03f_objetos_fork/`
(los pedazos de valla se ven como los de la 02o).

### Desvíos y aproximaciones
- Heredadas de la 02o: masa de choque sin brazo de palanca y elasticidad 0; reparto de velocidad 1D tras soltar/destrozar; explosiones de Sandbox como granada
  (300 / 9 m); daño cuerpo a cuerpo de Sandbox; efectos con prefabs del motor (sin `effects.fxp`); pedazos sin desvanecido, humo ni chispas; destrozo por caras con
  más de 128 triángulos se agrupa; los vidrios del IDE los rompe `CGlass` (sin portar).
- Los pedazos se dibujan con el pipeline de edificios a dos caras (una esquirla se ve por los dos lados) y el ambiente lo suma el shader (`PrelitAmbient`) en vez de
  hornearse en el color de vértice como en la 02o: se ajusta solo con la hora y el clima.
- `DynamicObject` toma el centro del mundo de `WorldStreamer.CameraGta` (la cámara que sigue el streamer) y no de `Scene.Camera`.
- Cambios mínimos en archivos de otras tareas, todos aditivos o sin cambio de comportamiento: `DffFile` (atómico `_dam`), `ModelLoader.StaticFlags` (extraído) y `WorldStreamer`.

## 03h: transparencias y niebla del fork en el cliente (17-12-2026)

Diagnóstico completo y descartes: [diagnostico_cliente_fork.md](diagnostico_cliente_fork.md). Cambios en el clon, sin commit.

### Causas (dos de Borealis y una del shader)
- `BackendMaterial.IsTranslucent` = feature `F_TRANSLUCENT` o `F_ADDITIVE_BLEND` o atributo `translucent`. **`F_ALPHA_BLEND` no
  cuenta**: la variante de edificios con mezcla iba a la capa opaca.
- En la capa opaca, con prepasada de profundidad, el color se dibuja con prueba "igual" (`BackendContext.Surfaces.cs`). La variante
  con mezcla hacía `discard` en el modo de profundidad, así que en la vista del jugador del cliente no se dibujaba nada (hojas, rejas
  de alambre, cables). `camera_screenshot` del editor no tiene esa prepasada: por eso las capturas por script sí tenían hojas.
- `CUSTOM_MATERIAL_INPUTS` (en `renderware.shader`) hace que `Material::Init( PixelInput i )` no ponga la posición: la niebla y las
  luces de s&box se evaluaban en la cámara. La niebla nunca se vio en los edificios del fork, tampoco en el editor.
- Con `F_ALPHA_TEST`, s&box activa *alpha to coverage*; en la prepasada, `Shade( m )` recortaba la opacidad real de la hierba
  contra 0,5 y no escribía su profundidad: el color (prueba "igual") no la dibujaba.

### Arreglo
| Archivo del fork | Cambio |
|---|---|
| `Assets/shaders/renderware.shader` | `Feature( F_TRANSLUCENT )` (solo con `F_GTA_BUILDING`; `F_GTA_NO_DEPTH_WRITE` lo requiere) y combo `S_GTA_TRANSLUCENT` que define `S_TRANSLUCENT`: mezcla, escribe profundidad y recorta en `alpharef`, como el juego; se quita `F_GTA_CUTOUT`; `Material::Init( i.vPositionWithOffsetWs.xyz, i.vPositionSs )`; con `S_ALPHA_TEST`, `m.Opacity = 1` tras el recorte (si no, *alpha to coverage* recortaba otra vez a 0,5 en la prepasada y la hierba no se dibujaba) |
| `Code/RenderWare/DffModelBuilder.cs` | `GetBuildingMaterial`: `F_TRANSLUCENT` en vez de `F_ALPHA_BLEND` |
| `Code/GTA/Resource/World/Plants/PlantsResources.cs` | `F_ALPHA_TEST` en vez de `F_ALPHA_BLEND` + `F_GTA_CUTOUT` |
| `Code/GTA/Resource/World/Weather/TimeOfDay.cs` | solo el comentario del color de fondo |

III y VC (camino de Facepunch, `F_ALPHA_BLEND` sin `F_GTA_BUILDING`) no se tocaron.

### Pruebas (`_scripts/sbox/fork_transparencias.py`, capturas en `extracted/capturas/03h_*`)
- Cliente (`--game facepunch.sandbox`): antes, palmeras sin hojas y postes sin cables; después, hojas, reja de alambre, cables y
  niebla (casas y palmeras lejanas difuminadas, horizonte del Chiliad).
- Niebla roja de prueba (`--niebla`): los cubos del shader estándar se nieblan y los edificios del fork no, antes del arreglo.
- Editor: 5 capturas seguidas con la cámara quieta, 0–3 píxeles distintos antes y después (`_scripts/sbox/png_diff.py`): el parpadeo no
  se reproduce quieto.
- El `.shader_c` lo regenera el editor al compilar la fuente; el cliente recompila si está desfasado.

## 03j: shaders de `RenderWare` en Slang y dos cuelgues de la build 26.12.17 (17-12-2026)

Cambios en el clon, sin commit. Forma de las superficies, nombres `F_…`/`g_…` y compilación por consola:
[borealis.md](borealis.md) § Superficies Slang.

### Shaders
| Archivo del fork | Ahora |
|---|---|
| `Assets/shaders/renderware.shader` | superficie `RenderwareModel` (`import sbox.surface.v1`). Modelos de Facepunch: textura × color de vértice, luces de s&box. `F_GTA_BUILDING`: el pipeline de edificios de la 03e/03h en `Shade` (prelight día/noche con `GtaDNBalance`, `Amb`, color del material, `GtaLighting` 0-3, alpharef del juego con `discard`, niebla). Estados por feature: `F_TRANSLUCENT` (mezcla), `F_ADDITIVE_BLEND`, `F_WRITE_DEPTH` (por defecto 1; 0 = NoZBufferWrite), `F_RENDER_BACKFACES` (dos caras), `F_ALPHA_TEST` |
| `Assets/shaders/renderware_world.shader` | superficie `RenderwareWorld` (III/VC horneados): índice de textura por vértice (`MaterialTexture2D`, `TEXCOORD1`), prelight, `F_ALPHA_TEST`, `F_ADDITIVE_BLEND` |
| `Assets/shaders/renderware_water.shader` | superficie `RenderwareWater`: mezcla, sin profundidad, dos caras; `F_GTA_WATER` = las dos capas de SA (misma fórmula que antes), si no el agua de III/VC |
| `Assets/shaders/renderware_sky.shader` | módulo autónomo (`#include "sbox/pass.slangh"`, `Mode( Forward )`, `[shader( "vertex" )]`/`[shader( "pixel" )]`), como `core/shaders/sky.shader`; misma lógica `F_GTA_SKY` |

Lo que quitaron las features nuevas del C#: `F_ALPHA_BLEND` → `F_TRANSLUCENT` (`DffModelBuilder`, `WorldLoader.Map`),
`F_GTA_TWO_SIDED` → `F_RENDER_BACKFACES` (`DffModelBuilder`, `PlantsResources`), `F_GTA_NO_DEPTH_WRITE` → `F_WRITE_DEPTH 0`.
Antes las dos caras de los modelos que no son edificios venían del `RenderState( CullMode, None )` del shader: ahora
`F_RENDER_BACKFACES 1` en `MaterialLoader`, `GetVariant` y `Untextured`. Se borraron los `renderware*.shader_c` viejos y los
`*.shader.legacy` (copias del convertidor del editor del 14-12). Compilación: ~23 s `renderware.shader`, 28-45 s los cuatro
(antes ~5 min cada uno); `renderware.shader_c` 4,8 MB (antes 25,5 MB).

### Cuelgue 1: `Model.Load` síncrono (`ModelLoader`)
Con la 26.12.17 un `Model.Load` llama al `LoadAsync` del cargador desde el hilo principal y lo espera bloqueándolo. El
`LoadAsync` del fork preparaba en un hilo de trabajo y volvía con `await GameTask.MainThread()`: nunca volvía (palmera, Infernus,
peatones; registros temporales: `Prepare` terminaba y `Build` no empezaba). Ahora, como `Source1.ModelLoader` de Facepunch:
`Load()` construye en el hilo principal tomando la preparación de un hilo de trabajo si la hay (`GetAwaiter().GetResult()`
sobre un hilo de trabajo no necesita el principal) y `ModelLoader.LoadAsync( mount, path )` (streamer y plantas) prepara en un
hilo de trabajo y llama a `Model.LoadAsync`.

### Cuelgue 2: volúmenes de nado creados al cargar la escena (`WaterSurface`)
El mapa se quedaba con la CPU ocupada justo después de `World: LoadScene …`, sin primer fotograma, también con
`Game.ChangeSceneAsync` (no es la pantalla de carga). Biseccionado con un interruptor temporal en `WorldLoader`: el mundo, las
coronas, interiores, plantas, sonido y hora no; el agua sí, y dentro del agua los 311 disparadores `BoxCollider` + `WaterVolume`
de `WaterVolumes.Build`, creados en `OnEnabled` mientras la escena se carga. Añadidos con la escena ya en marcha (componente suelto en
el mapa de Sandbox) funcionan. Ahora se crean en el primer `OnUpdate`. No se sabe qué hace el motor con ellos al cargar (no hay
herramientas de volcado instaladas).

### Pruebas (`_scripts/sbox/fork_slang_aislar.py`, `_scripts/sbox/fork_slang_capturas.py`, capturas en `extracted/capturas/03j_*`)
- Cliente, mapa de Sandbox: materiales creados en código, mallas con cada combinación de features, modelos de GTA
  (`veg_palm04`, `male01`, `infernus`, `lae2_roads01`), cielo de SA, cada componente del mapa y el streamer en Grove: todo dibuja.
- Cliente, `sanandreas.scene`: carga en 5,4-5,7 s (1890 objetos, 1559 dibujados), los cuatro shaders "loaded", sin avisos de shader
  legacy. Capturas de Grove (palmeras, árboles), la reja del puente del canal, el sol, el atardecer, el agua de Santa María y la noche
  (prelight de noche, ventanas, coronas, farolas). Grove contra la 03h: 1,7-3,1 % de píxeles distintos (arma animada y hierba).
- Editor (`--editor`, Play + `Game.ChangeSceneAsync`): carga en 29 s con el editor recién abierto (1869 objetos), los cuatro
  shaders "loaded"; las mismas vistas que en el cliente salen iguales a ojo (tamaños de ventana distintos). En un intento anterior
  el streamer dijo "gtasa isn't mounted" (`GTAMount.Find` no encontró el mount en el modo de juego del editor; no se repitió):
  `Find` ahora cae, como los componentes de los mounts de Facepunch, en `Sandbox.Mounting.Directory.Get( ident ) as GTAMount`.
- No probado: III y VC (no están instalados) ni el convertidor del editor. El punto del Chiliad (−2340, −1620, 484) no sirve con
  el jugador: cae antes de que cargue la colisión; las vistas de atardecer y noche pasaron a la calle de Grove (el punto de la
  03h, 2420 −1660, queda dentro de un arbusto, también en sus capturas).
- Sin comparar con la 03h: en el muelle de Santa María (agua_costa) una caja negra y techos flotando.
