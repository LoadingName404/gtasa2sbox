---
modelo: sonnet
esfuerzo: medium
depende: [01b]
toca: [_scripts/sbox/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 01e: prueba de humo por script

## Por qué
En NFSC, tres updates de s&box en dos semanas rompieron el mount (`LECCIONES_NFSC.md` §8.14). La prueba de humo se
corre tras cada update antes que nada.

## Qué hacer
1. Copiar y adaptar la clase `Mcp` de `nfsmw2s&box/tools/sbox/publish_cars.py` y `tools/sbox/smoke_test.py` a
   `_scripts/sbox/` (sin modificar el original). Leer `LECCIONES_NFSMW.md` §4 antes.
2. Primera versión: abre el editor (o se conecta al abierto, mirando `editor_status`), monta `gtasa`
   (`await Sandbox.Mounting.Directory.Mount( "gtasa" )`), comprueba que el log diga que montó y junta los avisos.
3. Dejar puntos de extensión con nombre para lo que vendrá: una textura (02a), un modelo (02b), una colisión (02c),
   una zona del mapa (02e), una captura de cámara.
4. Documentar en `BITACORA.md` (tabla de herramientas) cómo correrla.

## Estado
- [x] Script copiado y adaptado (`_scripts/sbox/sbox_mcp.py`, `smoke_test.py`, `pasos/*.cs` como puntos de extensión)
- [x] Monta `gtasa` y reporta avisos
