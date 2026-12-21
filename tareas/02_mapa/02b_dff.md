---
modelo: opus
esfuerzo: high
depende: [02a]
toca: [src/GtaSaFormats/Formats/Dff/, src/GtaSaFormats/Formats/GtaSpace.cs, sbox/gtasa_mount/Code/Models/, sbox/gtasa_mount/Code/GtaSpaceSbox.cs, src/GtaSaTool/Program.Dff.cs]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02b: DFF → modelos (objetos del mapa)

## Qué hacer
1. Lector DFF: Clump, Frame List, Geometry List (triángulos, UV, normales, prelight), Material List (textura, color,
   flags), Atomics, y las extensiones de SA que importan para el mapa: Night Vertex Colors (prelight nocturno), 2DFX
   (solo parsear; lo usa la 02i), Material Effects/Reflection/Specular (parsear y guardar). Bin Mesh PLG (tristrips).
   Las extensiones que no se usen todavía: leer y saltar sin error.
2. **Ejes y unidades** (regla 7): verificar la mano y el sentido de los ejes de GTA contra s&box y escribir la
   conversión en un único lugar (`GtaSpace` en la biblioteca = constantes; `GtaSpaceSbox` en el mount = conversión).
   Ojo con el orden de triángulos al cambiar de mano (`LECCIONES_NFSC.md` §3.2).
3. Mount: `mount://gtasa/models/<modelo>.vmdl`, armado con `Model.Builder` al pedirlo (vértice con `Color` = prelight
   de día y `TexCoord(n)` = prelight de noche para la 02f), bounds calculados a mano, material provisional (`complex`
   o un shader mínimo) hasta la 02f. TXD del modelo según el IDE (02d); mientras tanto, por nombre.
4. `GtaSaTool dff-survey` sobre todos los DFF de los IMG: cero errores, conteo de extensiones encontradas.
5. Probar en el editor: un edificio, un objeto con alfa y un árbol.

## Referencias
`references/engine/librw/src/` (geometry, plugins), `references/formats/DragonFF/gtaLib/dff.py`,
`references/re/gta-reversed/source/game_sa/RenderWare/`, `Models/`, `Fx/` (2DFX). Validar vértices y triángulos contra DragonFF.

## Estado
Hecha el 2026-12-10.
- [x] Lector DFF (`src/GtaSaFormats/Formats/Dff/`): Clump, Frame List (nombres, HAnim), Geometry List (prelight, UV,
  triángulos, normales, morph targets), Material List (textura, máscara, color, surface props, reutilizados), atómicos
  (Pipeline Set, Right To Render, MatFX), Bin Mesh (tiras y listas), prelight nocturno, 2DFX (todos los tipos de la
  instalación decodificados), MatFX, reflexión y especular de SA, UV anim, Breakable y colisión incrustada (crudos). El
  resto se cuenta y se salta. Regla del juego para el atómico de un objeto (`DffFile.ObjectAtomic`).
- [x] Conversión de ejes verificada: los dos espacios son dextrógiros con Z arriba y cara frontal antihoraria (medido en
  1,56 M triángulos con normales; cartel legible en el editor) → solo escala. `GtaSpace` (constantes) y
  `sbox/gtasa_mount/Code/GtaSpaceSbox.cs` (conversión).
- [x] `dff-survey` sin errores: 15 347 DFF, 0 errores, conteo de extensiones (`docs/formatos.md`). Validado contra DragonFF
  (`_scripts/dff_validate.py`): 2 562 DFF, 54 289 campos iguales, 0 distintos.
- [x] Modelos por `mount://gtasa/models/<modelo>.vmdl` (14 876, registro en 17 ms), `Model.Builder`, una malla por
  material, prelight de día en `Color` y de noche en `TexCoord(4)`, límites a mano. Material provisional `complex` hasta
  la 02f; TXD por nombre hasta la 02d.
- [x] Probado en el editor por script: `skyscrapper_sfs` (edificio), `alpha_fence` (alfa), `tree_hipoly10` (árbol) con
  mallas y cajas exactas (`_scripts/sbox/pasos/modelo.cs`); capturas en `extracted/capturas/02b_*.png`; 300 modelos
  sin error. **Falta que el usuario lo mire a ojo** (ver "Qué probar").

### Qué probar (usuario)
En el editor, con el mount montado, arrastrar a la escena (o crear un `ModelRenderer` con) estos modelos y compararlos
con el juego: `mount://gtasa/models/skyscrapper_sfs.vmdl` (rascacielos de San Fierro), `desn2_ammun.vmdl` (Ammu-Nation de
Bone County: el cartel debe leerse), `tree_hipoly10.vmdl`, `alpha_fence.vmdl`. Forma, tamaño, texturas y orientación
deben coincidir; **la luz no** (sin luz horneada hasta la 02f) y los árboles se ven de un solo lado (culling, 02f).

### Para otras tareas
- 02c: la colisión incrustada de los vehículos está en `DffFile.CollisionData` (214 DFF).
- 02d/02e: pasar el TXD del IDE a `DffModelLoader` (hoy `null` = por nombre) y su TXD padre; modelos `_dam` con
  `DffModelLoader.Build( dff, modelo, txd, damaged: true )`; objetos `anim` del IDE son clumps con jerarquía (no hecho).
- 02f: el vértice trae prelight de día (`Color`) y de noche (`TexCoord(4)`); falta el flag de culling del IDE, el alfa del
  juego, MatFX/reflexión y el 2º juego UV.
- 02i: `DffGeometry.Effects2d` (luces, partículas, carteles, EnEx…) en el espacio del modelo.
