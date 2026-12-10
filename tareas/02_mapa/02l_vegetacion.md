---
modelo: sonnet
esfuerzo: medium
depende: [02e, 02c]
toca: [sbox/gtasa_mount/Code/World/Plants/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02l: vegetación procedural y objetos procedurales

## Qué hacer
1. `plants.dat` + `procobj.dat` + `models/grass/`: hierba y plantas por superficie de colisión (usa la superficie
   del juego de la 02c). Port de `CPlantMgr`/`CProcObjectMan`/`CGrassRenderer`.
2. Densidad según la opción gráfica (02k).

## Referencias
`references/re/gta-reversed/source/game_sa/PlantMgr.cpp`, `PlantSurfPropMgr.cpp`, `GrassRenderer.cpp`, `Plant/`.

## Estado
- [ ] Hierba y plantas
