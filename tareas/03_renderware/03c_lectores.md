---
modelo: sonnet
esfuerzo: high
depende: [03b]
toca: [sbox-mounts: RenderWare/Code/RenderWare/Formats/, RenderWare/Code/GTA/Formats/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 03c: unificar los lectores de formato

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` (diseño de la 03b). **La 03b puede haber
reescrito esta tarea**: manda lo que diga ella.

## Qué hacer (borrador)
1. Por cada formato, deja **un solo lector** en el fork, como decidió la 03b:
   - el suyo, ampliado con lo que le falte del nuestro;
   - o el nuestro, traducido a su estilo y en inglés.
2. Formatos que solo tenemos nosotros: IPL binario, `object.dat`, `plants.dat` y `procobj.dat`, ENEX, Breakable,
   `surfinfo`. Se agregan en `Code/GTA/Formats/` o en `Code/RenderWare/Formats/`, según sean del juego o del motor.
3. Sus cargadores (modelo, textura, mapa) tienen que seguir funcionando para III, VC y SA.
4. Valida con `GtaSaTool` sobre toda la instalación: mismos conteos y valores que antes.

## Criterio
- Toda la instalación de SA se lee sin errores con los lectores del fork.
- III y VC siguen cargando.
- El usuario confirma que el mapa se ve igual que al final de la 03a.

## Estado
- [ ] Pendiente de la 03b
