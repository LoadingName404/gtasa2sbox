---
modelo: sonnet
esfuerzo: medium
depende: [02e]
toca: [sbox/gtasa_mount/Code/World/Interiors/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02j: interiores y entradas (ENEX)

## Qué hacer
1. `gta_int.img` y las instancias con interior ≠ 0: cargarlas solo cuando el jugador está en ese interior (como el
   juego), no mezcladas con el mundo abierto.
2. Entradas `enex` de las IPL (para que los interiores se puedan recorrer en Sandbox): marcador y teletransporte del jugador de Sandbox al interior y de vuelta, con su
   orientación. Cambio de hora/clima dentro (los interiores usan su propio `timecyc` o luz fija: según el juego).

## Referencias
`references/re/gta-reversed/source/game_sa/EntryExit.cpp`, `EntryExitManager.cpp`, `Interior/`, `Game.cpp` (área actual).

## Estado
- [x] Interiores separados del mundo: `WorldLayout` por área y `GtaWorldStreamer.SwitchAreaAsync` (probado en Play: casa de CJ, Ammu-Nation, Burger Shot, comisaría, bar)
- [x] Entrar y salir por ENEX: `GtaInteriors` (marcadores, pisar la entrada, fundido, teletransporte con rumbo, cielo/color extra). Probado por script, falta la prueba del usuario.

Documentación: `docs/interiores.md`. Cómo probar: elegir "San Andreas", ir a la casa de CJ (frente al spawn) y pisar la puerta; también
`gtasa_enex AMMUN1` en la consola. Comparar con el juego original: posición y rumbo de llegada, luz del interior, que la salida vuelva a la puerta correcta.
Pendiente: caminar a la puerta/abrirla, vehículos, peatones de interior, nombre de la zona, referencia del alpha test en interiores, 2DFX `enex`.
