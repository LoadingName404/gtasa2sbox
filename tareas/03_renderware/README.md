# 03 · Fusión con el mount oficial `RenderWare` de Facepunch

**Objetivo:** juntar lo nuestro con la rama `renderware` de
[Facepunch/sbox-mounts](https://github.com/Facepunch/sbox-mounts/tree/renderware). Esa rama es un mount oficial a medio
hacer de GTA III, VC y SA, escrito por un empleado de Facepunch y pausado desde el 22-11-2026. El usuario prueba la
fusión y da feedback. Cuando esté lista, se prepara el pull request a Facepunch.

Un chat por subtarea. **Este chat general** coordina, revisa lo entregado y mantiene este README.

## Por qué juntarlos
| | Rama `renderware` (Facepunch) | gtasa2sbox (nuestro) |
|---|---|---|
| Juegos | III, VC y SA | Solo SA |
| Tamaño | ~5 000 líneas | ~15 000 líneas (8 800 de lectores) |
| Mapa | Una escena entera agrupada por celdas, hora fija 13:00 SUNNY, sin streaming ni LOD | Streaming y LOD portados, sin popping, distancia 1,8 |
| Mundo | 2DFX (luces), agua, ambiente, puntos de aparición | + hora y clima dinámicos, cielo, interiores, vegetación, objetos rompibles, shader día/noche |
| Peds y vehículos | Modelos con esqueleto y animaciones de ped (IFP) | Aún no |
| Sonido | Loader con ADPCM | Aún no |
| Validación | No se ve | Cada lector se valida contra la comunidad y recorre toda la instalación (`GtaSaTool`) |
| Estilo | Inglés, `.editorconfig` propio, proyecto `RenderWare/` con `Code/RenderWare` (motor) y `Code/GTA` (juegos) | Español |

## Reglas de esta categoría (además de `00_COMUN.md`)
1. **Dónde se trabaja.** En un fork de `Facepunch/sbox-mounts` que crea el usuario en su cuenta de GitHub, clonado en
   `C:\Users\wilia\proyectos\sbox-mounts` (fuera de este repo), en la rama `renderware-gtasa`, que parte de `renderware`.
   **Su código no se copia a gtasa2sbox**: no tiene licencia y gtasa2sbox es público. Lo nuestro sí se lleva al fork.
2. **La base es su arquitectura.** El PR va a su repo, así que se respeta su estructura: un proyecto `RenderWare/`,
   juegos como subclases de `GTAMount` y `GameVersion`. Se respeta también su estilo (`.editorconfig`, `dotnet format`).
   Nuestros sistemas entran como piezas nuevas dentro de ella.
3. **Inglés** en código, comentarios y documentación del fork. `APROXIMACIÓN:` pasa a `APPROXIMATION:`. Las tareas,
   la bitácora y los docs de gtasa2sbox siguen en español.
4. **No romper III ni VC.** Lo que sea solo de SA se condiciona por `GameVersion`. Lo genérico (streaming, timecyc)
   se escribe para los tres cuando el formato lo permita. Si no, se anota.
5. **Un lector por formato también en el fork.** Por cada formato duplicado se elige uno (03b). La validación con
   `GtaSaTool` sigue existiendo (la 03b decide cómo: `src/ForkHarness` enlaza sus archivos y los compara con los nuestros).
6. **Git en el fork.** Commits y push solo si el usuario lo pide, igual que aquí. El remoto `upstream` (Facepunch) solo se
   lee: **nunca se empuja**. El PR lo abre el usuario.
7. **gtasa2sbox queda congelado en funciones.** Las tareas 02 pendientes (02m, 02n, 02p) se hacen después en el fork.
   Aquí solo se corrige lo que haga falta para comparar.
8. **Coordinar con Facepunch antes del PR.** Se avisa al autor de la rama o en el Discord de s&box para no pisar trabajo
   suyo (03a deja redactado el mensaje; lo envía el usuario).

## Subtareas
| Subtarea | Tema | Modelo / esfuerzo | Depende de | Estado |
|---|---|---|---|---|
| [03a](03a_fork_entorno.md) | Fork, rama al día con `main` (addon → mount), compilar y probar sus 3 mounts | sonnet / medium | — | Hecha (pendiente menor: medir carga y memoria, III/VC) |
| [03b](03b_comparacion_diseno.md) | Comparación sistema por sistema y diseño de la fusión | opus / high | 03a | Hecha (falta el tiempo de cuadro de su mundo: pasa a la 03d) |
| [03c](03c_lectores.md) | Sus lectores ampliados con lo nuestro (PR 1 y 2) | sonnet / high | 03b | Hecha por script (falta que el usuario pruebe el mapa en el editor) |
| [03d](03d_mundo_streaming.md) | Fuga de la escena; streaming y LOD de SA desde su `WorldLoader` (PR 3 y 4) | opus / high | 03b, 03c | En curso: código hecho y medido en el editor; falta el editor recién abierto, el cliente y la prueba del usuario |
| [03e](03e_hora_clima_shader.md) | Hora, clima, cielo y el pipeline de edificios en su `renderware.shader` (PR 5) | opus / high | 03b, 03c | Hecha en el clon (sin commit); falta el cliente y la comparación del usuario |
| [03f](03f_sistemas_mundo.md) | Agua, luces 2DFX, interiores, vegetación, objetos rompibles (PR 6 a 10) | sonnet / high | 03d, 03e | Hecha en el clon (PR 6 agua, PR 7 luces 2DFX, PR 8 interiores, PR 9 vegetación y PR 10 objetos dinámicos); faltan las pruebas del usuario |
| [03g](03g_pull_request.md) | Preparar cada PR: rama, estilo, texto, README de juegos soportados | sonnet / medium | cada PR probado | Pendiente |
| [03h](03h_transparencias_cliente.md) | **Error de la fusión:** en el cliente no se ven las texturas con transparencia ni la niebla; las hojas parpadean en el editor | opus / high | 03e | Arreglada en el clon; falta que el usuario la confirme en el cliente |
| [03i](03i_agua_duplicada.md) | **Error de la fusión:** el agua de SA tiene la textura de VC y parpadea (¿dos superficies?) | sonnet / medium | 03f (PR 6), 03h | Arreglada en el clon (textura de `particle.txd` en vez de la primera copia por nombre); falta cliente y confirmación del usuario |
| [03j](03j_shaders_slang.md) | **Bloqueante:** con la build 26.12.17 los shaders VFX legacy compilan con cabecera 9 y el motor espera 12: el mapa no carga. Pasarlos a Slang como hizo Facepunch con Quake | opus / high | 03h | Hecha en el clon (cliente y editor cargan el mapa); falta que el usuario la confirme. III/VC sin probar |
| [03k](03k_texturas_faltantes.md) | Texturas de error (rosa y negro) por el mapa: materiales sin textura (el juego los dibuja blancos) y posible búsqueda en TXD padre | sonnet / medium | 03j | Pendiente |

## Orden
1. El usuario crea el fork en GitHub. Después, la 03a.
2. La 03b decide el diseño. Las siguientes subtareas se ajustan a lo que decida.
3. 03c. Después, 03d y 03e en paralelo (solo podrían compartir `RenderWare/DffModelBuilder.cs`: el arreglo de la fuga de la 03d va primero).
4. 03f, con el usuario probando cada sistema en s&box.
5. 03g, por cada PR que quede probado (no hace falta esperar al final).

## Cómo prueba el usuario
- Su `BuildMounts.bat` compila con el código fuente de s&box (`FACEPUNCH_ENGINE` → `sbox-public`) y copia a
  `game/mounts/`. Otra opción es abrir `RenderWare/.sbproj` en el editor. La 03a deja escrito cuál se usa y cómo.
- **Choque de ident:** los dos mounts se llaman `gtasa`. Mientras se pruebe el fork, el junction `mounts\gtasa` de
  gtasa2sbox se quita o se renombra. Lo hace el usuario.
