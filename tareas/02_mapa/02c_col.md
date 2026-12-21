---
modelo: sonnet
esfuerzo: high
depende: [02b]
toca: [src/GtaSaFormats/Formats/Col/, src/GtaSaFormats/Formats/Data/SurfInfo.cs, sbox/gtasa_mount/Code/Collision/, src/GtaSaTool/Program.Col.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02c: COL → colisión y superficies

## Qué hacer
1. Lector de COL (COLL, COL2, COL3, y COL4 si aparece): esferas, cajas, malla (vértices comprimidos), material de
   superficie por triángulo, shadow mesh de COL3 (parsear y guardar). Los COL vienen empaquetados en archivos `.col`
   dentro de los IMG, varios modelos por archivo.
2. `surfinfo.dat` → tabla de superficies del juego (y `surfaud.dat` solo parseado, para el futuro).
3. Mount: la colisión va en el **mismo modelo** que el render (`AddCollisionMesh`, un solo lado, ojo con la mano) y
   cada triángulo con un surface de s&box (la tabla la hace la 02n). La superficie **del juego** por triángulo, en una
   tabla propia consultable desde una traza (receta de `LECCIONES_NFSC.md` §4.2). Esferas y cajas: ver si el builder
   tiene primitivas; si no, mallas (`APROXIMACIÓN:`).
4. `col-survey` sin errores sobre todos los IMG.
5. Probar: traza al suelo de un modelo y un jugador de Sandbox parado encima.

## Referencias
`references/re/gta-reversed/source/game_sa/Collision/`, `references/formats/DragonFF/gtaLib/col.py`, SanAndreasUnity `Importing/Collision/`.

## Estado
- [x] Lector COL + surfinfo (`col-survey` 10 161 modelos sin errores; 0 diferencias con DragonFF; `surf-dump`)
- [x] Colisión en el modelo (`DffModelLoader.Build(…, col)`; mallas (A, C, B); cajas y esferas como malla, APROXIMACIÓN)
- [x] Superficie del juego desde una traza (`CollisionSurfaces.FromTrace`). Pendiente de probar a pie con el jugador de Sandbox (02e)
