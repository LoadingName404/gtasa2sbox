---
modelo: sonnet
esfuerzo: medium
depende: [01c]
toca: [src/GtaSaFormats/Formats/Txd/, sbox/gtasa_mount/Code/Textures/, src/GtaSaTool/Program.Txd.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02a: TXD → texturas de s&box

## Qué hacer
1. Lector de TXD en la biblioteca: stream RenderWare (chunks, versión RW), Texture Dictionary, Texture Native de PC
   (D3D8/D3D9): DXT1/3/5, 8888, 888, 1555, 565, 4444, PAL8/PAL4 con paleta, mips. Convierte lo raro a BGRA8888.
   El lector de chunks RW lo reutilizará la 02b: déjalo en `Formats/Rw/`.
2. `GtaSaTool txd-export <txd o img:nombre>` → PNG en `extracted/` y `txd-survey`: recorre **todos** los TXD de
   `gta3.img`, `gta_int.img` y `models/*.txd` y cuenta formatos y errores (debe dar cero errores).
3. Mount: cargador de textura por demanda, registrado como `mount://gtasa/txd/<txd>/<textura>.vtex`. Registrar al
   montar solo el índice (nombres), nunca decodificar todo.
4. Probar con `run_csharp` (`Texture.Load`) una DXT, una paletizada y una con mips (ojo: `WithMips` va del mip chico
   al grande, `LECCIONES_NFSC.md` §3.1).

## Referencias
`references/engine/librw/src/d3d/` (rasters de PC), `references/formats/DragonFF/gtaLib/txd.py`,
`references/engine/SanAndreasUnity/Assets/Scripts/Importing/RenderWareStream/`. Validar contra DragonFF o Magic.TXD.

## Estado
- [x] Lector RW + TXD (`Formats/Rw/`, `Formats/Txd/`; validado contra DragonFF con `_scripts/txd_validate.py`)
- [x] `txd-survey` sin errores (3720 TXD, 32 234 texturas, 0 errores)
- [x] Texturas por `mount://` en el editor (DXT1, DXT3, mips, PAL8, BGRX, BGRA; `_scripts/sbox/pasos/textura.cs`)

Pendiente menor: DXT5, 565, 1555, 4444, L8 y PAL4 no existen en la instalación, así que no se probaron. Índice al montar: ≈5,6 s.
