# Referencias y herramientas de la comunidad

Revisado el 2026-12-10 contra la API de GitHub (estrellas, último push, licencia). Fuente inicial:
`research/perplexity_referencias.md` (Perplexity verificó solo 3 entradas; el resto se comprobó aquí).
Se clonan con `bash _scripts/clone_all.sh` en `references/` (sin versionar, **no se modifican**).

## Repos a clonar

| Carpeta | Repo | Último push | Licencia | Para qué |
|---|---|---|---|---|
| `re/gta-reversed` | [gta-reversed/gta-reversed](https://github.com/gta-reversed/gta-reversed) | 2026-12-04 | sin licencia | **Fuente principal para portar 1:1.** C++ reversado de SA 1.0 US en `source/game_sa/`: `Entity/Vehicle/Automobile.cpp`, `cHandlingDataMgr.cpp`, `Handling/`, `Streaming.cpp`, `IplStore.cpp`, `FileLoader.cpp`, `TimeCycle.cpp`, `Weather.cpp`, `WaterLevel.cpp`, `Coronas.cpp`, `VisibilityPlugins.cpp`, `TxdStore.cpp`, `Collision/`, `Animation/`, `Audio/`, `Tasks/`, `tBinaryIplFile.h`. Sin licencia: leer y portar la lógica, no copiar archivos. |
| `re/plugin-sdk` | [DK22Pac/plugin-sdk](https://github.com/DK22Pac/plugin-sdk) | 2026-09-08 | Zlib | Estructuras y direcciones de 1.0 US; complementa a gta-reversed para Ghidra. |
| `engine/SanAndreasUnity` | [in0finite/SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity) | 2023-06-16 | MIT | **Lectores en C#** que cargan una instalación real: `Assets/Scripts/Importing/` (`Archive` = IMG, `RenderWareStream` = DFF/TXD, `Collision`, `Items` = IDE/IPL, `Animation` = IFP, `Audio`, `Paths`, `Vehicles`, `Weapons`, `GXT`). El más cercano a lo nuestro; inactivo, pero los formatos no cambian. Submódulos no necesarios. |
| `engine/librw` | [aap/librw](https://github.com/aap/librw) | 2026-08-26 | MIT | RenderWare reimplementado: referencia definitiva de chunks RW, TXD (rasters PC, paletas), geometría, skin, HAnim, plugins de Rockstar. |
| `engine/openrw` | [rwengine/openrw](https://github.com/rwengine/openrw) | 2025-06-18 | GPL-3.0 | Recreación de GTA III; cargadores de IMG/DFF/TXD/COL/IDE/IPL de la misma familia del motor. Solo lectura (GPL: no copiar código). |
| `engine/re3` | [Cai1Hsu/re3](https://github.com/Cai1Hsu/re3) rama `main` (espejo de GTAmodding/re3) | 2021-02-24 | — | GTA III reversado y completo (`src/`). Misma familia del motor: `vehicles/HandlingMgr.cpp`, `Automobile.cpp`, `core/Streaming.cpp`, `FileLoader.cpp`, `render/Timecycle.cpp`, `animation/`. Complementa a gta-reversed donde SA aún no está reversado. **Clonado 2026-12-10.** |
| `engine/reVC` | mismo espejo, rama `miami` | 2022-07-29 | — | Vice City reversado: el más cercano a SA de los dos (`vehicles/Bike.cpp`, `Heli`, `Plane`). **Clonado 2026-12-10.** |
| `formats/DragonFF` | [Parik27/DragonFF](https://github.com/Parik27/DragonFF) | 2026-12-05 | GPL-3.0 | Add-on de Blender, muy activo: `dff.py`, `txd.py`, `col.py`, `map.py`, extensiones SA (night colors, 2DFX, materiales de reflejo/especular). Validar DFF/COL. |
| `formats/io_scene_gta_ifp` | [Psycrow101/io_scene_gta_ifp](https://github.com/Psycrow101/io_scene_gta_ifp) | 2026-04-20 | — | Lector IFP (ANP3 de SA). Validar animaciones. |
| `formats/RWKit` | [DepsCian/RWKit](https://github.com/DepsCian/RWKit) | 2026-12-07 | GPL-3.0 | Parsers TypeScript de DFF, TXD, IFP y `effects.fxp`. Segunda opinión, sobre todo para FXP. |
| `misc/SilentPatch` | [CookiePLMonster/SilentPatch](https://github.com/CookiePLMonster/SilentPatch) | 2026-09-01 | MIT | Lista de bugs del SA original y su arreglo: decidir cuáles portar tal cual (1:1) y cuáles corregir (APROXIMACIÓN). |
| `misc/sbox-mounts-renderware` | [Facepunch/sbox-mounts, rama `renderware`](https://github.com/Facepunch/sbox-mounts/tree/renderware) | 2026-11-22 | **sin licencia: leer, no copiar** | Mount oficial a medio hacer de GTA III/VC/SA (Facepunch). Mismo ident `gtasa`. Sin streaming, hora fija; tiene peds y vehículos con esqueleto, animaciones y sonido. Comparar antes de las fases de peds y vehículos y para contribuir. |

Ya disponibles en local (no clonar): `C:\Users\wilia\proyectos\sbox-public` y
`C:\Users\wilia\proyectos\nfsc2sbox\references\sbox\sbox-mounts` (mounts oficiales de Facepunch).

## Descartados

- **re3 / reVC originales** (`GTAmodding/re3`): bloqueados en GitHub por la DMCA de Take-Two. Se usa el espejo de
  arriba, con permiso del usuario (2026-12-10). Solo lectura y como referencia, igual que gta-reversed: no se
  redistribuye ni se copia código tal cual. La rama `lcs` (reLCS) no se clonó.
- `aap/rwtools`: archivado en 2015, reemplazado por librw.
- Forks de gta-reversed (MaCochet, plakapenka, etc.): copias viejas; usar el principal.
- `DepsCian/rw-parser-rs`, `Lime-blur/rwparser`, `tmfksoft/ifp-reader`: pequeños; solo si hace falta una tercera opinión.

## Herramientas binarias (no descargar sin preguntar al usuario)

| Herramienta | Dónde | Para validar |
|---|---|---|
| Magic.TXD | GTAForums / fuente en [FrannDzs/Magic.TXD](https://github.com/FrannDzs/Magic.TXD) (sin releases verificados) | TXD |
| fastman92 IMG Console / Alci's IMG Editor | GTAForums | IMG (listado y tamaños) |
| RW Analyze | GTAForums | Árbol de chunks de DFF/TXD |
| Coll Editor II | GTAForums | COL |
| SAAT (San Andreas Audio Toolkit) | GTAForums | Bancos SFX y streams |

Ninguna se verificó contra malware ni se descargó. Para la mayoría de las validaciones alcanza con comparar contra
DragonFF/librw/SanAndreasUnity, sin binarios.

## Documentación (web, no se clona)

- GTAMods wiki (`gtamods.com/wiki`): IMG, RenderWare binary stream, TXD, DFF y sus plugins, COL, IDE, IPL, IFP,
  `handling.cfg`, `timecyc.dat`, `carcols.dat`, `weapon.dat`, `surfinfo.dat`, `water.dat`.
- GTAForums, sección de modding de SA.

## Sobre los ejecutables

- gta-reversed exige el **"Compact exe" de 5 189 632 bytes**, distinto del 1.0 US de 14 383 616 bytes que hay en la
  copia con mods. Para **Ghidra** basta el 1.0 US si las direcciones coinciden con las de gta-reversed/plugin-sdk
  (verificar con unas cuantas funciones conocidas, tarea 04). No hace falta ejecutar la DLL de gta-reversed.
