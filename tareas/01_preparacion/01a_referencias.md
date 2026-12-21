---
modelo: sonnet
esfuerzo: low
depende: []
toca: [references/, tools/, _scripts/clone_all.sh, docs/referencias.md]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **low**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 01a: referencias y herramientas de la comunidad

## Qué hacer
1. Tomar la lista de repos y herramientas que devolvió Perplexity (`PROMPT_PERPLEXITY.md`) y revisarla con el usuario.
2. Escribir `_scripts/clone_all.sh` (clones `--depth 1` en `references/<categoría>/`), igual que en nfsc2sbox.
3. Herramientas binarias: **no descargar ni instalar sin preguntar**. Listar en `docs/referencias.md` nombre, URL,
   versión y para qué se usa (validar qué lector).
4. `docs/referencias.md`: tabla repo → qué tiene → para qué formato o sistema → licencia.

## Estado
- [x] Resultado de Perplexity en `research/perplexity_referencias.md`; repos verificados con la API de GitHub (2026-12-10)
- [x] `docs/referencias.md` y `_scripts/clone_all.sh` escritos
- [x] Lista aprobada y `clone_all.sh` corrido (2026-12-10): 11 repos en `references/`, incluidos re3/reVC desde espejo
- [x] Herramientas binarias (2026-12-10): decidido con el usuario, ninguna por ahora. Validar contra DragonFF/librw/SanAndreasUnity; reconsiderar SAAT si hace falta para audio.
