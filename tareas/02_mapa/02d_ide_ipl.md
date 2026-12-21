---
modelo: sonnet
esfuerzo: medium
depende: [01c]
toca: [src/GtaSaFormats/Formats/Map/, src/GtaSaFormats/Formats/Data/GtaDat.cs, src/GtaSaTool/Program.Map.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02d: gta.dat, IDE e IPL (qué hay y dónde)

## Qué hacer
1. `gta.dat` (y `default.dat`): lista de IDE, IPL, IMG, COL y TXD que carga el juego, en su orden. **Es la fuente
   de qué se carga**: nada de listas a mano.
2. IDE: `objs`, `tobj` (con horas), `anim`, `txdp` (padres de TXD), `2dfx` y lo demás que aparezca (las secciones de
   peds/cars se leen pero no se usan todavía). Por modelo: nombre, TXD, distancia de dibujo, flags.
3. IPL de texto (`data/maps/**.ipl`: `inst`, `cull`, `zone`, `grge`, `enex`, `pick`, `jump`, `tcyc`, `auzo`,
   `mult`, `cars`, `occl`) y binarios `bnry` (los `*_stream*.ipl` dentro de `gta3.img`), con el enlace LOD
   (`lodIndex`) y el interior de cada instancia.
4. `GtaSaTool map-census`: total de instancias, modelos sin DFF/TXD, instancias sin modelo, cadenas LOD rotas.
   Validar el número de instancias contra DragonFF `map.py` o SanAndreasUnity.
5. API para la 02e: lista de instancias (posición, rotación cuaternión, modelo, LOD, interior) en ejes del juego.

## Referencias
`references/re/gta-reversed/source/game_sa/FileLoader.cpp`, `IplStore.cpp`, `tBinaryIplFile.h`, `Models/`; SanAndreasUnity `Importing/Items/`.

## Estado
- [x] gta.dat + IDE + IPL texto + binario (`Formats/Data/GtaDat.cs`, `Formats/Map/`; `docs/formatos.md` → "gta.dat, IDE e IPL")
- [x] `map-census` limpio y validado (50 769 instancias, 0 problemas; `_scripts/map_validate.py`: 294 archivos = DragonFF)
- [x] API para la 02e: `MapData.Load( IGameFiles )` → `Instances` con `Def` y `Lod` global
- Pendiente de la 02e: comprobar sobre el mapa el sentido de `RotationGame` (conjugado del cuaternión del archivo) y escribir `IGameFiles` para el mount.
