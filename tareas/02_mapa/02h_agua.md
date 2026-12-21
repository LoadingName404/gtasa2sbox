---
modelo: sonnet
esfuerzo: high
depende: [02e, 02f]
toca: [sbox/gtasa_mount/Code/Water/, src/GtaSaFormats/Formats/Data/WaterDat.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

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
- [x] water.dat (lector `WaterDat.cs`, validado con `_scripts/water_validate.py`)
- [x] Agua visible en todo el mapa (port de `CWaterLevel`, `GtaWater` + `gtasa_water.shader`; probada por script en el editor,
  falta compararla con el juego original)
- [x] API de nivel del agua: `GtaWater.TryGetWaterLevel` y `GameWater.GetWaterLevel`
- [x] Volumen de agua para el jugador de Sandbox (decidido: nadar con el agua de Sandbox; `GtaWaterVolumes`, probado por script; falta prueba del usuario)

Documentación: `docs/agua.md`. Mejoras gráficas (reflejos, refracción): no hechas.
