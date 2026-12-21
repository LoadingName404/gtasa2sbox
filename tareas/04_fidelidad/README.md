# 04 · Fidelidad al juego y multijugador

**Objetivo:** mejoras que no están ni en el primer mount (gtasa2sbox) ni en el fork. Las pidió el usuario el
2026-12-17 después de probar la fusión. **Se hacen en el fork** (`C:\Users\wilia\proyectos\sbox-mounts`, rama
`renderware-gtasa` o una rama por tema) con las reglas de `tareas/03_renderware/README.md`: inglés, su arquitectura,
III/VC sin romper y un PR por tema. gtasa2sbox está congelado en funciones.

Un chat por subtarea. **Este chat general** (el general del proyecto) coordina y mantiene este README.

## Subtareas
| Subtarea | Tema | Modelo / esfuerzo | Depende de | Estado |
|---|---|---|---|---|
| [04a](04a_lod_fundido.md) | Fundido LOD ↔ detalle 1:1 con SA (sin cambio instantáneo) | opus / high | 03d, 03h | Hecha en el clon (sin commit); falta la comparación del usuario |
| [04b](04b_skygfx_ps2.md) | Gráficos de PS2 como opción (SkyGfx) | opus / high | 03e, 03h | Pendiente |
| [04c](04c_project2dfx.md) | Luces 2DFX mejoradas (Project2DFX): luces LOD lejanas y coronas | sonnet / high | 03f (PR 7), 03h | Pendiente |
| [04d](04d_colision_caidas_red.md) | Colisión independiente del dibujo, objetos y jugadores que caen al vacío, y el mapa en multijugador | opus / high | 03d | Hecha en el fork (sin commit): colisión del mapa entero (`WorldCollision`) y limpieza de caídas, medido en el editor; falta la prueba con dos clientes |
| [04e](04e_vida_objetos.md) | Vida de los objetos dinámicos (daño de golpes, balas y choques) | sonnet / high | 03f (PR 10) | Hecha en el fork (sin commit): escala del juego (golpe × 10), daño de Sandbox, golpes por red (`ObjectNet`), `docs/vida_objetos.md`; falta la prueba con dos clientes y la comparación del usuario |
| [04f](04f_iluminacion_dinamica.md) | Iluminación dinámica: el mapa ilumina al jugador y a los props (sol, ambiente, farolas) y la linterna y las luces de los props iluminan el mapa | opus / high | 03j, 03e | Hecha en el fork (sin commit): luz de peds y props del juego (brillo de contacto, farolas como luces puntuales), luces dinámicas sobre el mapa (`renderware_building.shader`, opción), medido sin costo; falta la prueba del usuario de día y de noche |
| [04g](04g_interiores_red_muerte.md) | Interiores: morir adentro deja el cielo del interior y sin colisión; área de cada jugador por red y ocultar lo de otras áreas | opus / high | 03f (PR 8), 04d | Pendiente |

## Orden
1. Primero los errores de la fusión (**03h** transparencias y niebla, **03i** agua). Sin ellos no se puede juzgar nada
   visual en el cliente.
2. **04d** cuanto antes: decide cómo se carga la colisión para cada jugador, y la 04e y el resto de la red dependen de eso.
3. 04a, 04b y 04c pueden ir en paralelo si no tocan los mismos archivos. La 04a y la 04b tocan `renderware.shader`:
   coordinar o hacerlas en serie.
4. La 04e se hace con el PR 10 (objetos) o justo después.

## Licencias de las referencias nuevas
- **SkyGfx** (`aap/skygfx`): sin licencia. Se lee y se porta el comportamiento, sin copiar código.
- **Project2DFX** (`ThirteenAG/III.VC.SA.IV.Project2DFX`): **GPL-3.0**. Se lee para entender qué hace. **No se copia ni su
  código ni sus archivos de datos** (por ejemplo, listas de luces LOD) al fork, porque el PR va a un repo sin GPL.
  Lo que se lleve tiene que salir de los datos del juego del usuario.
