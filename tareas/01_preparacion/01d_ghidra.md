---
modelo: opus
esfuerzo: medium
depende: [01a]
toca: [ghidra/, re/, _scripts/ghidra/, docs/ghidra.md]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **medium**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 01d: Ghidra de gta_sa.exe 1.0 US

## Qué hacer
1. Confirmar que el `gta_sa.exe` de la copia con mods es 1.0 US (hash) y copiarlo a `ghidra/bin/` (nunca usar el de
   la instalación directamente).
2. Reutilizar `nfsmw2s&box/tools/ghidra/` y `nfsc2sbox/_scripts/ghidra/`: proyecto headless, nombres de símbolos de
   gta-reversed (o del `.pdb` si resulta útil, verificar qué es), volcado `re/gtasa_decomp/` (un `.c` por función) e
   `index.tsv`.
3. `docs/ghidra.md` con cómo regenerar.

## Estado
- [x] Ejecutable verificado: 1.0 US HOODLUM (firmas de plugin-sdk), copiado a `ghidra/bin/` con el `.pdb`.
- [x] `.pdb` verificado: símbolos públicos de una base de IDA de la comunidad (38 084, sin tipos); se usa junto con
  los nombres de gta-reversed (`_scripts/ghidra/gtasa_symbols.py`).
- [x] Proyecto `ghidra/project/gtasa.gpr` y volcado `re/gtasa_decomp/` (29 778 funciones + 821 thunks en
  `index.tsv`), scripts en `_scripts/ghidra/`.
- [x] `docs/ghidra.md` con cómo regenerar.
- Pendiente opcional: importar tipos de clases (BITACORA, duda 1b).
