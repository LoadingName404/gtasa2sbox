---
modelo: sonnet
esfuerzo: medium
depende: []
toca: [src/GtaSaFormats/Formats/Img/, src/GtaSaTool/Program.Img.cs, docs/formatos.md]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 01c: lector IMG (v2) y GtaSaTool

## Qué hacer
1. Leer la documentación del formato (GTAMods wiki, "IMG archive"; `references/`). SA usa `VER2`: cabecera +
   directorio de entradas de 32 bytes (offset y tamaño en sectores de 2048 B, nombre de 24 bytes).
2. `ImgArchive` en la biblioteca: abre un `Stream`, lista entradas, lee una entrada por nombre sin cargar el archivo
   entero (para el mount: `BaseFileSystem.OpenRead`).
3. `GtaSaTool img-list <ruta.img>` y `img-extract <ruta.img> <nombre> <salida en extracted/>`.
4. Validar contra una herramienta de la comunidad: mismo número de entradas y mismos nombres/tamaños en
   `gta3.img`, `gta_int.img`, `player.img`, `anim/anim.img`.
5. Anotar en `docs/formatos.md`.

## Estado
- [x] Lector (`ImgArchive`)
- [x] Herramienta (`img-list`, `img-extract`)
- [x] Validado (contra DragonFF, 6 IMG; ver `docs/formatos.md`)

## Notas
- `gta3.img` de Steam y de la copia con mods pesan lo mismo; compara también sus listados (dato para la duda 2 de
  la BITACORA: qué cambió Steam respecto de 1.0).
- Referencias: `references/engine/SanAndreasUnity/Assets/Scripts/Importing/Archive/`, `references/engine/librw`,
  `references/re/gta-reversed/source/game_sa/CdStreamInfo.cpp` y `Streaming.cpp` (cómo lo lee el juego).
