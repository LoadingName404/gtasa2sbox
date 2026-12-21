---
modelo: opus
esfuerzo: high
depende: [02f]
toca: [sbox/gtasa_mount/Code/Weather/, src/GtaSaFormats/Formats/Data/TimeCyc.cs]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02g: hora, clima, cielo y niebla

## Qué hacer
1. Lector de `timecyc.dat` (y `timecycp.dat` si aplica): por clima y hora, ambiente, sol, cielo arriba/abajo, coronas,
   niebla, distancia lejana, nubes, agua, posfx.
2. Port de `CClock`, `CTimeCycle` (interpolación) y `CWeather` (ciclo de climas por zona). Componente del mount que
   cada cuadro pone: `DirectionalLight` (sol/luna), color y distancia de `Fog`, cielo, mezcla día/noche del shader
   (02f), distancia de dibujo para el streamer (02e).
3. Cielo: gradiente propio (SA no tiene skydome de modelo), sol, luna, estrellas y nubes según el juego.
   Tonemapping global en la escena (sin auto exposición; `LECCIONES_NFSC.md` §3.4).
4. Exponer hora y clima con propiedades editables (`ClientEditable`) para probar en Sandbox.

## Referencias
`references/re/gta-reversed/source/game_sa/TimeCycle.cpp`, `Weather.cpp`, `Clock.cpp`, `Clouds.cpp`, `Coronas.cpp` (sol);
`references/engine/reVC/src/render/Timecycle.cpp`, `Clouds.cpp`.

## Estado
- [x] timecyc leído (2026-12-12): `Formats/Data/TimeCyc.cs`, igual al `sscanf` de la CRT en las 184 filas
  (`_scripts/timecyc_validate.py`); `GtaSaTool timecyc-dump`.
- [x] Hora y clima portados: `CClock`, `CWeather`, `CColourSet`, `CTimeCycle` (con cajas `tcyc`) en
  `Formats/Weather/` (`GtaSaTool timecyc-sim`); componente `GtaTimeOfDay` con hora, minuto, reloj, velocidad y clima
  `ClientEditable` sincronizados desde el host; luz direccional, ambiente del shader del mundo (02f), API de distancia
  de dibujo y LOD para la 02e.
- [x] Cielo y niebla: `gtasa_sky.shader` (degradado, sol con dos coronas, luna, estrellas R*, nubes bajas, arco iris),
  niebla lineal de RW, ZFar, Tonemapping lineal sin autoexposición. Paso `cielo` de la prueba de humo OK y capturas en
  Play (`_scripts/sbox/cielo_capturas.py`). Falta que el usuario lo compare con el juego.
- Pendiente (propuestas en `tareas/README.md`): nubes volumétricas y de abajo, destellos del sol, lluvia/arena/calima,
  túneles, bajo el agua e interiores. Detalle en `docs/cielo_clima.md`.
