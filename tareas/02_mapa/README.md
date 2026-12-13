# 02 · Mapa

**Objetivo de la categoría (primer hito del proyecto):** San Andreas como **mapa de Sandbox** jugable y en buen
estado, sin IA, tráfico ni vehículos. No es "jugar GTA SA": es un mapa para jugar Sandbox. "Jugable y en buen
estado" quiere decir:

- Sandbox puede elegir la escena y el jugador aparece en el mapa.
- Se camina por todo el estado sin caer, sin huecos ni modelos sin textura, con la colisión y las superficies del
  juego.
- Streaming como el juego con la distancia de dibujo al máximo **que permite el juego** (deslizador del menú en 1,8, niebla del
  timecyc), LOD sin popping (02k), sin tirones grandes.
- Hora del día, clima, cielo, niebla, agua, luces nocturnas e interiores como en el GTA SA original.

Un chat por subtarea. **Este chat general** (el que creó la carpeta) coordina: reparte, revisa lo que entregan y
mantiene este README. Para empezar una: *"lee tareas/02_mapa/02X_xxx.md y empieza"*.

## Regla de la categoría
El usuario prueba el mapa **en s&box de verdad a medida que se arma**: desde el paso 1 de la 02e, cada subtarea
que agregue algo visible termina diciendo cómo verlo eligiendo "San Andreas" en la pantalla de mapas.

Comportamiento 1:1 con el juego (qué se carga, cuándo, a qué distancia, con qué luz) portado de gta-reversed y reVC.
Los gráficos pueden mejorar con Source 2 partiendo de los datos del juego; toda mejora o aproximación se marca
`APROXIMACIÓN:` y se consulta si cambia lo que se ve al jugar.

## Subtareas

| Subtarea | Tema | Modelo / esfuerzo | Depende de | Estado |
|---|---|---|---|---|
| [02a](02a_txd.md) | TXD → texturas por `mount://` | sonnet / medium | 01c | Hecha |
| [02b](02b_dff.md) | DFF → modelos + conversión de ejes | opus / high | 02a | Hecha |
| [02c](02c_col.md) | COL → colisión + superficies del juego | sonnet / high | 02b | Hecha |
| [02d](02d_ide_ipl.md) | `gta.dat`, IDE, IPL de texto y binarios, censo del mapa | sonnet / medium | 01c | Hecho |
| [02e](02e_escena_streaming.md) | **Paso 1: San Andreas en la pantalla de mapas de s&box** (escena, spawn, zona provisional). Paso 2: streaming y LOD portados | opus / high | 02b, 02c, 02d, 02f, 02g | Paso 1 hecho y confirmado; paso 2 hecho y probado por script (falta prueba del usuario) |
| [02f](02f_shader_mundo.md) | Shader del mundo (prelight día/noche, alfa) | opus / high | 02b | Hecha |
| [02g](02g_hora_clima_cielo.md) | `timecyc`, hora, clima, cielo, niebla | opus / high | 02f | Hecho (falta comparar con el juego) |
| [02h](02h_agua.md) | Agua (`water.dat`, `CWaterLevel`) | sonnet / high | 02e, 02f | Hecho y probado por script (falta la prueba del usuario: comparar con el juego y nadar) |
| [02i](02i_2dfx_luces.md) | 2DFX: coronas, luces, partículas fijas, `tobj` | sonnet / medium | 02e, 02g | Hecho y probado por script (falta la prueba del usuario; luces puntuales y partículas pendientes) |
| [02j](02j_interiores.md) | Interiores y entradas ENEX | sonnet / medium | 02e | Hecho y probado por script (falta la prueba del usuario; sin vehículos ni peatones de interior) |
| [02k](02k_rendimiento.md) | Rendimiento, **LOD sin popping y distancia máxima del juego** (menú 1,8) | opus / high | 02e, 02f, 02g | Hecha y probada por script (falta la prueba del usuario y medir en el cliente) |
| [02l](02l_vegetacion.md) | Hierba y objetos procedurales | sonnet / medium | 02e, 02c | Hecha |
| [02m](02m_validacion.md) | Validación del mapa completo por zonas | sonnet / medium | 02e, 02f, 02g, 02h | Pendiente |
| [02o](02o_objetos_dinamicos.md) | Objetos dinámicos y rompibles (`object.dat`, Breakable, física de s&box) | opus / high | 02e, 02c, 02k | Hecha (falta prueba del usuario) |
| [02p](02p_texturas_animadas.md) | Texturas animadas (UV anim de los DFF) y objetos `anim` del IDE | sonnet / high | 02b, 02f, 02e | Pendiente |
| [02n](02n_tabla_superficies.md) | Tabla superficies del juego → surfaces de s&box | qwen / low (supervisa sonnet) | 02c, 01f | Hecha (falta compilar en el editor) |

## Orden sugerido
1. 02a y 02d en paralelo (solo necesitan el lector IMG de la 01c).
2. 02b; después 02c y 02f en paralelo.
3. **02e, paso 1: el mapa aparece en la pantalla de mapas de s&box** y se camina por una zona provisional. Desde ahí
   cada subtarea se prueba en el juego real. Después el paso 2 (todo el mapa con streaming y LOD), con 02n cuando
   haga falta.
4. 02g; después 02h, 02i, 02j y 02k en paralelo si no tocan los mismos archivos.
5. 02k primero (popping y distancia); después 02o (no tocar `World/` a la vez). 02p en paralelo (toca el shader: coordinar con la 02f). 02l como pulido y 02m para cerrar el hito.

## Archivos (quién toca qué)
- Biblioteca: `src/GtaSaFormats/Formats/` → `Rw/` y `Txd/` (02a), `Dff/` y `GtaSpace.cs` (02b), `Col/` (02c),
  `Map/` (02d), `Data/` (un archivo por formato de datos: `SurfInfo`, `TimeCyc`, `WaterDat`…).
- Mount: `sbox/gtasa_mount/Code/` → `Textures/`, `Models/`, `Collision/`, `World/` (02e; las 02i, 02j, 02l en
  subcarpetas), `Materials/` + `Assets/shaders/` (02f), `Weather/` (02g), `Water/` (02h).
- Herramienta: `src/GtaSaTool/Program.<Formato>.cs`, uno por subtarea.
- Documentación: `docs/formatos.md` (formatos) y `docs/mapa.md` (cómo está armado el mapa; lo crea la 02e).
