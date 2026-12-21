# PLAN

## Objetivo

Mount de GTA SA para s&box que, con el juego instalado (Steam), deja **jugar Sandbox con cosas de GTA SA**: el mapa
de San Andreas con streaming, hora del día y clima como mapa de Sandbox, y vehículos manejables con su manejo
portado, peds animados, armas y objetos como entidades del menú de Sandbox.

**Fuera del alcance:** un modo de juego propio o "jugar GTA SA en s&box" (misiones, HUD, policía, economía, tráfico,
IA de ciudad). Por eso no hay proyecto de juego (`sbox/gtasa`): todo el código va en el mount, que es lo que Sandbox
carga (`LECCIONES_NFSC.md` §5.3).

## Decisiones

| Fecha | Decisión | Por qué |
|---|---|---|
| 2026-12-10 | Instalación de referencia: Steam (AppID 12120). Sin junction de anfitrión. | Está en Steam; `GetFileSystem(12120)` basta. |
| 2026-12-10 | Código en C# compilado: biblioteca `src/GtaSaFormats` + mount + consola `GtaSaTool`. | Lección de NFSC: un lector por formato, validable sin editor. |
| 2026-12-10 | **Solo mount para Sandbox**, sin modo de juego ni proyecto de juego. | Decisión del usuario: el objetivo es jugar Sandbox con cosas de GTA SA, no jugar GTA SA. |
| 2026-12-10 | Primer hito: el mapa jugable, sin IA ni vehículos. Tareas agrupadas por categoría (carpetas) con modelo y esfuerzo en el encabezado. | Pedido del usuario; el proyecto es demasiado grande para una sola carpeta. |
| 2026-12-10 | Todo desde los datos (`gta.dat`, IDE, IPL, cfg); diseñado como base desde el día 1. | Lección de MW: empezar atado a un modelo costó rehacer. |
| 2026-12-13 | Distancia de dibujo del mapa = el máximo del menú del juego (1,8), con la niebla y el far clip del timecyc. | Decisión del usuario (02k): "al máximo" es lo máximo configurable en GTA SA, no ver el mapa de punta a punta. |
| 2026-12-14 | Fusionar gtasa2sbox con la rama `renderware` de Facepunch/sbox-mounts en un fork, con su arquitectura como base, y enviarlo por PR. gtasa2sbox queda congelado en funciones. | Decisión del usuario: Facepunch ya tiene un mount de III/VC/SA a medio hacer (sin streaming ni hora dinámica); juntarlo con lo nuestro y contribuirlo (categoría 03). |
| 2026-12-14 | Fusión (03b): **se quedan sus lectores**, ampliados con lo nuestro (plugins de SA, secciones de IPL, reglas del juego); donde leen distinto gana la regla del juego. `GtaSaFormats` queda como referencia y `src/ForkHarness` (enlaza los archivos del clon, no los copia) compara los dos. | En SA los dos leen los mismos datos (IMG, TXD, DFF, COL, IPL, agua idénticos sobre toda la instalación); los suyos ya cubren III/VC y su esqueleto. Detalle en `docs/fusion_renderware.md`. |
| 2026-12-14 | Mundo de SA en el fork = **nuestro streaming** (un objeto por instancia, sin celdas) creado desde su `WorldLoader.BuildScene`; III y VC siguen horneados por celdas hasta portar sus reglas de LOD (modelo relacionado por nombre). Un solo punto de aparición en SA (Grove Street). | Las celdas no pueden aplicar la decisión por instancia del juego (LOD, distancia, `tobj`, áreas, dinámicos); su mapa horneado tarda ~68 s, tiene todas las texturas a la vez y no se puede recargar en la misma sesión. El streamer va en 1,5 ms de GPU con ~2000 objetos. |
| 2026-12-14 | En el fork se adopta su `Units.Scale = 40` (no 39,37) y el pipeline de edificios del juego (02f) entra como combo de su `renderware.shader`. Trabajo dividido en 10 PRs (03c–03f). | Un solo archivo de conversión: el suyo, que ya usa todo su código. El shader de modelos es uno para los tres juegos, y III/VC quedan como están. |

**Pendiente de decidir con el usuario:**

- ¿Manejo 1:1 portado de `CAutomobile`/`cHandlingDataMgr` (recomendado) o vehículos de s&box?

## Fases (una categoría de `tareas/` cada una)

1. **Preparación** (`tareas/01_preparacion/`) — referencias, mount visible, lector IMG, Ghidra de `gta_sa.exe`
   1.0 US, prueba de humo, ejecutor de Qwen. *(en curso)*
2. **Mapa** (`tareas/02_mapa/`) — **primer hito**: San Andreas jugable y en buen estado en s&box, sin IA ni
   vehículos (TXD, DFF, COL, IDE/IPL, streaming y LOD, shader, hora y clima, agua, luces, interiores, rendimiento,
   validación por zonas).
3. **Vehículos** — `vehicles.ide` + `handling.cfg` + `carcols.dat` → entidades del menú de Sandbox (prefab `item`)
   manejables con el manejo portado.
4. **Peds y animación** — esqueleto DFF + IFP; peds como entidades del menú (modelo + animaciones; comportamiento
   mínimo, sin IA de ciudad).
5. **Armas, objetos y sonido** — `weapon.dat` y props de las IDE como entidades del menú; SFX de vehículos y armas.

La prueba de humo (01e) crece con cada fase y se corre tras cada update de s&box.
