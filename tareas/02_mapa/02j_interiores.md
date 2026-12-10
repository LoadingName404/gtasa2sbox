---
modelo: sonnet
esfuerzo: medium
depende: [02e]
toca: [sbox/gtasa_mount/Code/World/Interiors/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02j: interiores y entradas (ENEX)

## Qué hacer
1. `gta_int.img` y las instancias con interior ≠ 0: cargarlas solo cuando el jugador está en ese interior (como el
   juego), no mezcladas con el mundo abierto.
2. Entradas `enex` de las IPL (para que los interiores se puedan recorrer en Sandbox): marcador y teletransporte del jugador de Sandbox al interior y de vuelta, con su
   orientación. Cambio de hora/clima dentro (los interiores usan su propio `timecyc` o luz fija: según el juego).

## Referencias
`references/re/gta-reversed/source/game_sa/EntryExit.cpp`, `EntryExitManager.cpp`, `Interior/`, `Game.cpp` (área actual).

## Estado
- [ ] Interiores separados del mundo
- [ ] Entrar y salir por ENEX
