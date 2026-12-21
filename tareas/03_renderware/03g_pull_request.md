---
modelo: sonnet
esfuerzo: medium
depende: [03c (por cada PR listo), 03d, 03e, 03f]
toca: [sbox-mounts: README.md (tabla de juegos), RenderWare/ (solo estilo); gtasa2sbox: docs/fusion_renderware.md (textos de los PR)]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03g: preparar los pull requests a Facepunch

Lee antes `tareas/03_renderware/README.md`, `docs/fusion_renderware.md` § "PRs" y su `CONTRIBUTING.md`
(https://github.com/Facepunch/sbox-public/blob/master/CONTRIBUTING.md).

**Decisión de la 03b:** van **10 PRs acotados** (tabla en `docs/fusion_renderware.md`), uno por cada parte de la 03c a la 03f.
No hace falta esperar a terminar todo: cada PR se prepara cuando su subtarea quedó probada por el usuario. Antes del primero,
el usuario tiene que tener respuesta de Facepunch al mensaje de la 03a (base `renderware` o `main`, y cómo lo quieren).

## Por cada PR
1. Una rama propia en el fork (`renderware-gtasa-<tema>`), desde la base que haya dicho Facepunch, con solo los commits de ese
   PR. Las ramas se crean con el usuario: commit y push solo si él lo pide.
2. Estilo:
   - correr `dotnet format` con su `.editorconfig`, solo sobre los archivos del PR;
   - todo en inglés, y `APROXIMACIÓN:` pasa a `APPROXIMATION:`;
   - sin rutas privadas, logs ni datos del juego;
   - sin direcciones del ejecutable donde no hagan falta (dejar el nombre de la función del juego).
3. Revisar el diff contra la base: nada fuera de `RenderWare/` salvo el `README.md`. Commits agrupados, con buen mensaje.
4. Comprobar:
   - el arnés da 0 diferencias;
   - los validadores pasan con `--tool fork`;
   - compila en el editor;
   - III y VC cargan como antes (si no están instalados, decirlo en el PR);
   - el usuario lo probó.
5. Redactar en inglés el título y la descripción (en `docs/fusion_renderware.md`, sección por PR):
   - qué hace y por qué (el comportamiento del juego que porta);
   - cómo probarlo;
   - qué juegos y versiones se probaron (SA de Steam, build 459558; III y VC si están instalados);
   - qué queda afuera;
   - créditos a las referencias usadas (gta-reversed, re3/reVC, librw, DragonFF, GTAMods).

## Con el primer PR que se vea en el juego (PR 4)
Agregar Grand Theft Auto III, Vice City y San Andreas a la tabla "Supported games" de su `README.md`, bajo "RenderWare", con
las marcas que correspondan de verdad.

## El usuario
**El push al fork lo autoriza el usuario y el PR lo abre él.** Nunca se empuja a `upstream`.

## Estado
| PR | Rama lista | Texto redactado | Enviado por el usuario |
|---|---|---|---|
| 1 lectores RW | [ ] | [ ] | [ ] |
| 2 datos GTA | [ ] | [ ] | [ ] |
| 3 fuga de la escena | [ ] | [ ] | [ ] |
| 4 streaming SA | [ ] | [ ] | [ ] |
| 5 hora, clima, shader | [ ] | [ ] | [ ] |
| 6 agua | [ ] | [ ] | [ ] |
| 7 luces 2DFX | [ ] | [ ] | [ ] |
| 8 interiores | [ ] | [ ] | [ ] |
| 9 vegetación | [ ] | [ ] | [ ] |
| 10 objetos | [ ] | [ ] | [ ] |
