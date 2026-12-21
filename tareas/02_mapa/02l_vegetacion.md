---
modelo: sonnet
esfuerzo: medium
depende: [02e, 02c]
toca: [sbox/gtasa_mount/Code/World/Plants/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02l: vegetación procedural y objetos procedurales

## Qué hacer
1. `plants.dat` + `procobj.dat` + `models/grass/`: hierba y plantas por superficie de colisión (usa la superficie
   del juego de la 02c). Port de `CPlantMgr`/`CProcObjectMan`/`CGrassRenderer`.
2. Densidad según la opción gráfica (02k).

## Referencias
`references/re/gta-reversed/source/game_sa/PlantMgr.cpp`, `PlantSurfPropMgr.cpp`, `GrassRenderer.cpp`, `Plant/`.

## Estado
- [x] Lectores plants.dat / procobj.dat, lógica de CPlantMgr/CGrassRenderer/ProcObject (src/GtaSaFormats/Formats/Plants/), `GtaSaTool plants-census`
- [x] Objetos procedurales (anillo 80–100 m) creados en Play (23–88 por zona)
- [x] Hierba visible en Play con recorte por alfa y luz levantada (aproximaciones en `docs/vegetacion.md`)
- [x] Opciones gráficas (02k): descartadas por decisión del usuario; calidad fija en Alta
- [x] Documentación: `docs/vegetacion.md`, BITACORA

**Qué probar:** en Grove Street (césped frente a las casas) y en el desierto (Bone County, objetos tipo sand_combush) debe verse hierba y matorrales; compara con el juego: allí la hierba es más tenue y translúcida (aquí es opaca).
