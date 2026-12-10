# BITÁCORA técnica

Estado técnico por sistema. Cada chat edita solo su sección, con cambios pequeños.

## Instalaciones de GTA SA (revisado 2026-12-10, solo lectura)

| | Steam (principal) | Copia con mods |
|---|---|---|
| Ruta | `E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas` | `E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas` |
| AppID / build | 12120 / buildid 459558 (`appmanifest_12120.acf`) | — |
| Ejecutable | `gta-sa.exe` 5 971 456 B (versión Steam nueva) | `gta-sa.exe` igual + `gta_sa.exe` 14 383 616 B (md5 `2b5066bd4097ac2944ce6a9cf8fe5677`, probable 1.0 US por downgrader, verificar) + `gta_sa.pdb` (origen desconocido, verificar) |
| `models/gta3.img` | 937 680 896 B, cabecera `VER2` | mismo tamaño |
| `models/gta_int.img` | 150 024 192 B | idéntico (md5) |
| `models/player.img`, `cutscene.img` | 66 738 176 / 26 947 584 B | mismos tamaños |
| `anim/` | `anim.img` 10 688 512, `cuts.img` 270 096 384, `ped.ifp` 1 433 248 | idénticos |
| `audio/streams` | AA ADVERTS AMBIENCE BEATS CH CO CR CUTSCENE DS HC MH MR NJ RE RG TK | solo AA AMBIENCE BEATS CUTSCENE (radios quitadas) |
| Mods | — | modloader (`modloader/`), CLEO, `_noDEP.asi`, CrashInfo, "Essentials Pack" |

- `data/handling.cfg`, `vehicles.ide`, `peds.ide`, `timecyc.dat`, `gta.dat`, `carcols.dat`, `weapon.dat`: **idénticos
  (md5)** en las dos. Los mods de la segunda van por modloader, así que sus archivos base son los de Steam.
- Conclusión: el mount apunta a la de **Steam** (AppID 12120, sin junction). La copia con mods sirve para Ghidra
  (`gta_sa.exe` 1.0) y para comparar en juego.

## Mount (`sbox/gtasa_mount`)

Esqueleto creado el 2026-12-10: `.sbproj` tipo `mount`, `GtaSaMount` (ident `gtasa`, AppID 12120, comprueba
`models/gta3.img`, registra en el log qué ejecutable encontró). Todavía no registra recursos. Montado por la prueba de humo el 2026-12-10 (engine 26.12.08a): `instalado=True montado=True`.

## Biblioteca de formatos (`src/GtaSaFormats`)

Proyecto creado el 2026-12-10. **IMG v2 hecho** (`Formats/Img/ImgArchive.cs`, validado contra DragonFF en 6 IMG; `GtaSaTool img-list/img-extract`; ver `docs/formatos.md`). Orden previsto: IMG (01c, hecho) → TXD (02a, hecho) → DFF (02b, hecho) → COL (02c, hecho) → gta.dat/IDE/IPL
(02d, hecho) → timecyc, water.dat… (02g, 02h). Vehículos, IFP y audio, en categorías posteriores.

## Texturas / TXD (tarea 02a)

Hecho el 2026-12-10 (`docs/formatos.md`). Lector RW+TXD en `Formats/Rw/` y `Formats/Txd/` (D3D8/D3D9: DXT1/2/3/4/5, 8888, 888,
565, 1555, 555, 4444, L8, A8L8, PAL8, PAL4). `txd-survey`: 3720 TXD, 32 234 texturas, 0 errores. Validado contra DragonFF (2 337
mips iguales). Mount: `mount://gtasa/txd/<txd>/<textura>.vtex` por demanda; índice de 32 229 texturas al montar (~5,6 s). Probado en
el editor con DXT1/DXT3/PAL8/mips/BGRX/BGRA (`_scripts/sbox/pasos/textura.cs`). Lo que la instalación no tiene (DXT5, 565, 1555,
4444, L8, PAL4) no se probó. Los mips DXT de menos de 4 px vienen con tamaño 0 y se descartan.

## Modelos / DFF y ejes (tarea 02b)

Hecho el 2026-12-10 (`docs/formatos.md` → DFF y Ejes). Lector en `Formats/Dff/` (Clump, frames, geometrías, materiales,
atómicos; Bin Mesh, prelight nocturno, 2DFX decodificado, MatFX, reflexión/especular, UV anim; el resto se cuenta y se salta).
`dff-survey`: 15 347 DFF, 0 errores. Validado contra DragonFF: 2 562 DFF, 54 289 campos iguales, 0 distintos
(`_scripts/dff_validate.py`). **Ejes verificados:** GTA y s&box son dextrógiros con Z arriba y cara frontal antihoraria →
solo escala metros→pulgadas (`GtaSpace` / `GtaSpaceSbox`), sin invertir triángulos. Mount:
`mount://gtasa/models/<modelo>.vmdl` (14 876 en 17 ms), regla del juego para objetos (último atómico no `_dam`, sin su
frame), prelight de día en `Color` y de noche en `TexCoord(4)`. Material **provisional** `complex` (sin luz horneada) hasta
la 02f; TXD por nombre hasta que la 02d dé el del IDE. Probado en el editor (edificio, reja con alfa, árbol, cartel legible;
300 modelos sin error). APROXIMACIONES: normales suaves calculadas cuando el DFF no las trae; alpha test 0,5; TXD por nombre.

## Colisión / COL y superficies (tarea 02c)

Hecho el 2026-12-10 (`docs/formatos.md` → COL y Superficies del juego). Lector en `Formats/Col/ColFile.cs` (COLL, COL2, COL3,
COL4; esferas, cajas, malla con vértices comprimidos, superficie por triángulo, grupos de caras, malla de sombra; las
líneas se saltan) y `Formats/Data/SurfInfo.cs` (`surfinfo.dat` 179 filas, `surfaud.dat`, `surface.dat`; ids = `eSurfaceType`
con la tabla de nombres fija del ejecutable). `col-survey`: 253 archivos, 10 161 modelos, 0 errores, todos los materiales
dentro de 0..178. Validado contra DragonFF: 10 161 modelos, 0 distintos (`_scripts/col_validate.py`). **Las caras de COL son
horarias** vista desde la normal (581 148 arriba vs 53 028 abajo) → el mount las emite (A, C, B) (`GtaSpace.ColFrontFaceCounterClockwise`).
`models/coll/peds.col` no es colisión (señuelo de `ValidateVersion`): se salta. Mount: `ColIndex` (10 161 colisiones + 179
superficies en 72 ms), la colisión va en el mismo `Model` (`DffModelLoader.Build(…, col)`), cada triángulo con su superficie del
juego consultable con `CollisionSurfaces.FromTrace( tr )`. Probado en el editor (`pasos/colision.cs`): trazas al suelo con la
altura y superficie del COL (terreno, suelo con cajas, cajas, esferas), un solo lado, esferas físicas apoyadas.
APROXIMACIONES: esferas como icosfera inscrita de 80 triángulos; cajas y esferas como malla (el builder no da superficie por
primitiva); líneas de COL2+ sin leer. `SurfaceMap.Sbox(nombreGta)` es el contrato con la 02n (hoy todo `default`).

## gta.dat, IDE e IPL (tarea 02d)

Hecho el 2026-12-10 (`docs/formatos.md` → gta.dat, IDE e IPL). `Formats/Data/GtaDat.cs` + `Formats/Map/` (`IdeFile`, `IplFile`
texto y binario `bnry`, `MapData.Load( IGameFiles )`). Orden del juego: `default.dat` y `gta.dat`; cada IPL de texto seguido de sus
`<nombre>_stream*.ipl` de `gta3.img`; el `lod` de una instancia indexa la lista de `inst` del IPL de texto. `map-census` (0,4 s):
**50 769 instancias** (9 268 texto + 41 501 en 185 binarios), 14 045 objs + 160 tobj + 54 anim, 0 instancias sin modelo, 0 sin
DFF/TXD, 0 LOD rotos. Validado contra DragonFF (`_scripts/map_validate.py`): 294 archivos, 0 diferencias. Los IPL `paths*.ipl` se
cortan en su sección `path` como el juego; garajes sin nombre se descartan como el juego (2 en `SFe.ipl`). `cars/peds/weap/hier` del
IDE y `2dfx` quedan como filas crudas. **Rotación:** `RotationFile` es el cuaternión inverso; `RotationGame` = conjugado (derivado de
`LoadObjectInstance`; falta verlo sobre el mapa en la 02e). No hay `IGameFiles` del mount todavía (lo escribe la 02e).

## Referencias (tarea 01)

11 repos clonados el 2026-12-10 en `references/` (`docs/referencias.md`); re3/reVC desde un espejo, con permiso del usuario. gta-reversed pide el exe
"Compact" de 5 189 632 B, que no tenemos; para Ghidra se usa el 1.0 US HOODLUM de 14 383 616 B (01d).

## Ghidra (tarea 01d)

Hecho el 2026-12-10 (`docs/ghidra.md`). `gta_sa.exe` de la copia con mods = **1.0 US HOODLUM** (firmas de
plugin-sdk; md5 `2b5066bd…5677`), copiado a `ghidra/bin/`. Las direcciones de gta-reversed valen tal cual. El
`gta_sa.pdb` no es de Rockstar: 38 084 símbolos públicos de una base de IDA de la comunidad (probablemente de
CrashInfo), sin tipos. Nombres = PDB + gta-reversed (gana gta-reversed). Proyecto `ghidra/project/gtasa.gpr`;
volcado `re/gtasa_decomp/` con 29 778 funciones (19 388 con nombre) + 821 thunks en `index.tsv`. Sin tipos de
clases importados: los campos salen como offsets.

## Herramientas

| Herramienta | Para qué | Cómo regenerar |
|---|---|---|
| `src/GtaSaTool` | Volcar y validar formatos | `dotnet build src/GtaSaTool -c Release` |
| `_scripts/sbox/smoke_test.py` | Prueba de humo: se conecta al editor abierto (`sbox/sbox_project_base`) o abre uno, monta `gtasa` y lista avisos. Pasos en `_scripts/sbox/pasos/*.cs` (textura 02a: hecho, modelo 02b: hecho, colisión 02c: hecho, zona 02e, captura: aún PENDIENTE). Log en `_scripts/sbox/logs/` | `python -I _scripts/sbox/smoke_test.py [--play] [--solo montar] [--lista]` tras cada update de s&box |
| `_scripts/ghidra/gtasa_decomp.py` | Ghidra headless de `gta_sa.exe`: `func <regex>` imprime el decompilado; `disasm`; `export`; `build` | `python -I _scripts/ghidra/gtasa_decomp.py build` (≈6 min; ver `docs/ghidra.md`) |
| `_scripts/dff_validate.py` | Compara `dff-hash` con DragonFF (MD5 por geometría) | `python -I _scripts/dff_validate.py [N]` (tras compilar `GtaSaTool`) |
| `_scripts/col_validate.py` | Compara `col-hash` con DragonFF (MD5 por bloque de cada modelo COL) | `python -I _scripts/col_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/map_validate.py` | Compara `map-hash` (IDE/IPL) con DragonFF: nº y MD5 de instancias y definiciones por archivo | `python -I _scripts/map_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/txd_validate.py` | Compara `txd-hash` con DragonFF (MD5 por mip) | `python -I _scripts/txd_validate.py` (tras compilar `GtaSaTool`) |
| `_scripts/link_formats.bat` | Junction `Code/Formats` → `src/GtaSaFormats/Formats` | ejecutarlo una vez |

## Dudas abiertas / pendientes

1. ~~¿El `gta_sa.exe` de 14 MB es 1.0 US y coinciden las direcciones de gta-reversed?~~ Sí: 1.0 US HOODLUM, las
   direcciones coinciden (01d, `docs/ghidra.md`).
1b. Ghidra: importar los tipos de gta-reversed/plugin-sdk (clases con offsets) para que los campos no salgan como
   `this + 0x128`. Pendiente si hace falta al portar.
2. ¿Qué cambió la versión de Steam actual en `gta3.img` respecto a 1.0 (modelos, IPL binarios)? Los listados de Steam y de la copia con mods son idénticos (01c); falta un `gta3.img` 1.0 real o comparar contenidos.
3. ¿Formato de `audio/sfx` y `audio/streams` en la versión de Steam (OGG en streams)? Verificar.
4. (02b) Modelos que no son de objeto (vehículos, peds, objetos `anim` del IDE) son clumps con jerarquía: hoy el mount
   arma solo el atómico de objeto. Pendiente para sus fases (y la 02e para los `anim` del mapa). Los modelos `_dam`
   (206 DFF) no se registran todavía: `DffModelLoader.Build( …, damaged: true )` existe para quien los necesite.
5. (02b → 02f) Cosas del render que el lector ya entrega y faltan en el shader: prelight día/noche, flag del IDE de "sin
   culling de caras traseras" (árboles y rejas se ven de un solo lado), alfa y orden de dibujo del juego, reflexión/MatFX,
   2º juego UV (2 389 geometrías; no se sube al vértice todavía).
6. (02c) Colisión de vehículos: 214 DFF la traen incrustada (extensión `col` del clump) y `vehicles.col` solo tiene el
   `airtrain`; el mount aún no la lee (fase de vehículos). Peds y armas, igual (`weapons.col`).
7. (02c) Falta probar a pie con el controlador de jugador de Sandbox en modo Play (la prueba usó esferas físicas); queda
   para la 02e, que también debe decidir el COL por zona/IPL (`ColStore`) además de por nombre. Tras recompilar el mount,
   el editor conserva los cargadores viejos (`LECCIONES_NFSC.md` §1.6): reiniciar para que `mount://…vmdl` lleve colisión.
8. (02c → 02n) `SurfaceMap.Sbox()` está vacío: la 02n lo llena con las 179 superficies (`SurfaceTable.Names`).
9. (02d → 02e) `IGameFiles` para el mount (archivos sueltos + `gta3.img`/`gta_int.img` por la misma interfaz) y verificar sobre el mapa que
   `IplInstance.RotationGame` (conjugado) orienta bien los edificios. 5 IPL del IMG no cuelgan de ningún texto (`crack`, `carter`,
   `barriers1/2`, `truthsfarm`): decidir si Sandbox los quiere (los carga el script de misiones).
10. (02d) `occl`, `cull`, `auzo`, `tcyc`, `enex`, `grge` y `cars` se leen y cuentan, pero ningún sistema los usa aún (cada uno es de su fase).
