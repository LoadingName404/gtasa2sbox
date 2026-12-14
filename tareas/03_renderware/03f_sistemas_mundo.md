---
modelo: sonnet
esfuerzo: high
depende: [03d, 03e]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/ (subcarpetas por sistema)]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 03f: agua, luces, interiores, vegetación y objetos

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md`. **La 03b puede haber reescrito o dividido
esta tarea**: manda lo que diga ella.

## Qué hacer (borrador), un sistema a la vez y que el usuario lo pruebe antes del siguiente
1. **Agua.** Comparar nuestro `GtaWater` y su shader (02h) con su `WorldLoader.Water`. Quedarse con el mejor o
   combinarlos. Mantener los volúmenes de nado.
2. **Luces 2DFX.** Comparar nuestras coronas, luces y `ModelLights` (02i) con su `LightEffect` y `Effect2D`.
3. **Interiores ENEX** (02j). Es solo nuestro.
4. **Vegetación** (02l: `plants.dat`, `procobj.dat`). Es solo nuestro.
5. **Objetos dinámicos y rompibles** (02o: `object.dat`, Breakable, física de s&box). Es solo nuestro.

## Criterio
Cada sistema se ve y se comporta como en gtasa2sbox, con el visto bueno del usuario.

## Estado
- [ ] Agua
- [ ] Luces 2DFX
- [ ] Interiores
- [ ] Vegetación
- [ ] Objetos dinámicos
