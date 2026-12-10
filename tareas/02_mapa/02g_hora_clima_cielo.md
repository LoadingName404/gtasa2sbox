---
modelo: opus
esfuerzo: high
depende: [02f]
toca: [sbox/gtasa_mount/Code/Weather/, src/GtaSaFormats/Formats/Data/TimeCyc.cs]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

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
- [ ] timecyc leído
- [ ] Hora y clima portados
- [ ] Cielo y niebla
