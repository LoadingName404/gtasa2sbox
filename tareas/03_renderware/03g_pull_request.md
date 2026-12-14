---
modelo: sonnet
esfuerzo: medium
depende: [03d, 03e, 03f]
toca: [sbox-mounts: README.md (tabla de juegos), RenderWare/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 03g: preparar el pull request a Facepunch

Lee antes `tareas/03_renderware/README.md` y su `CONTRIBUTING.md`
(https://github.com/Facepunch/sbox-public/blob/master/CONTRIBUTING.md).

## Qué hacer
1. Estilo:
   - correr `dotnet format` con su `.editorconfig`;
   - todo en inglés;
   - sin rutas privadas, logs ni datos del juego;
   - sin direcciones del ejecutable donde no hagan falta (dejar el nombre de la función).
2. Revisar el diff completo contra `upstream/renderware` o `upstream/main`, según lo que haya respondido Facepunch:
   - nada fuera de `RenderWare/` salvo el README;
   - commits agrupados y con buen mensaje (squash donde convenga).
3. Agregar Grand Theft Auto III, Vice City y San Andreas a la tabla "Supported games" de su `README.md`, bajo
   "RenderWare", con las marcas que correspondan de verdad.
4. Dividir en PRs revisables si la 03b lo decidió: por ejemplo, primero los lectores y la escena con streaming, y después
   hora y clima, interiores y objetos.
5. Redactar en inglés el título y la descripción de cada PR:
   - qué hace;
   - cómo probarlo;
   - qué juegos y versiones se probaron;
   - créditos a las referencias usadas.
6. **El push al fork lo autoriza el usuario y el PR lo abre él.** Nunca se empuja a `upstream`.

## Estado
- [ ] Estilo y revisión
- [ ] README de juegos
- [ ] PRs redactados
- [ ] Enviado por el usuario
