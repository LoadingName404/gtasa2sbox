---
modelo: sonnet
esfuerzo: medium
depende: [02e, 02f, 02g, 02h]
toca: [_scripts/sbox/, docs/mapa_validacion.md]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02m: validación del mapa completo

## Qué hacer
1. Recorrido por script (`run_csharp`): lista de puntos por zona (de `info.zon`/`map.zon`, no a mano), en cada uno
   espera a que cargue, captura y anota huecos, modelos sin textura, colisión ausente (traza al suelo) y tiempos.
2. `docs/mapa_validacion.md`: tabla por zona con su estado y las capturas en `extracted/`.
3. Pasarle al usuario la lista de lugares a comparar contra el GTA SA original, con hora y clima.
4. Sumar "cargar una zona" a la prueba de humo (01e).

## Estado
- [ ] Recorrido por script
- [ ] Informe por zona
