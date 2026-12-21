---
modelo: opus
esfuerzo: high
depende: [03a]
toca: [docs/fusion_renderware.md, tareas/03_renderware/ (ajustar 03c–03g)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03b: comparación sistema por sistema y diseño de la fusión

Lee antes `tareas/03_renderware/README.md`. Esta tarea **no escribe código del mount**: decide y documenta.

## Qué hacer
1. **Lectores.** Por cada formato que esté en los dos (IMG, DFF, TXD, COL, IPL/IDE, `gta.dat`, timecyc, `water.dat`,
   2DFX), compara los dos lectores:
   - qué cubren (versiones de RW, IPL binarios, MatFX, prelight nocturno, Breakable, UV anim…);
   - cómo manejan los errores;
   - si pasan la lista blanca de s&box.

   Corre los dos sobre **toda** la instalación de SA. Puede hacerse con un arnés en `GtaSaTool` que compile sus
   archivos desde el clon del fork sin copiarlos a gtasa2sbox. Decide cuál queda o cómo se combinan.
2. **Mundo.**
   - Su `WorldLoader` arma el mapa entero de una vez por celdas, con arrays de texturas. Nuestro streamer crea un
     objeto por instancia con LOD portados.
   - Mide los dos: memoria, tiempo de carga y tiempo por cuadro en el recorrido Grove → Downtown.
   - Diseña la combinación. Por ejemplo: streaming del juego, pero agrupando lo estático en celdas como ellos.
   - Ten en cuenta la escena de s&box: su `SceneLoader` construye en `BuildScene()` y el nuestro usa
     `ISceneLoadingEvents`.
3. **III y VC.** Para cada sistema nuestro, revisa si sirve para los tres juegos o solo para SA:
   - streaming: los tres tienen IPL e IDE, pero solo SA tiene IPL binarios y LOD por `lod index`;
   - timecyc: el formato cambia;
   - interiores, vegetación y `object.dat`.

   Usa re3 y reVC (`references/engine/`) para ver las diferencias.
4. **Lo que tienen ellos y nosotros no** (esqueletos, IFP de peds, sonido): queda como está. Anota cómo lo usarán las
   fases futuras de vehículos y peds.
5. **Herramienta de validación.** Decide cómo sigue `GtaSaTool` validando los lectores del fork sin copiar su código a
   un repo público. Por ejemplo, un `.csproj` local sin versionar que incluya los archivos del clon.
6. **Orden y PRs.** Divide el trabajo en PRs revisables. Facepunch pide PRs acotados. Reescribe 03c–03g con los
   archivos exactos que toca cada una.

## Entrega
- `docs/fusion_renderware.md` con lo siguiente:
  - la tabla de comparación;
  - las mediciones;
  - las decisiones con su porqué;
  - el mapa de archivos (qué archivo nuestro va a qué lugar de `RenderWare/Code/…`).
- Las decisiones importantes van también a `PLAN.md`.

## Estado
- [x] Lectores comparados sobre toda la instalación (`src/ForkHarness`, salidas en `extracted/03b/`): en SA leen lo mismo;
  se quedan los suyos ampliados con lo nuestro
- [~] Mundo medido y diseño decidido: diseño decidido (SA con nuestro streaming, III/VC con sus celdas). De su mundo hay
  carga (~68 s), objetos y el fallo al recargar (fuga + texturas agotadas); **falta el tiempo de cuadro** en el recorrido.
  Correr `_scripts/sbox/fork_recorrido.py` con el editor recién abierto (lo retoma la 03d, PR 3)
- [x] III/VC revisado por sistema (re3/reVC)
- [x] 03c–03g reescritas (10 PRs)
