---
modelo: sonnet
esfuerzo: low
depende: []
toca: [sbox/gtasa_mount/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **low**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 01b: mount mínimo visible en s&box

## Qué hacer
1. Pedirle al usuario que cree la junction (comando en `00_COMUN.md`, sección s&box) y la de formatos
   (`_scripts\link_formats.bat`).
2. Abrir s&box y buscar en el log que `gtasa` aparece instalado y monta (mensaje de `GtaSaMount`).
3. Comprobar con `sbox-cli run_csharp`: `await Sandbox.Mounting.Directory.Mount( "gtasa" );`.
4. Comprobar si `SteamAppId => 12120` muestra el arte del juego en el menú de mounts.

## Estado
- [x] `.sbproj` tipo `mount`, `Assembly.cs`, `GtaSaMount.cs` (2026-12-10)
- [x] Junctions creadas por el usuario
- [x] Montado en el editor (2026-12-10): `Mounting.Directory.Mount("gtasa")` → installed=True mounted=True; log `[gtasa] Montando GTA SA. Ejecutable: gta-sa.exe (Steam)`
- [ ] Arte del juego en el menú de mounts (lo comprueba el usuario a ojo)
