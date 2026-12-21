---
modelo: sonnet
esfuerzo: high
depende: [03b]
toca: [sbox-mounts: RenderWare/Code/RenderWare/Formats/, RenderWare/Code/GTA/Formats/, RenderWare/Code/GTA/GTAMount.Data.cs, RenderWare/Code/RenderWare/Formats/DffFile.cs (SimpleVertex); gtasa2sbox: src/ForkHarness/, _scripts/*_validate.py]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03c: ampliar sus lectores con lo nuestro (PR 1 y PR 2)

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` § 03b: tabla de lectores, decisión y mapa de
archivos.

**Decisión de la 03b:** se quedan **sus** lectores. Los datos de SA son los mismos, así que no se reemplaza ninguno. Se les
agrega lo que tienen los nuestros (`src/GtaSaFormats`, la referencia validada), traducido a su estilo y en inglés. Nada de
esto cambia cómo se ve el mapa, salvo dos cosas: vuelven las 111 instancias que su marca de LOD por nombre ocultaba en SA, y
desaparecen las 166 de los IPL de script.

## PR 1: plugins de RenderWare (`RenderWare/Code/RenderWare/Formats/`)
| Archivo del fork | Qué se agrega | De (nuestro) |
|---|---|---|
| `Chunk.cs` | ids y parseo de: Extra Vert Colour `0x253F2F9`, MatFX `0x120`, reflexión SA `0x253F2FC`, especular SA `0x253F2F6`, UV anim `0x135` y su diccionario `0x2B`, Breakable `0x253F2FD`, colisión `0x253F2FA`, pipeline `0x253F2F3`, right to render `0x1F` | `Formats/Rw/RwChunk.cs`, `Formats/Dff/DffFile.cs` |
| `Geometry.cs` | `NightColors` (12 968 geometrías en SA) | `DffGeometry.ReadNightColors` |
| `Material.cs` | efectos MatFX, reflexión y especular SA, nombres de UV anim | `DffMaterial.cs` |
| `Effect2D.cs` | los 2DFX de todos los tipos (18 795), no solo luces: partículas, enex, cartel, atractor de peds, escalera, cobertura, trigger | `Dff2dEffect.cs` |
| `GTA/Formats/LightEffect.cs` | lo que falta de la luz SA: reflejo, flare, multiplicador de sombra, flags 1 y 2, distancia Z de sombra, offsets | `Dff2dLight` |
| `Breakable.cs` (nuevo) | Breakable PLG (264 geometrías) | `DffBreakable.cs` |
| `DffFile.cs` | colisión incrustada (vehículos), diccionario de UV anim; regla del atómico de objeto del juego (`ObjectAtomic`: último no `_dam`) al lado de su `RenderableAtomics` | `DffFile.cs` |
| `DffFile.cs` (`SimpleVertex`, `MeshUtil.Vertex`) | segundo color de vértice con el prelight nocturno (igual al de día si no hay); los shaders lo ignoran hasta la 03e | `DffModelLoader` (vértice `Night`) |
| `GTA/Formats/ColFile.cs` | grupos de caras (3 612), malla de sombra (578), caja y esfera del modelo, lectura solo de cabeceras (`ScanHeaders`/`ReadBounds`) | `Formats/Col/ColFile.cs` |

## PR 2: datos de GTA (`RenderWare/Code/GTA/`)
| Archivo del fork | Qué se agrega | De (nuestro) |
|---|---|---|
| `Formats/Scripts.cs` (`ItemDefinitions`) | regla de `CFileLoader::LoadObject` (distancia < 4 → forma con nº de objetos), hora de `tobj`, todas las distancias, nombre de `anim`, flags completos; solo SA, III/VC como están | `Formats/Map/IdeFile.cs` |
| `Formats/Scripts.cs` (`ItemPlacements`) | flags completos de la instancia (área, bajo el agua, túnel…), corte en la sección `path` | `Formats/Map/IplFile.cs` |
| `Formats/MapSections.cs` (nuevo) | secciones de IPL `zone`, `cull`, `occl`, `grge`, `enex`, `pick`, `cars`, `jump`, `tcyc`, `auzo` | `IplFile.cs` |
| `Formats/GameDat.cs` (nuevo) | `default.dat` + `gta.dat` (hoy dentro de `GTAMount.Data.Load`) | `Formats/Data/GtaDat.cs` |
| `GTAMount.Data.cs` | orden de los `_stream` de `CIplStore::SetupRelatedIpls` (cada IPL de texto seguido de los suyos); **no** cargar los IPL del IMG que no cuelgan de uno de texto (5 en SA); en SA, LOD **solo por enlace** (la marca por nombre queda para III/VC); el `ObjectData` nuevo en lugar de `LoadObjectDat` | `Formats/Map/MapData.cs` |
| `Formats/TimeCycle.cs` | SA: lectura con el `sscanf` de la CRT (`Scan`) y las 52 columnas; `SunSize` como el juego | `Formats/Data/TimeCyc.cs`, `TextLines.cs` |
| `Formats/WaterData.cs` | polígonos invisibles (bandera), olas, flujo (SA) | `Formats/Data/WaterDat.cs` |
| `Formats/ObjectData.cs` (nuevo) | `object.dat`: columnas de SA y las 11 de III/VC | `Formats/Data/ObjectDat.cs` |
| `Formats/SurfaceInfo.cs` (nuevo) | `surfinfo.dat`, `surfaud.dat`, `surface.dat` (SA) | `Formats/Data/SurfInfo.cs` |
| `Formats/PlantsData.cs` (nuevo) | `plants.dat` y `procobj.dat` (SA) | `Formats/Plants/PlantsDat.cs`, `ProcObjDat.cs` |

Sus cargadores (`ModelLoader`, `TextureLoader`, `WorldLoader`) no cambian salvo para compilar. Lo nuevo se condiciona por
`GameVersion` donde el formato de III/VC es otro.

## Validación (gtasa2sbox)
1. `src/ForkHarness`: agregar al arnés la comparación de cada cosa nueva (colores nocturnos, MatFX, 2DFX de todos los tipos,
   Breakable, grupos de caras, secciones de IPL, timecyc completo, `object.dat`, superficies, plantas) contra `GtaSaFormats`.
   `ForkHarness all` tiene que dar **0 diferencias**. Las únicas aceptadas son las que esperamos: las dos del IDE y el
   timecyc pasan a ser iguales, y el LOD por nombre ya no aparece en SA.
2. Agregar al arnés los comandos que leen los validadores contra la comunidad, con la misma salida que `GtaSaTool`:
   `dff-hash`, `col-hash`, `map-hash`, `txd-hash`, `timecyc-dump --tsv`, `water-dump --tsv`, `objects --tsv`, `breakable-hash`.
   Agregar `--tool fork` a `_scripts/dff_validate.py`, `col_validate.py`, `map_validate.py`, `txd_validate.py`,
   `timecyc_validate.py`, `water_validate.py`, `objectdat_validate.py` y `breakable_validate.py`, y correrlos con los lectores
   del fork.
3. Compilar el fork en el editor: sin errores. Cargar `map mount://gtasa/maps/sanandreas.scene` (con el editor recién abierto:
   ver la fuga en la 03b) y comprobar que el mapa se ve igual que en la 03a, con las 111 instancias de vuelta.

## Criterio
- Toda la instalación de SA se lee sin errores con los lectores del fork y el arnés da 0 diferencias.
- Los validadores de la comunidad pasan con `--tool fork`.
- III y VC compilan y no cambian (si no están instalados, se dice).
- El usuario confirma que el mapa se ve igual que al final de la 03a.

## Estado
- [x] PR 1: plugins de RW (14-12-2026; en el clon, sin commit)
- [x] PR 2: datos de GTA (14-12-2026; en el clon, sin commit)
- [x] Arnés y validadores con `--tool fork`: `ForkHarness all` en 0 diferencias y los 8 validadores en OK (detalle en `docs/fusion_renderware.md` § 03c)
- [ ] Probado en el editor por el usuario (mapa igual que al final de la 03a, con las 111 instancias de vuelta y sin las 166 de script; atributo `Night` del vértice)

III y VC no están instalados: compila todo el fork y se probó su parte con datos sintéticos (`ForkHarness diag-iii-vc`).
