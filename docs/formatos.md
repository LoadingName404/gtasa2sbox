# Formatos de GTA SA (verificados)

Cada sección la escribe la tarea que implementa el lector. Todo verificado contra los archivos de Steam (build 459558).

## IMG v2 (`VER2`) — `src/GtaSaFormats/Formats/Img/ImgArchive.cs`

- Cabecera de 8 B: `"VER2"` + `u32` nº de entradas. Directorio de `n × 32 B` justo detrás; datos a partir de ahí.
- Entrada (32 B): `u32 offset` (sectores), `u16 size` (sectores), `u16 sizeInArchive` (sectores, **siempre 0 al leer**;
  se usa solo si `size` es 0, como hace SanAndreasUnity), `char[24] name`.
- Sector = 2048 B. Offset y tamaño en bytes = valor × 2048. Los tamaños son múltiplos de sector (el tamaño real de
  un DFF/TXD lo da su propia cabecera RenderWare).
- **El nombre trae basura tras el primer NUL** (restos de memoria, p. ej. `afro.dff\0\0\xab\x00\xac\x00…`): se corta
  en el primer NUL. Los nombres se comparan sin distinguir mayúsculas (el juego también).
- `gta_reversed` (`CDirectory::DirectoryInfo`) confirma la estructura; el juego no mira `sizeInArchive`.
- API: `new ImgArchive(Stream)` lee solo el directorio; `Read(nombre)` hace `Seek` y lee solo esa entrada. Valida que
  el nº de entradas y cada entrada quepan en el archivo (`InvalidDataException` si no).
- Nombres repetidos: gana la primera entrada en la búsqueda por nombre (`Entries` las conserva todas).

### Validación (2026-12-10)

Contra el lector de DragonFF (`references/formats/DragonFF/gtaLib/img.py`, Python): mismas entradas, mismos nombres,
offsets y tamaños en los 6 IMG de Steam:

| Archivo | Entradas |
|---|---|
| `models/gta3.img` | 16297 |
| `models/gta_int.img` | 2484 |
| `models/player.img` | 542 |
| `anim/anim.img` | 132 |
| `models/cutscene.img` | 634 |
| `anim/cuts.img` | 444 |

Extraer `afro.dff` con `img-extract` es idéntico byte a byte a cortar el archivo a mano. Los listados de los 4 IMG
principales son **idénticos** entre la instalación de Steam y la copia con mods (el IMG de Steam no difiere de la
copia en directorio; la duda 2 de la BITACORA, "qué cambió Steam respecto de 1.0", no se resuelve por aquí: habría
que comparar contra un `gta3.img` 1.0 real o mirar el contenido de las entradas).

### GtaSaTool

```
GtaSaTool img-list <ruta.img>                    # nombre<TAB>offset<TAB>tamaño (bytes)
GtaSaTool img-extract <ruta.img> <nombre> <salida>   # la salida debe quedar dentro de una carpeta extracted/
```

## RenderWare (chunks) y TXD — `Formats/Rw/RwChunk.cs`, `Formats/Txd/` (tarea 02a)

### Chunks RW (los reutiliza la 02b)
- Cabecera de 12 B: `u32 tipo`, `u32 tamaño del contenido`, `u32 versión`. Un chunk contiene otros chunks (o datos propios,
  como `Struct`). `RwChunkHeader.LibraryVersion` decodifica la versión como librw (3.6.0.3 → `0x36003`).
- Versiones vistas: **todos los TXD de Steam son 3.6.0.3** salvo `models/txd/outro.txd` (3.4.0.3, D3D8, la postal de Vice City
  que no se usa). No se supone una sola: el lector no mira la versión salvo para informarla.

### TXD
- `0x16` Texture Dictionary: `Struct(u16 nº texturas, u16 dispositivo)`, N × `0x15` Texture Native, `Extension`. El nº
  declarado se comprueba contra las texturas reales.
- `0x15` Texture Native = `Struct` + `Extension`. El Struct:
  `u32 plataforma (8 = D3D8, 9 = D3D9)`, `u32 filtro/direccionamiento`, `char[32] nombre`, `char[32] máscara`, `u32 formato RW`,
  `u32 d3dformat` (D3D8: flag de alfa), `u16 ancho`, `u16 alto`, `u8 profundidad`, `u8 nº mips`, `u8 tipo de raster`,
  `u8 flags` (D3D9: 1 alfa, 2 cubo, 4 automips, 8 comprimida; D3D8: tipo de compresión DXT 1–5), paleta si la hay
  (PAL8: 256 × RGBA; PAL4: 32 × RGBA), y por mip `u32 tamaño` + datos.
- `formato RW`: bits `0x0F00` = tipo de píxel (1 = 1555, 2 = 565, 3 = 4444, 4 = L8, 5 = 8888, 6 = 888, 10 = 555),
  `0x2000` = PAL8, `0x4000` = PAL4, `0x8000` = con mips. 888 se guarda en 32 bit (B G R X).
- Mips: del más grande al más chico, **sin padding de filas**. **Los mips más chicos que un bloque DXT (menores de 4 px en
  un lado, p. ej. 1×1, 2×2) vienen con tamaño 0**: el lector los descarta (`LevelCount` baja), no es error.
- Paleta en orden R G B A; sin flag de alfa, A = 255. PAL4: el píxel de la parte alta del byte va primero (como DragonFF;
  **sin ejemplos en la instalación, no verificado**).

### Lo que hay en la instalación de Steam (`txd-survey`, 2026-12-10)
3720 TXD (2750 `gta3.img`, 517 `gta_int.img`, 390 `player.img`, 63 sueltos en `models/`), **32 234 texturas, 0 errores**:

| Formato | Texturas |
|---|---|
| D3D9 DXT1 (sin mips / con mips) | 21 648 / 7 008 |
| D3D9 DXT3 | 2 212 |
| D3D9 888 (BGRX) | 1 052 |
| D3D9 8888 | 291 |
| D3D8 DXT1 (`models/misc.txd`) | 22 |
| D3D8 PAL8 (`models/txd/outro.txd`) | 1 |

No hay DXT5, 565, 1555, 4444, L8, A8L8 ni PAL4 en estos archivos; los decodificadores existen (portados de DragonFF/librw)
pero **solo se probaron los de arriba**. Máximo 10 mips.

### Validación
`python -I _scripts/txd_validate.py` compara el MD5 del RGBA de cada mip de una muestra de 122 TXD (+ los dos sueltos raros)
contra `DragonFF/gtaLib/txd.py`: **2 337 mips iguales, 0 distintos** (DXT1, DXT3, 888, 8888, D3D8 DXT1, D3D8 PAL8). Se omiten
213 mips DXT con un lado < 4 px porque DragonFF los decodifica mal (escribe el bloque de 4×4 pisando filas).

### Mount
- `mount://gtasa/txd/<txd sin extensión>/<textura>.vtex`, todo en minúsculas. Al montar se registra el índice leyendo solo
  cabeceras (~112 B por textura): **32 229 texturas en ≈5,6 s** (la mayor parte es abrir/buscar en el sistema de archivos
  de s&box). Si un TXD o una textura se repite, gana el primero.
- Al pedir la textura se lee el TXD (offset/tamaño guardados en el índice, sin releer el directorio del IMG), y se sube:
  DXT1/3/5 comprimidos, el resto convertido a BGRA8888. Mips reordenados del más chico al más grande (`WithMips`).
- Probado en el editor (`_scripts/sbox/pasos/textura.cs`): DXT1, DXT1 con mips, DXT3, PAL8 D3D8, DXT1 D3D8, BGRX y BGRA cargan,
  y el color medio de `GetBitmap(0)` coincide con el PNG de `txd-export` (DXT1 con mips, PAL8 y BGRA).

### GtaSaTool
```
GtaSaTool txd-export <ruta.txd | img:nombre.txd> [salida]   # PNG por textura en extracted/txd/<txd>/ (mip 0)
GtaSaTool txd-survey [carpeta del juego] [--nodecode]       # todos los TXD: formatos, versiones RW, errores (decodifica todos los mips)
GtaSaTool txd-hash <img:nombre.txd | ruta.txd> ...          # MD5 del RGBA por mip (para validar contra DragonFF)
```

## DFF (modelos) — `Formats/Dff/` (tarea 02b)

Lector: `DffFile.Parse(byte[])` → `Frames`, `Geometries`, `Atomics` (+ luces/cámaras contadas, colisión incrustada cruda).
Todo en ejes y metros del juego. Las extensiones que no se interpretan se cuentan (`ChunkCounts`) y se saltan.

### Estructura (librw `Clump::streamRead`, `Geometry::streamRead`, `MaterialList::streamRead`)
- Nivel superior: `[0x2B UV Anim Dictionary]`, `0x10 Clump`. 152 DFF de `player.img`/`cutscene.img` traen **un segundo
  Clump** detrás; el juego (`RpClumpStreamRead`) lee solo el primero, el lector también. El resto del sector del IMG es 0.
- Clump: `Struct(i32 atómicos, i32 luces, i32 cámaras)` (las dos últimas solo si versión > 3.3), `Frame List`,
  `Geometry List`, los atómicos, por luz/cámara `Struct(i32 frame)` + `0x12 Light` / `0x05 Camera`, `Extension`.
- Frame List: `Struct(i32 n, n × 56 B)` = matriz `right, up, at` + posición + `i32 padre` + `u32 flags`, y n × `Extension`
  con el nombre (`0x0253F2FE`, texto sin NUL, del largo del chunk) y HAnim (`0x11E`: versión, id, nº huesos, [flags,
  tamaño de keyframe, (id, índice, flags) × n]).
- Geometría: `Struct(u32 flags, i32 tri, i32 vért, i32 morph)` + [prelight RGBA × nv] + juegos UV (bits 16–23 de los
  flags; si son 0: 1 con `TEXTURED` 0x04, 2 con `TEXTURED2` 0x80) + triángulos `u16 v1, u16 v0, u16 material, u16 v2`
  + por morph target `esfera(4 f32), i32 hay posiciones, i32 hay normales`, posiciones, normales. Luego `Material List`
  y `Extension`.
- Material List: `Struct(i32 n, n × i32)`; índice −1 = sigue un `Material` nuevo, ≥ 0 = reutiliza ese (no pasa en SA).
- Material: `Struct(u32 flags, RwRGBA color, i32, i32 texturizado, 3 × f32 ambient/specular/diffuse)`, `Texture`
  (`Struct(u32 filtro|dirU<<8|dirV<<12)`, `String` nombre, `String` máscara, `Extension`) y `Extension`.
- Atómico: `Struct(i32 frame, i32 geometría, u32 flags, i32)` + `Extension` (Right To Render 0x1F, Pipeline Set
  0x0253F2F3, MatFX 0x120 = `i32` habilitado).

### Extensiones de SA (ids de gta-reversed, `rwVENDORID_DEVELOPER` = 0x0253F2)
| Chunk | Dónde | Formato |
|---|---|---|
| `0x50E` Bin Mesh | geometría | `u32 flags (1 = tiras), u32 nº mallas, u32 nº índices`; por malla `u32 nº, u32 material, u32 × nº`. **Es lo que dibuja el juego.** |
| `0x0253F2F9` colores extra | geometría | `u32 magic`; si ≠ 0, RwRGBA × nv = **prelight nocturno** (`CCustomBuildingDNPipeline`; el de día es el prelight normal) |
| `0x0253F2F8` 2DFX | geometría | `u32 n`, n × (`RwV3d pos, u32 tipo, u32 tamaño, datos`). Structs en `Plugins/TwoDEffectPlugin/2dEffectStream.h` |
| `0x0253F2FD` Breakable | geometría | `u32 cabecera`; 0 = vacío. 19 239 de 19 243 geometrías traen el chunk, 264 con datos (objetos rompibles, p. ej. `des_ghotfenc01`) |
| `0x120` MatFX | material | `u32 tipo` + 2 × (`u32 efecto` + datos: bump 1, envmap 2 `f32 coef, i32 fbAlpha, i32 hay tex, [Texture]`, dual 4, uvtransform 5) |
| `0x0253F2FC` reflexión | material | `f32 escalaX, escalaY, offsetX, offsetY, intensidad` + 4 B (`CCustomCarEnvMapPipeline`) |
| `0x0253F2F6` especular | material | `f32 nivel`, `char[24]` textura |
| `0x135` UV anim | material | `Struct(u32 máscara, 32 B de nombre por bit)` |
| `0x0253F2F3` Pipeline Set | atómico | `u32`: 0x53F20098 `CustomBuildingDN`, 0x53F2009A `CustomCarEnvMap`, 0x53F2009C `CustomBuilding` |
| `0x0253F2FA` colisión | clump | COL crudo de los vehículos (lo lee la 02c) |
| `0x116` Skin, `0x11E` HAnim | geometría / frame | peds; se marcan y se saltan (fase 4) |
| `0x134` ADC | geometría | de PS2; **el PC no lo registra** (`PluginAttach` 0x53D870): se ignora |

### Reglas del juego que importan
- **Bin Mesh, no el Struct**: el pipeline dibuja el Bin Mesh. Tiras → triángulos como librw `generateTriangles`
  (impares con v1/v2 cambiados, sin degenerados). En 19 217 geometrías da los mismos triángulos que el Struct; en las 26
  con ADC (2 DFF, p. ej. `bloodrb.dff`) trae 3 más, que el PC dibuja porque ignora el ADC.
- **Modelo de objeto** (`CFileLoader::LoadAtomicFile` 0x5371F0 → `SetRelatedModelInfoCB` 0x537150): todos los atómicos
  del DFF son del modelo; `GetNameAndDamage` (0x5370A0) manda los de frame `*_dam` al modelo dañado y quita `_l0`; del
  resto **gana el último** (337 DFF tienen más de uno). El atómico recibe un **frame nuevo vacío**: la jerarquía y la
  matriz del frame se ignoran (856 DFF tienen el frame del atómico movido, p. ej. `hbgdsfs`, y el juego lo dibuja en el
  origen igual). `DffFile.ObjectAtomic(damaged)`.
- Textura que no está en ningún TXD: material sin textura (color del material). Pasa en el juego original:
  `whitewall1` (`hosbibal_sfw`), `cliffwall-64HV` (`tiny_rock`).

### Ejes (verificado)
- GTA SA: metros, X este, Y norte, Z arriba, **dextrógiro**. s&box: pulgadas, X adelante, Y izquierda, Z arriba, también
  dextrógiro. **La conversión es solo escala** (× 39,3701): mismos ejes, el mapa no se espeja.
- Cara frontal en GTA: **antihoraria vista desde la normal**. `dff-survey` mide cruz(v1 − v0, v2 − v0) contra la suma de
  normales de vértice: 1 547 708 triángulos coinciden, 14 434 al revés (0,9 %: caras dobles y normales retocadas),
  2 054 nulos. En s&box también es antihoraria (`VertexBuffer.AddQuad`). **No se invierten los triángulos.**
- UV: origen arriba a la izquierda en los dos (D3D). Comprobado en el editor: el cartel "AMMU-NATION" de
  `desn2_ammun` se lee bien y los edificios muestran la cara de afuera.
- Constantes: `Formats/GtaSpace.cs`; conversión: `sbox/gtasa_mount/Code/GtaSpaceSbox.cs`.

### Lo que hay en la instalación de Steam (`dff-survey`, 2026-12-10)
15 347 DFF (gta3, gta_int, player, cutscene y sueltos), **0 errores**, 6,4 s. 19 243 geometrías, 8,2 M vértices (máx.
18 034 en una), 6,0 M triángulos. RW 3.6.0.3 (15 331) y 3.5.0.0 (16). 14 941 DFF con un atómico; hasta 34.
- Geometrías: 13 614 con prelight, 12 968 con prelight nocturno (43 con noche y sin día), 5 804 con normales (el mapa
  casi no trae), 16 642 con 1 juego UV, 2 389 con 2, 3 con 3, 209 sin UV; Bin Mesh en tiras 18 252, en lista 991;
  631 con skin; 4 296 con `MODULATEMATERIALCOLOR`.
- Materiales: 17 384 con reflexión SA, 8 167 con especular, MatFX envmap 8 308, dual 26, uvtransform 29; 4 635 con
  nombre de máscara (el PC busca la textura por nombre en el TXD, donde el alfa ya viene; la máscara solo serviría al
  leer imágenes sueltas: verificar); 2 222 sin textura; 2 482 con alfa de color < 255.
- 2DFX: CoverPoint 15 007, Light 2 203 (todas de 80 B), PedAttractor 916, RoadSign 489, EnEx 78, Particle 64,
  TriggerPoint 33, Escalator 5. Todas con el tamaño de su struct.
- 327 DFF del mapa traen luces RW en el clump (p. ej. `skyscrapper_sfs`, 4): el juego no las usa (se destruyen con el
  clump en `LoadAtomicFile`).
- Pipelines de atómico: sin pipeline 18 694, `CustomBuildingDN` 46, `CustomCarEnvMap` 489, `CustomBuilding` 14.

### Validación
`python -I _scripts/dff_validate.py [N]` compara `GtaSaTool dff-hash` con DragonFF (`gtaLib/dff.py`) por geometría:
vértices, triángulos, materiales, MD5 de posiciones, normales, prelight, UV 0, prelight nocturno, triángulos del Struct y
del Bin Mesh (normalizados), textura y color de cada material; y por archivo frames, atómicos y posiciones de 2DFX.
**2 562 DFF, 54 289 campos iguales, 0 distintos** (muestra espaciada de los 4 IMG + casos raros: ADC, luces, UV anim,
colisión, dos clumps, 3 UV, cartel, escalera, EnEx, skin).

### Mount
- `mount://gtasa/models/<dff sin extensión>.vmdl` (minúsculas) de `gta3.img`, `gta_int.img` y los `models/**/*.dff`
  sueltos: **14 876 modelos registrados en 17 ms** (solo directorios). Si un nombre se repite gana el primero.
- `DffModelLoader.Build`: atómico de objeto, una malla por material, vértice `GtaModelVertex`: posición, normal (si no
  hay, suaves por área — APROXIMACIÓN), tangente (de las UV), `TexCoord` = UV 0, `Color` = prelight de día (blanco si no
  hay), `TexCoord(4)` = prelight de noche 0–1 (= día si no hay). Límites calculados a mano por malla.
- Material provisional (`ModelMaterials`, hasta la 02f): `complex.shader` + textura; alpha test 0,5 si la textura tiene
  alfa; translúcido si el color del material tiene alfa < 255; tinte con el color del material si
  `MODULATEMATERIALCOLOR`. TXD: el del IDE cuando lo pase la 02d/02e; mientras, el de igual nombre que el modelo y si no
  el primero que tenga la textura (APROXIMACIÓN).
- Probado en el editor: `skyscrapper_sfs`, `alpha_fence`, `tree_hipoly10` (mallas y caja exactas, prueba de humo
  `pasos/modelo.cs`); 300 modelos repartidos por los dos IMG cargan sin error en 1,2 s (≈ 4 ms cada uno con texturas).

### GtaSaTool
```
GtaSaTool dff-survey [carpeta del juego]              # todos los DFF: errores, versiones, extensiones, sentido de triángulos
GtaSaTool dff-dump <img:nombre.dff | ruta.dff>        # frames, atómicos (cuál usa el objeto), geometrías, materiales, 2DFX
GtaSaTool dff-hash <img:nombre.dff | ruta.dff> ...    # MD5 por geometría, para _scripts/dff_validate.py
```

## COL (colisión) — `Formats/Col/ColFile.cs` (tarea 02c)

Uno o varios modelos seguidos en un archivo `.col` (los de `gta3.img`/`gta_int.img` y `models/coll/`). Referencias:
`CFileLoader::LoadCollisionModel/Ver2/Ver3/Ver4` y `ColHelpers.h` de gta-reversed, `gtaLib/col.py` de DragonFF.

- **Encabezado de modelo (32 B):** `char[4]` (`COLL`, `COL2`, `COL3`, `COL4`), `u32 tamaño` (sin contar estos 8 B), `char[22]
  nombre`, `u16 id`. El siguiente modelo empieza en `inicio + tamaño + 8`. Tras el último, el sector se rellena con ceros: el
  lector se detiene en el primer bloque que no empiece con `COL` (como `LoadCollisionFile`). `ColFile.ReadBounds` lee solo
  el encabezado y la caja (72 B): el mount la guarda al montar (`ColIndex.Bounds`) para los sectores y radios del mapa (02e).
- **`TSurface` (4 B):** `u8 material` (índice de `surfinfo.dat`, 0–178), `u8 flag` (pieza de coche/ped), `u8 brillo`, `u8 luz`
  (`tColLighting`: nibble bajo de día, alto de noche). El triángulo de COL2+ guarda solo `material` y `luz`.
- **COLL (versión 1, solo 6 modelos en la instalación):** `radio, centro, min, max` (40 B); luego cinco bloques con
  contador `u32`: esferas (`radio, centro, surface`; 20 B), **líneas** (24 B, se saltan), cajas (`min, max, surface`; 28 B),
  vértices (3 × f32) y triángulos (`u32 a, b, c, surface`; 16 B).
- **COL2/COL3/COL4:** `min, max, centro, radio` (40 B); `u16 nEsferas, u16 nCajas, u16 nTriángulos, u8 nLíneas, u8 pad,
  u32 flags` y seis offsets `u32` (esferas, cajas, líneas, vértices, triángulos, planos). COL3 añade `u32 nTriángulosSombra,
  offVérticesSombra, offTriángulosSombra`; COL4, un `u32` más. **Los offsets cuentan desde el byte siguiente al fourcc** (es
  decir, `inicio + 4 + offset`). Esferas: `centro, radio, surface` (20 B). Cajas: 28 B. Triángulos: `u16 a, b, c, u8 material,
  u8 luz` (8 B). **Vértices comprimidos:** 3 × `i16` / 128 (6 B). **El número de vértices no está en el archivo:** es el mayor
  índice de triángulo + 1 (igual para la malla de sombra). Flags: 1 conos (el juego lo ignora), 2 no vacío, 8 grupos de
  caras, 16 malla de sombra. **Grupos de caras** (28 B: `min, max, u16 primero, u16 último`) van justo antes de los
  triángulos, seguidos de su contador `u32` (`[grupos][u32 n][triángulos]`).
- Las **líneas** de COL2+ no se leen (el mapa no las usa; se guarda solo la cantidad). No hay COL4 en la instalación.
- **`models/coll/peds.col` no es colisión.** `ValidateVersion` (`Game.cpp`) lo abre y lee un byte cada 100 desde el 100,
  restando 23, para comprobar el texto `grandtheftauto3…`; sus "modelos" son señuelos con encabezado `COLL` y datos
  inconsistentes (p. ej. `cop` declara 133 cajas). Se salta.

### Sentido de las caras (¡al revés que los DFF!)
`CColTrianglePlane` calcula la normal con **`(C − A) × (B − A)`**: la cara frontal de un triángulo de COL es **horaria**
vista desde el lado de esa normal. `col-survey` midió **581 148 triángulos casi horizontales con esa normal hacia arriba
contra 53 028 hacia abajo** (calles y suelos contra techos). Comprobado en el editor: con los triángulos tal cual
(A, B, C) la traza desde arriba no toca el terreno; con **(A, C, B)** toca el 100 %, y una esfera física cae y se apoya.
Constante en `GtaSpace.ColFrontFaceCounterClockwise = false` y `GtaSpaceSbox.FlipColWinding`.

### Lo que hay en la instalación (Steam)
`col-survey`: **253 archivos, 10 161 modelos, 0 errores** (COL3 9 270, COL2 885, COLL 6), 2 067 esferas, 34 085 cajas,
810 243 vértices, 1 191 544 triángulos (máx. 5 191 en un modelo), 156 635 triángulos de sombra (578 modelos), 3 612 con
grupos de caras, 2 395 vacíos (sin flag 2: decoración y vegetación sin colisión), 173 solo con esferas, 0 nombres repetidos,
materiales usados 126 distintos, **todos dentro de 0..178**. Otros 214 DFF (vehículos) traen su colisión **incrustada** en
el clump (extensión `col`): es de la fase de vehículos.

### Validación
`python -I _scripts/col_validate.py` compara `GtaSaTool col-hash` con DragonFF: versión, contadores (esferas, cajas, vértices,
triángulos, grupos, vértices y triángulos de sombra), flags y MD5 de cada bloque. **10 161 modelos, 0 distintos.**

## Superficies del juego — `Formats/Data/SurfInfo.cs` (tarea 02c)

`SurfaceTable` (`SurfaceInfos_c::Init` de gta-reversed) junta tres archivos de `data/`:
- **`surfinfo.dat`**: 179 filas de 36 campos separados por espacios/tabuladores: nombre, grupo de adhesión (`RUBBER HARD ROAD
  LOOSE SAND WET`), `TYRE_GRIP`, `WET_GRIP`, `SKIDMARK`, `FRICTION_EFFECT`, 29 enteros (`SOFTLAND … CLIMBABLE`, en el orden de
  la cabecera del archivo) y `BULLET_FX`; lo que sigue (el nombre repetido) se ignora. Comentarios con `#`.
- **`surfaud.dat`**: nombre + 9 banderas de audio (`CON GRS SND GRV WOD WTR MTL LGS TIL`). Solo parseado, para el sonido.
- **`surface.dat`**: triángulo inferior 6×6 de límites de adhesión entre grupos (`;` comentarios; fila `n` con `n + 1` valores).
- **El id de una superficie** es el de `eSurfaceType`, que el juego resuelve **por nombre con una tabla fija en el
  ejecutable** (`GetSurfaceIdFromName`, 0x55D220); `SurfaceTable.Names` la copia. `surf-dump` comprueba que el orden de las
  filas de `surfinfo.dat` es el mismo (179/179). Un nombre desconocido cae en `DEFAULT` (0).

### Mount (colisión) — `sbox/gtasa_mount/Code/Collision/`
- `ColIndex`: al montar lee solo los encabezados de 32 B de cada modelo de cada `.col` (nombre en minúsculas → archivo,
  posición, tamaño): **10 161 colisiones en 72 ms** junto con la tabla de superficies. El COL se lee al armar el modelo.
- `DffModelLoader.Build( …, ColModel col )`: la colisión va en el **mismo `Model`** que el render (`AddCollisionMesh`, un
  solo lado). Mallas con (A, C, B); **cajas** como 12 triángulos exactos; **esferas** como icosfera de 80 triángulos
  (APROXIMACIÓN: inscrita, hasta ~7 % menos de radio entre caras). El builder tiene `AddCollisionBox/Sphere`, pero sin
  superficie por primitiva ni forma de saber cuál tocó una traza; como malla cada triángulo conserva su superficie. El
  modelo `_dam` no lleva colisión propia.
- Un `AddSurface` de s&box por material usado del modelo (`CollisionSurfaces.SboxSurfaceFor`, por ahora siempre `default`:
  la tabla de la **02n** va en `SurfaceMap.cs`).
- **Superficie del juego desde una traza:** `CollisionSurfaces.FromTrace( tr )` → `Hit { Material, Light, Name, Info }`
  (`Info` = fila de `surfinfo.dat`: agarre, agua, cristal, pasos, efectos…). `SceneTraceResult.Triangle` sigue el orden de
  `PhysicsShape.Triangulate`, no el de entrada: la tabla de cada modelo guarda una clave por triángulo (centro
  cuantizado a 1/16″, ordenadas, 10 B/triángulo) y la primera consulta de una forma arma la correspondencia
  (`LECCIONES_NFSC.md` §4.2). Registrada con el nombre del modelo (`gtasa/models/<modelo>`).
- **Static:** ponle `ModelCollider.Static = true` a lo que no se mueve (el mapa); la prueba lo hace así.

### Probado en el editor (`_scripts/sbox/pasos/colision.cs`)
En escenas aparte, con el modelo armado por `DffModelLoader.Build` y su COL: `ne_bit_02` (terreno, 71 triángulos),
`des_studgrnd` (malla + 5 cajas + grupos de caras), `desn2_tsblock` (9 cajas) y `kmb_packet` (4 esferas):
**196/196, 163/163, 165/165 y 4/4 trazas hacia abajo** dan la misma altura que el COL y **la misma superficie del juego**; por
debajo, **0 de 381 rayos hacia arriba** tocan donde no hay cara hacia abajo (un solo lado); 4 esferas físicas sobre el suelo
plano se apoyan a 16,2″ (radio 16) y las del terreno no lo atraviesan. Además, las 10 161 entradas de `ColIndex` apuntan a su
encabezado y se parsean. No se probó todavía a pie con el controlador de jugador de Sandbox (necesita la escena de la 02e).

### GtaSaTool
```
GtaSaTool col-survey [carpeta del juego]            # todos los COL: errores, versiones, materiales, sentido de las caras
GtaSaTool col-dump <ruta.col | img:nombre.col> [modelo]   # modelos de un COL (con modelo: esferas, cajas, triángulos)
GtaSaTool col-hash <ruta.col | img:nombre.col> ...  # MD5 por bloque, para _scripts/col_validate.py
GtaSaTool surf-dump [carpeta del juego]             # surfinfo.dat + surfaud.dat + surface.dat y el orden de los ids
```

## gta.dat, IDE e IPL — `Formats/Data/GtaDat.cs`, `Formats/Map/` (tarea 02d)

Fuente: `CFileLoader` (`FileLoader.cpp`), `CIplStore` (`IplStore.cpp`) y `tBinaryIplFile.h` de gta-reversed. Validado contra DragonFF
(`_scripts/map_validate.py`): **294 archivos (57 IDE, 52 IPL de texto, 185 IPL binarios) sin diferencias** en nº e id/modelo/txd
(IDE) y en nº, posición, rotación, interior y LOD de cada instancia (IPL); el resto de secciones, por contador de líneas.

### Texto común
Como `LoadLine`: comas y tabuladores valen espacio, se saltan líneas vacías y `#`. Los nombres de `enex` van entre comillas.
`TextLines.Read` (en `Data/TextLines.cs`) es el único tokenizador; el IDE y el IPL siguen las mismas reglas que el `sscanf` del juego,
incluido el comportamiento "si no sale con 5 campos o la distancia es < 4, prueba el formato con nº de objetos".

### gta.dat / default.dat
`IMG`, `IDE`, `IPL`, `COLFILE <área> <ruta>`, `MODELFILE`, `TEXDICTION`, `HIERFILE`, `CDIMAGE`, `SPLASH`, `EXIT`. El juego carga
primero `default.dat` (IDE de `default.ide`, `vehicles.ide`, `peds.ide`, `weapons.col`) y luego `gta.dat` (`CGame::Init2`);
`GtaDat.Combine` los une así. En la Steam: 57 IDE (3 + 54), 52 IPL, 3 IMG extra (`carrec`, `script`, `cutscene`; `gta3.img` y
`gta_int.img` los abre el juego siempre), 1 `COLFILE 0 models\coll\weapons.col`. `data/maps/**` tiene IDE/IPL que `gta.dat` no lista
(`occlu.ipl`, `txd.ide`…): no se cargan.

### IDE (`IdeFile`)
Secciones: `objs` (14 045), `tobj` (160, con `timeOn/timeOff`), `anim` (54, con nombre de animación), `txdp` (22; padre de TXD),
`2dfx` (97 filas; solo posición y tipo, el resto sin interpretar), y `cars` (212), `peds` (276), `weap` (50), `hier` (35) como
filas crudas (`IdeRawItem`) hasta que las use su fase. `path` (resto de VC) se salta. `objs`/`tobj` aceptan dos formatos:
`id modelo txd distancia flags` o `id modelo txd nº d1 [d2 [d3]] flags` (en la instalación solo `320 airtrain_vlo generic 1 2000 0`
usa el segundo; la distancia 1 < 4 lo delata). Flags (`IdeFlags`, de `sItemDefinitionFlags`): bit 0 carretera, 2 dibujar al final,
3 aditivo, 6 sin escribir Z, 7 sin sombras, 9/10 cristal, 11 puerta de garaje, 12 dañable (`_dam`), 13 árbol, 14 palma, 20 tag,
21 **sin culling de caras traseras**, 22 estatua rompible. Todos los ids son únicos (0 repetidos).

### IPL de texto (`IplFile`)
`inst` (`id modelo interior x y z qx qy qz qw lod`), `zone`, `cull` (14 campos con espejo o 11), `occl` (10 campos; el juego exige 10, un
archivo sin cargar trae 7), `grge`, `enex` (18 campos), `pick`, `cars`, `jump`, `tcyc`, `auzo` (caja o esfera); `mult` y `path` no se
cargan. **Como el juego, un IPL de texto deja de leerse en la primera línea de una sección `path` no vacía** (`paths*.ipl` entero;
`CFileLoader::LoadScene`). El juego descarta en silencio las líneas con menos campos de los que pide su `sscanf` (2 garajes sin
nombre en `SFe.ipl`): `SkippedLines`.

### IPL binario (`bnry`, los `*_stream*.ipl` de `gta3.img`)
Cabecera 0x4C: `bnry`, 6 contadores (inst, ?, ?, ?, coches, ?), 6 pares offset/tamaño (inst en 0x1C, coches en 0x3C). Instancia de
40 B: `float pos[3]; float quat[4] (x,y,z,w); i32 modelo; u32 tipo; i32 lod`. Coche aparcado de 48 B: `pos[3], ángulo (radianes),
modelo, color1, color2, flags (1 forzar, 2 ignorar límite), alarma, cerradura, retardo mín, máx`. Las otras 4 secciones están vacías
en todos los archivos de la instalación. El binario no trae el nombre del modelo, solo el id.

### Instancias: interior, flags y LOD
`tipo` (el "interior" de la línea de texto es el mismo campo de 32 bits): byte bajo = **área** (0 = exterior; hay 18 áreas de
interior), bit 8 stream redundante, 9 no stream, 10 bajo el agua, 11 túnel, 12 transición de túnel (`CFileObjectInstance`).
**`lod` es un índice en la lista de `inst` del IPL de texto**: en un binario apunta al IPL de texto del que cuelga
(`IplEntityIndexArrays[def.staticIdx][lodIndex]`), no a su propia lista. Se asocian por nombre: `<ipl>_stream*` (`SetupRelatedIpls`,
comparando el prefijo `nombre_stream` sin mayúsculas; `lan_stream` no coge `lan2_stream`). Los de `gta3.img` que no cuelgan de nadie
(`crack`, `carter`, `barriers1/2`, `truthsfarm`) los pide el script, no se cargan con el mapa.
**Rotación:** el archivo guarda el cuaternión *inverso*: `LoadObjectInstance` niega la parte imaginaria antes de `SetRotate`, y
cuando x,y son ~0 usa `heading = acos(w) * (z<0 ? 2 : -2)`; ambos casos concuerdan con `RotationGame` = conjugado (`-x,-y,-z,w`).
Lo que entrega la biblioteca: `RotationFile` (tal cual) y `RotationGame`; la 02e verifica el sentido sobre el mapa.

### Censo de la instalación Steam (`GtaSaTool map-census`, 0,4 s)
50 769 instancias (9 268 en IPL de texto + 41 501 en 185 binarios), 0 sin definición en el IDE, 0 con nombre distinto al del IDE,
0 sin DFF ni TXD, 6 103 con LOD (6 086 distintas son LOD de otra), 0 LOD fuera de rango, 0 ciclos, cadena más larga 2, 0 LOD con
distancia de dibujo menor que su detallado. Solo `airtrain_vlo` (id 320, `default.ide`) no tiene DFF ni TXD (ninguna instancia lo usa; ver pendiente 6 de `BITACORA.md` sobre `vehicles.col`). El TXD `vehicle`/`generic` está suelto en `models/generic/` (no en un IMG).
Extras: 384 `zone`, 1 266 `cull`, 995 `occl`, 50 `grge`, 376 `enex`, 5 `pick`, 1 045 coches aparcados, 0 `jump`, 8 `tcyc`, 155 `auzo`.

### API (para la 02e)
`MapData.Load( IGameFiles )` (`Map/MapData.cs`): `Objects` (id → `IdeObject`), `TxdParents`, `Ipls` (`LoadedIpl`, texto seguido de sus
streams), `Instances` (`MapInstance`: instancia, IPL de origen, `Def` del IDE y `Lod` = índice global del LOD, -1 si no tiene).
`IGameFiles` lo implementan la consola (`DiskGameFiles`) y, en la 02e, el mount.

### GtaSaTool
```
GtaSaTool map-census [carpeta] [--list] [--tsv extracted/..]   # censo: instancias, modelos sin DFF/TXD, LOD rotos; sale 0 si está limpio
GtaSaTool map-hash [carpeta]                                   # una fila por archivo y sección con MD5, para _scripts/map_validate.py
```

## timecyc.dat — `Formats/Data/TimeCyc.cs` (tarea 02g)

Uso (hora, clima, cielo): [cielo_clima.md](cielo_clima.md). Lector: port de `CTimeCycle::Initialise` (0x5BBAC0).

- Texto. `CFileLoader::LoadLine`: caracteres < `' '` y `,` → espacio, se quitan los espacios del comienzo. Se saltan
  líneas vacías y las que empiezan con `/`.
- 23 climas (`WeatherType` 0–22: 20 climas, `UNDERWATER` 20, `EXTRACOLOURS_1/2` 21–22) × 8 horas (0, 5, 6, 7, 12, 19,
  20, 22), en ese orden: clima por fuera, hora por dentro. 184 filas.
- 52 campos con `sscanf("%d %d %d  %d %d %d  …")`: Amb, Amb_Obj, (Amb_Bl, Amb_Obj_Bl: leídos y no usados), Dir (no
  usado), SkyTop, SkyBot, SunCore, SunCorona, SunSz, SprSz, SprBght, Shdw, LightShd, PoleShd, FarClp, FogSt,
  LightOnGround, LowCloudsRGB, BottomCloudRGB, WaterRGBA, Alpha1/RGB1, Alpha2/RGB2, CloudAlpha, IntensityLimit,
  WaterFogAlpha, DirMult (`%f` solo SunSz, SprSz, SprBght, FarClp, FogSt, LightOnGround y DirMult).
- **Las variables se reutilizan entre filas:** si `sscanf` lee menos campos, el resto queda con los valores de la fila
  anterior (o de la última que los tuvo). El lector lo reproduce y emula `%d`/`%f` de la CRT (signo, espacios,
  parada en el primer carácter inválido).
- Conversión a lo que guarda el juego: colores `uint8`; tamaños y brillo `int8(v·10 + 0,5)`; FarClip y FogStart `int16`
  (truncado `ftol`); alfas de agua y postfx × 2 (`uint8`); `DirectionalMult = uint8((uint8)v · 100)`.
- La instalación de Steam: 183 filas con 51 campos (sin DirMult: el ejecutable usa basura de la pila) y la línea 320
  (SANDSTORM_DESERT 22:00) con 20 (Rockstar escribió `255` en vez de `255 255 255`). `timecycp.dat` (PS2, el exe de PC
  no lo abre): 184 filas de 52 campos.

### Validación (2026-12-12)
`python -I _scripts/timecyc_validate.py [--archivo timecycp.dat]` relee el archivo con el `sscanf` real de `msvcrt`
(ctypes, variables persistentes, el formato de gta-reversed) y compara los 52 valores y la cantidad de campos de cada
fila con `GtaSaTool timecyc-dump --tsv`. timecyc.dat: OK en las 184 filas ({20: 1, 51: 183}); timecycp.dat: OK ({52: 184}).
Listas de clima por región (0x8D5EB0…0x8D5FB0) y viento por clima (0x8D5E50) comparadas byte a byte con
`ghidra/bin/gta_sa.exe`.

### GtaSaTool
```
GtaSaTool timecyc-dump [carpeta] [--archivo timecycp.dat] [--tsv extracted/..] [--fila clima,hora]
GtaSaTool timecyc-sim [carpeta] [--clima N] [--pos x,y,z] [--cada minutos]   # un día con el port (reloj, clima, timecyc, cielo)
```

## water.dat — `Formats/Data/WaterDat.cs` (tarea 02h)

Uso (olas, render, nivel en un punto): [agua.md](agua.md). Lector: port de la lectura de `CWaterLevel::WaterLevelInitialise`.

- Texto. Primera línea `processed` (se ignora cualquier línea que no sea numérica). Cada polígono es una línea: 4 vértices (cuadrilátero)
  o 3 (triángulo) × 7 valores `x y z flujoX flujoY olasGrandes olasChicas` y al final los flags (bit 0 = visible, bit 1 = profundidad limitada).
- Steam: 307 polígonos (301 cuadriláteros y 6 triángulos), 1021 vértices únicos (por x, y, z), todas las coordenadas pares, flujo 0,
  flags 1 (284), 3 (21) y 0 (2). `water1.dat` (alterna): 267 polígonos (261 + 6), todos invisibles.
- Ninguna herramienta de la comunidad lo lee (solo gta-reversed): se validó contra una lectura independiente en Python.

### Validación (2026-12-13)
`python -I _scripts/water_validate.py`: mismos polígonos, vértices, flags, valores de olas y orden v0..v3 por (y, x) que el volcado de
`GtaSaTool water-dump --tsv`; 1021 / 301 / 6 = los arreglos del juego; cobertura del mapa cada 20 m entre la estricta y la con bordes. OK.

### GtaSaTool
```
GtaSaTool water-dump [carpeta] [--archivo water1.dat] [--pos x,y] [--hora-ms n] [--tsv extracted/..]
```

## object.dat — `Formats/Data/ObjectDat.cs` (tarea 02o)

Física y daño de los objetos dinámicos del mapa (`CObjectData::Initialise`, 0x5B5360). Se lee en el **primer IPL** de
`gta.dat` (los IDE ya están cargados: el nombre se busca con `CModelInfo::GetModelInfo`, en todas las secciones del IDE,
también `cars`/`peds`/`weap`/`hier`).

- Antes de leer, cinco entradas por defecto (0–4): masa 99999, giro 99999, aire 0,99, elasticidad 0,1, flotación 1599,98,
  uproot 0, multiplicador de daño 1; las 1–4 cambian solo `CameraAvoid` y la respuesta especial (valla, granada).
- `LoadLine`: comas y caracteres de control pasan a espacio; `;` salta la línea; **`*` corta la lectura** (en la versión de
  Steam la línea `*********melee weapons` corta en la línea 1232: las armas de mano no se leen).
- `sscanf( "%s %f %f %f %f %f %f %f %d %d %d %d %d %f %f %f %s %f %f %f %f %f %d %d" )`: modelo, masa, masa de giro, aire,
  elasticidad, % sumergido (flotación = 100 / % × masa / 125), uproot limit, multiplicador de daño, efecto de daño (0 nada,
  1 cambiar a `_dam`, 20 destrozar, 21 cambiar y después destrozar, 200 romper, 202 romper y quitar), respuesta especial (1
  farola, 2 caja chica, 3 caja grande, 4 valla, 5 granada, 6 puerta batiente, 7 puerta con llave, 8 colgante, 9 bola de
  pool), evitar cámara, explota, tipo de fx (1 al golpe, 2 al destruirse, 3 ambos), offset del fx (x < −500 = en el punto
  del golpe), nombre del fx, multiplicador de destrozo, velocidad de rotura (x, y, z, azar), rotura por bala (1 sí, 2
  destrozable × multiplicador), chispas. El juego exige ≥ 13 campos.
- Deduplicado con `operator==` (atajo para las entradas 0–3): modelos con los mismos valores comparten entrada; tope 160.
  Un modelo con entrada es `CDummyObject` → `CObject`; sin entrada, `CBuilding`.
- Instalación de Steam: 995 líneas de datos, 869 con modelo, **156 entradas**, 869 modelos dinámicos (417 inamovibles: masa
  ≥ 99998); 16 006 instancias dinámicas en el mapa (12 473 de modelos rompibles). Validado con
  `_scripts/objectdat_validate.py` (el `sscanf` real de `msvcrt`): 20 895 valores, 0 distintos.

## Breakable PLG — `Formats/Dff/DffBreakable.cs` (tarea 02o)

Extensión de geometría `0x0253F2FD` (`BreakableStreamRead`, 0x59CEC0): la malla en la que se parte un objeto rompible
(efecto 200/202). `u32` cabecera (0 = sin datos) y el `BreakInfo_t` de 32 bits (0x34 B): regla de posición `u32`@0 (0 =
origen del objeto, 1 = centro de la caja del COL), vértices `u16`@4, triángulos `u16`@0x14, materiales `u16`@0x20 (el resto
son punteros que el juego rehace). Después, seguidos: posiciones (3 float), UV (2 float), color (RGBA), triángulos (3 `u16`),
material por triángulo (`u16`), nombres de textura y de máscara (32 B cada uno) y color de material (3 float, 0–1).
En la instalación: 264 geometrías con Breakable en 14 856 DFF (172 de los 351 modelos dinámicos del mapa; hasta 702
triángulos y 92 materiales). Validado contra DragonFF (`ExtensionBreakable`) con `_scripts/breakable_validate.py`: 0 distintas.
