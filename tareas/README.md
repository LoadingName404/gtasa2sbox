# Tareas

Las tareas se agrupan en **categorías** (una carpeta cada una, con su `README.md`) y cada subtarea es un `.md` para un
chat nuevo: *"lee tareas/02_mapa/02a_txd.md y empieza"*. Todas dependen de [00_COMUN.md](00_COMUN.md), que
`CLAUDE.md` carga solo en cada chat. Cada categoría tiene un **chat general** que coordina sus subtareas.

## Categorías

| Carpeta | Objetivo | Estado |
|---|---|---|
| [01_preparacion/](01_preparacion/README.md) | Cimientos: referencias, mount visible, lector IMG, Ghidra, prueba de humo, Qwen | En curso (01a hecha en lo esencial) |
| [02_mapa/](02_mapa/README.md) | **Primer hito:** San Andreas jugable y en buen estado, sin IA ni vehículos | Planificada |
| [03_renderware/](03_renderware/README.md) | Fusión con la rama `renderware` de Facepunch/sbox-mounts (mount oficial de III/VC/SA a medio hacer) y PR a Facepunch | Planificada (primero: el usuario crea el fork) |
| [04_fidelidad/](04_fidelidad/README.md) | Mejoras que no estaban en ningún mount: fundido de LOD como SA, gráficos de PS2 (SkyGfx), luces lejanas (Project2DFX), colisión y caídas en multijugador, vida de los objetos (en el fork) | Planificada |

Categorías futuras (se crean cuando termine el mapa): vehículos, peds y animación, armas y objetos, sonido. Todo
como entidades del menú de Sandbox: el proyecto es solo un mount, no un modo de juego (ver `PLAN.md`).

## Encabezado obligatorio de cada subtarea

```markdown
---
modelo: opus          # opus | sonnet | qwen
esfuerzo: high        # low | medium | high | xhigh | max  (los niveles de esfuerzo de Claude Code)
supervisa: sonnet     # solo en tareas qwen: qué modelo de Claude prepara, lanza y revisa
depende: [02a, 02d]   # subtareas que tienen que estar hechas antes
toca: [src/GtaSaFormats/Formats/Txd/, sbox/gtasa_mount/Code/Textures/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo al
> usuario y espera.

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor, consúltalo ahí en vez de adivinar (`git pull --ff-only`;
> checkout parcial: `git show HEAD:ruta`, `git grep -n patrón HEAD`).
```

### Regla de modelo (la cumple cada chat, sin excepción)

1. Antes de leer nada más o tocar un archivo, compara `modelo` con el modelo que eres (está en tu prompt de sistema).
2. **Si no coincide, no ejecutes la tarea**: no edites, no corras herramientas, no "adelantes un poco". Dile al
   usuario: *"Esta tarea es para <modelo> (esfuerzo <esfuerzo>) y este chat es <tu modelo>. Ábrela en un chat con
   <modelo>, o dime explícitamente que la haga igual."* Solo sigue si el usuario lo confirma.
3. Si sabes con qué esfuerzo corres y es distinto del pedido, avísalo en una línea antes de empezar (no bloquea).
4. Tareas `modelo: qwen`: las ejecuta Qwen en local. El chat que coincide con `supervisa` **no escribe el código**:
   prepara el prompt, lanza el ejecutor (`_scripts/qwen/`, tarea 01f), revisa el resultado y lo corrige o lo rechaza.
5. Si eres Qwen y la tarea no es `modelo: qwen`, no la ejecutes.
6. Los chats generales de categoría coordinan y revisan; no tienen que coincidir con el modelo de cada subtarea.

### Qué modelo para qué

| Modelo | Para |
|---|---|
| **opus** | Diseño y arquitectura, ingeniería inversa (gta-reversed, Ghidra), streaming, shaders, depurar lo difícil, decidir. |
| **sonnet** | Implementar un diseño ya decidido, lectores de formato bien documentados, herramientas, pruebas en el editor, documentación. Supervisar a Qwen. |
| **qwen** | Lo mecánico y acotado: tablas desde plantilla, variaciones de algo que ya funciona, comandos de volcado con la API dada. Un archivo por tarea. |

Esfuerzo: `low` para cambios mecánicos, `medium` para implementar algo claro, `high` para diseño o código con
riesgo, `xhigh`/`max` solo si la tarea lo justifica (es caro).

## Tareas de Qwen

Qwen (`qwen2.5-coder:7b` en Ollama, GPU local) está para **ahorrar tokens**, no para decidir. Lecciones:
`C:\Users\wilia\proyectos\proyecto_de_prueba\RESULTADOS_QWEN.md`.

- Sin la API y una plantilla en el prompt, inventa clases. La misma tarea da código distinto cada vez. Ignora las
  instrucciones secundarias. No depura.
- Por eso una tarea `qwen` trae: **un solo archivo destino**, la **plantilla** real, la **API exacta** permitida y
  cómo se **verifica**. El ejecutor manda solo la parte de arriba del `.md` hasta la primera línea `---` del cuerpo;
  lo de abajo (notas para el supervisor) Qwen no lo ve.
- El supervisor revisa **siempre** el diff y anota qué corrigió. Qwen nunca hace commit ni toca nada fuera de su
  destino. Si falla 3 veces, el supervisor restaura el `.bak` y decide: mejorar el prompt o hacerla él.

## Reglas de convivencia

Subtareas que tocan los mismos archivos (mira `toca:`) no se corren a la vez. Todas usan el mismo editor de s&box:
solo un chat en Play a la vez. Al terminar una tanda, las subtareas hechas se borran (quedan en git) con una nota en
el README de su categoría.

## Propuestas

- (02f) **Reflexiones de edificios:** portar la etapa MatFX envmap / reflexión SA de `CustomPipeRenderCB` (269 materiales
  con envmap, 2 686 con reflexión SA: vidrios de rascacielos) y la animación UV (29). Ver `docs/shaders.md` → Pendiente.
- (02g) **Cielo completo:** nubes volumétricas (`CClouds::VolumetricCloudsRender`, `cloudhigh`), nubes de abajo vistas
  desde altura (`RenderBottomFromHeight`, `cloudmasked`), niebla móvil (`MovingFog`), estela de estrella fugaz y
  destellos de lente del sol (`CCoronas` flare). Ver `docs/cielo_clima.md` → Cielo.
- (02g) **Efectos de clima:** lluvia y tormenta de arena (partículas, gotas en pantalla), calima (`HeatHaze`), trueno
  (cuando haya audio) y opción de fases de la luna (en PC no funcionan; SilentPatch las arregla).
- (02g → 02e/02h/02j) Túneles y cull zones (`InTunnelness`, sin lluvia), bajo el agua (`UnderWaterness`, colores
  `UNDERWATER`), colores extra de interiores (`SetConstantParametersForPostFX`/`ExtraColour` al entrar a un interior).
- (02i) **Partículas fijas 2DFX y sombras de luz:** las 64 partículas 2DFX del mapa (humo, vapor, fuentes; el nombre sale del
  2DFX tipo `Particle`) necesitan leer `effects.fxp` (formato de texto de FxSystem) y un emisor de s&box; y las luces traen
  sombras estáticas (`StoreStaticShadow`, `ShadowSize`/`ShadowTexture`) que no se portaron. Ver `docs/luces_2dfx.md`.
- (02o) **Respuestas especiales de objetos:** vidrios (`CGlass`: ventanas que se rompen en triángulos), puertas batientes y
  con llave (`SwingDoor`/`LockDoor`, 32 modelos), objetos colgantes y bolas de pool; farolas caídas que dejan pasar
  (`bIsLampPost`). Y los fx del juego (`effects.fxp`, compartido con las partículas 2DFX de la 02i). Ver `docs/objetos.md`.
