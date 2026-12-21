---
modelo: sonnet
esfuerzo: low
depende: []
toca: [_scripts/qwen/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **low**. Si tu modelo no es Sonnet, no la ejecutes: díselo al
> usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 01f: ejecutor de Qwen para este proyecto

## Qué hacer
1. Copiar `nfsmw2s&box/tools/qwen/` (`ejecutar.ps1`, `Modelfile`, `contexto.txt`) a `_scripts/qwen/` (el original no
   se modifica). Leer antes `C:\Users\wilia\proyectos\proyecto_de_prueba\RESULTADOS_QWEN.md`.
2. Adaptar `contexto.txt` a este proyecto: C# del mount con lista blanca (sin `System.IO.File`, `unsafe`,
   `Array.Clone()`), biblioteca `src/GtaSaFormats` (`byte[]`/`Stream`, `InvalidDataException`), español.
3. Que el ejecutor mande solo la parte de la tarea hasta la primera línea `---` del cuerpo (igual que en MW), escriba
   un `.bak` del destino y deje el reporte en `_scripts/qwen/reportes/` (agregar `respuestas/` y `reportes/` al
   `.gitignore`).
4. Probarlo con una tarea trivial (por ejemplo, la 02n cuando exista su plantilla) sin hacer commit.

## Estado
- [x] Copiado y adaptado: `_scripts/qwen/` (`ejecutar.ps1`, `Modelfile`, `contexto.txt`); modelo `qwen-gtasa` (si no
  está creado, usa `qwen2.5-coder:7b` con `contexto.txt` como system). `verificar: json | compilar | ninguno`
  (`compilar` = `dotnet build` de `src/GtaSaFormats` + patrones prohibidos de la lista blanca). `respuestas/` y
  `reportes/` en `.gitignore`.
- [x] Probado con una tarea trivial (`extracted/qwen_prueba/`, `verificar: ninguno`): OK en 1 intento (~8 s), genera
  `.bak` y reporte. **No probado:** `verificar: compilar` (la 02n aún no tiene plantilla ni `destino` en el encabezado);
  probarlo cuando exista. Opcional: `ollama create qwen-gtasa -f _scripts/qwen/Modelfile`.
