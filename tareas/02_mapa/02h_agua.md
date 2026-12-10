---
modelo: sonnet
esfuerzo: high
depende: [02e, 02f]
toca: [sbox/gtasa_mount/Code/Water/, src/GtaSaFormats/Formats/Data/WaterDat.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02h: agua

## Qué hacer
1. Lector de `water.dat` (cuadrados y triángulos con altura, flujo y ondas por vértice).
2. Port de `CWaterLevel` (render de la malla, olas, nivel en un punto) con textura del juego; color de agua del
   `timecyc` (02g). Mejora gráfica (reflejos, refracción) solo marcada como `APROXIMACIÓN:` y consultada.
3. API "nivel del agua en (x, y)" para futuro (nadar, barcos). Volumen de agua para que el jugador de Sandbox no
   camine por el fondo: decidir con el usuario.

## Referencias
`references/re/gta-reversed/source/game_sa/WaterLevel.cpp`, `Buoyancy.cpp`; `references/engine/reVC/src/render/WaterLevel.cpp`.

## Estado
- [ ] water.dat
- [ ] Agua visible en todo el mapa
