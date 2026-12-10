# Ghidra: gta_sa.exe 1.0 US (tarea 01d)

Código de PC de GTA SA decompilado con Ghidra, con los nombres de **gta-reversed** y del **gta_sa.pdb** de la
comunidad. Sirve para portar: se lee junto al `.cpp` de gta-reversed (que tiene tipos y nombres de variables) y, donde
gta-reversed no ha llegado, es la única fuente.

## El ejecutable

| | |
|---|---|
| Origen | `E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas\gta_sa.exe` (copia con mods; **no se toca**) |
| Copia de trabajo | `ghidra/bin/gta_sa.exe` (no se versiona) |
| Tamaño | 14 383 616 B |
| md5 | `2b5066bd4097ac2944ce6a9cf8fe5677` |
| sha1 | `8c23ceffafa9fd88ea567be7926a33413b8e3c00` |
| sha256 | `f01a00ce950fa40ca1ed59df0e789848c6edcf6405456274965885d0929343ac` |
| Fecha PE | `0x427101CA` = 2005-04-28 |
| Versión | **1.0 US HOODLUM** (sin SecuROM), comprobado con las firmas de `plugin-sdk/shared/GameVersion.cpp`: `[0x401000] == 0x16197BE9` (`GAME_10US_HOODLUM`) y `[0x82457C] == 0x94BF` (firma de 1.0 US) |

Secciones: `.text` 0x401000–0x857000 (código original), `_rwcseg`, `.rdata` 0x858000, `.data` 0x8A4000,
`_TEXT_HA`, `_rwdseg`, `.rsrc`, una **segunda `.text`** 0xCB1000–0x12FB000, `.init`, otra `.data` 0x1301000 y
`.HOODLUM` 0x1556000. El crack de HOODLUM reubicó parte del código protegido: unas 700 funciones con nombre son solo
un `jmp` a otro sitio (p. ej. `0x401000` → `0x1562980`, `_MD5Init`).

**Direcciones:** las de gta-reversed y plugin-sdk (1.0 US) valen tal cual: `CGame::Process` 0x53BEE0,
`CTimer::Update` 0x561B10, `CStreaming::Init` 0x5B9020, `CText::Get` 0x6A0050 caen en el inicio de la función con
el mismo nombre en el PDB. gta-reversed pide el exe "Compact" de 5 189 632 B, que es este mismo 1.0 US
reconstruido; para leer código, el HOODLUM sirve igual.

## El gta_sa.pdb

`E:\…\Grand Theft Auto San Andreas\gta_sa.pdb` (1 998 848 B, md5 `e0288df086a13dd6ff9a65d680df95d4`, 2021). **No
es de Rockstar**: es un PDB de solo símbolos públicos (38 084 `S_PUB32`, 25 652 marcados como función, sin tipos ni
módulos) generado desde una base de IDA de la comunidad; seguramente lo trae el mod CrashInfo de la copia con mods
para poner nombres en los volcados de error. Sus cabeceras de sección son idénticas a las del exe HOODLUM.

Los nombres son una mezcla: Itanium sacados de la versión móvil (`_ZN10CStreaming4InitEv`), MSVC
(`??0CAnimBlendSequence@@QAE@XZ`), `Clase::Metodo`, `Clase__Metodo` al estilo IDA, nombres C (`_MD5Init`,
`RwTexDictionaryGtaStreamRead`), cadenas (`aCannotFind…`) y nombres por defecto de IDA (`sub_401FBB`, que se usan
solo para crear la función).

Ghidra podría cargarlo con su analizador de PDB, pero se apaga (`ApplyGtaSymbols.java`) y se lee con
`gtasa_symbols.py` (lector MSF 7.00 propio, ~60 líneas), para poder mezclarlo con gta-reversed sin duplicados.

## Nombres: `ghidra/gtasa_symbols.tsv`

`python -I _scripts/ghidra/gtasa_symbols.py` junta las dos fuentes (TSV: dirección, es_función, namespace, nombre,
fuente, alternativo):

1. **PDB**: Itanium simples demangleados a `Clase::Metodo` (constructores, destructores, plantillas saltadas);
   `Clase::Metodo` y `Clase__Metodo` separados; MSVC se deja mangled y lo demanglea el analizador de Ghidra.
2. **gta-reversed** (`references/re/gta-reversed/source`): las macros `RH_Scoped*Install(nombre, 0xDIR)` con su
   clase (`RH_ScopedClass` / `RH_ScopedVirtualClass` / `RH_ScopedNamespace`, respetando los bloques `{ }`
   anidados). `RH_ScopedGlobalInstall` dentro de `X::InjectHooks` se asigna a `X` si el `.h` declara la función
   (en C++ `&fn` encuentra antes el miembro estático). `Constructor`/`Destructor` pasan a `X`/`~X`. **Ganan** al
   PDB; el nombre del PDB queda como etiqueta secundaria (columna "alternativo").

Resultado (2026-12-10, gta-reversed del 2026-12-04): 38 309 símbolos; 9 114 de gta-reversed, de los que 226 no
estaban en el PDB y 942 tenían otro nombre (casi siempre el mismo método con otra ortografía:
`CStreaming__isSpecialActorLoaded` → `CStreaming::HasSpecialCharLoaded`).

## Estado del proyecto (2026-12-10)

- `build` completo: importar + nombres + análisis ≈ 4 min 20 s, volcado ≈ 1 min 40 s (12 núcleos).
- `ApplyGtaSymbols`: 25 321 funciones creadas antes del análisis, 28 195 nombres, 942 alternativos, 0 fallos.
- `PropagateThunkNames`: 593 destinos de `jmp` renombrados (228 ya tenían nombre propio).
- `re/gtasa_decomp/`: **29 778 funciones** (19 388 con nombre, 10 390 `FUN_…`), 3 que el decompilador no pudo
  (código ofuscado de HOODLUM), más 821 thunks con nombre en `index.tsv` (quinta columna `thunk -> destino`,
  apuntan al `.c` del destino: `CStreaming::Init` 0x5B9020 → `CStreaming/005b8ad0_Init2.c`).
- 9 109 de las 9 114 direcciones de gta-reversed tienen entrada en el índice.
- ~305 nombres MSVC siguen mangled (el demangler de Ghidra no acepta los sufijos `_0`, `_1` que añadió IDA).
- Comprobado a mano: `CTimer::Update` (0x561B10) decompilado coincide paso a paso con `Timer.cpp` de gta-reversed.

## Qué hay

| Ruta | Qué es | Se versiona |
|---|---|---|
| `_scripts/ghidra/gtasa_decomp.py` | Driver: `build`, `export`, `func`, `disasm` | Sí |
| `_scripts/ghidra/gtasa_symbols.py` | PDB + gta-reversed → `ghidra/gtasa_symbols.tsv` | Sí |
| `_scripts/ghidra/ApplyGtaSymbols.java` | preScript: crea funciones y pone nombres antes del análisis; apaga el analizador de PDB | Sí |
| `_scripts/ghidra/PropagateThunkNames.java` | postScript: pasa el nombre de un thunk con nombre a su destino `FUN_…` | Sí |
| `_scripts/ghidra/ExportDecomp.java`, `DumpDisasm.java` | Copiados de nfsmw2s&box | Sí |
| `ghidra/bin/gta_sa.exe`, `gta_sa.pdb` | Copias de trabajo | No |
| `ghidra/project/gtasa.gpr` | Proyecto analizado (programa `/gta_sa.exe`); se abre con la interfaz | No |
| `ghidra/gtasa_symbols.tsv` | Tabla de nombres generada | No |
| `ghidra/logs/` | Logs de headless | No |
| `re/gtasa_decomp/<Clase o _global>/<dirección>_<nombre>.c` + `index.tsv` | Una función por archivo | No |

## Cómo regenerar

Ghidra 12.1.4 y JDK 25 portables del usuario en `E:\DriveClub-AssettoCorsa\herramientas_externas\`
(`ghidra_12.1.4_PUBLIC`, `jdk-25`); se cambian con `GHIDRA_HOME` y `JAVA_HOME`.

```powershell
# una vez: copiar el exe y el pdb (no tocar la instalación)
Copy-Item "E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas\gta_sa.exe","E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas\gta_sa.pdb" ghidra\bin\
```

```powershell
python -I _scripts/ghidra/gtasa_decomp.py build      # todo desde cero (comprueba el md5; segundo plano)
```

```powershell
python -I _scripts/ghidra/gtasa_decomp.py export     # solo volver a volcar re/gtasa_decomp/
```

```powershell
python -I _scripts/ghidra/gtasa_decomp.py func "CStreaming::Init"    # una o varias (regex), imprime el código
```

```powershell
python -I _scripts/ghidra/gtasa_decomp.py disasm "005b9020~CTimer::Update"   # desensamblado (varios con ~)
```

- Si se actualiza gta-reversed (`references/`), basta `build` de nuevo.
- **No se puede** usar headless con el proyecto abierto en la interfaz (bloqueo). Cerrar Ghidra antes.
- Las rutas que pasan por los `.bat` de Ghidra se convierten a 8.3 (no admiten `&` ni espacios).
- Interfaz: `ghidraRun.bat` con `JAVA_HOME` en el jdk-25 → File > Open Project → `ghidra/project/gtasa.gpr`.

## Cómo usarlo

- Buscar una función: `grep -i "CHandlingData" re/gtasa_decomp/index.tsv`, o Grep sobre `re/gtasa_decomp/`.
- Cada `.c` empieza con `// nombre @ dirección (bytes)` y la firma. Sin nombre → `FUN_<dirección>` en `_global/`.
- Comparar siempre con gta-reversed (`references/re/gta-reversed/source/game_sa/…`): la dirección del
  `RH_ScopedInstall` es la del archivo `.c`.
- Los campos de las clases salen como offsets (`*(float *)(this + 0x128)`): traducirlos con los `VALIDATE_OFFSET`
  / `VALIDATE_SIZE` de los `.h` de gta-reversed o con plugin-sdk.
