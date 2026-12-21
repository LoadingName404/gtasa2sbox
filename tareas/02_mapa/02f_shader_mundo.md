---
modelo: opus
esfuerzo: high
depende: [02b]
toca: [sbox/gtasa_mount/Assets/shaders/, sbox/gtasa_mount/Code/Materials/, _scripts/embed_mount_shaders.py]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02f: shader del mundo

## Qué hacer
1. Leer `nfsc2sbox/docs/borealis.md` y `nfsc2sbox/docs/shaders.md` y copiar lo necesario a `docs/`. Shader Slang en
   **módulo autónomo**, con **pocos combos** desde el principio y parámetros con prefijo `g_*Gta*`.
2. Prelight de día (`Color`) y de noche (`TexCoord(n)`), mezclados por un parámetro global que pondrá la 02g; color
   del material del DFF; alpha test y alpha blend según el material/flags del IDE; doble cara donde corresponda.
3. Las luces de s&box (sol) se suman encima de lo horneado: decidir con el usuario cuánto (`APROXIMACIÓN:`).
4. Fuente incrustada para el cliente: copiar y adaptar `nfsc2sbox/_scripts/embed_mount_shaders.py`.
5. Reemplazar el material provisional de la 02b.

## Referencias
`references/re/gta-reversed/source/game_sa/Pipelines/` (pipelines de edificios y de autos), `VisibilityPlugins.cpp`, `references/engine/librw`.

## Estado
- [x] Shader con prelight día/noche (`Assets/shaders/gtasa_world.shader`; globales con `GtaWorldLighting` para la 02g)
- [x] Alfa correcto (árboles, rejas, vidrios): mezcla + recorte en 140/100 como el juego, dos caras con el flag del IDE.
  Probado en el editor (rejas, árboles, edificios); falta que el usuario lo compare en juego.
- [x] Fuente incrustada (`_scripts/embed_mount_shaders.py` → `Code/Materials/Generated/ShaderSources.cs`)
- [x] Material provisional de la 02b reemplazado (`Code/Materials/ModelMaterials.cs`); TXD del IDE + `txdp`
- [x] Cuánto sol de s&box sobre la luz horneada: decidido con el usuario (2026-12-12): 0 con prelight, 1 sin prelight
- Pendiente, fuera de alcance: MatFX envmap/reflexión SA, UV anim, 2º UV (ver `docs/shaders.md`)
