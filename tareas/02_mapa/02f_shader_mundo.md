---
modelo: opus
esfuerzo: high
depende: [02b]
toca: [sbox/gtasa_mount/Assets/shaders/, sbox/gtasa_mount/Code/Materials/, _scripts/embed_mount_shaders.py]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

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
- [ ] Shader con prelight día/noche
- [ ] Alfa correcto (árboles, rejas, vidrios)
- [ ] Fuente incrustada
