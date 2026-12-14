---
modelo: opus
esfuerzo: high
depende: [03b, 03c]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 03d: el mundo con streaming y LOD dentro de su `WorldLoader`

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md`. **La 03b puede haber reescrito esta tarea**:
manda lo que diga ella.

## Qué hacer (borrador)
1. Lleva al fork nuestro streaming:
   - `WorldScanner`, `WorldLayout`, `StreamingMemory` y `WorldRules` de la biblioteca;
   - `GtaWorldStreamer` del mount;
   - el arreglo del popping y la distancia 1,8 de la 02k.

   Combínalo con su agrupado por celdas como haya decidido la 03b.
2. Los puntos de aparición: los de ellos (`RestartPoints`, hospitales y policía) y el nuestro de Grove Street. Elige
   uno y anótalo.
3. III y VC: el streaming funciona para los tres si la 03b lo decidió así. Si no, ellos conservan su carga de una vez.
4. Mide con el recorrido de la 02e/02k. El criterio de la 02k se mantiene: 0 huecos y sin cuadros de más de 34 ms.

## Criterio
- El usuario recorre San Andreas desde el fork a pie y en vehículo, sin huecos ni popping.
- Lo compara con gtasa2sbox y con el juego.

## Estado
- [ ] Pendiente de la 03b
