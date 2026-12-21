---
modelo: opus
esfuerzo: high
depende: [03e, 03h]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/Weather/ (opción de estilo), RenderWare/Assets/shaders/renderware.shader, RenderWare/Assets/shaders/ (post-proceso nuevo); gtasa2sbox: references/misc/skygfx (clon)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04b: gráficos de PS2 como opción (SkyGfx)

Lee antes `tareas/04_fidelidad/README.md` (licencias).

## Qué pide el usuario
Poder ver San Andreas con los gráficos de la versión de PS2, como hace el mod **SkyGfx** (https://github.com/aap/skygfx).

## Referencia
- Clonar `aap/skygfx` en `references/misc/skygfx`, con `--depth 1`. Lo autorizó el usuario el 2026-12-17. Agregarlo a
  `_scripts/clone_all.sh` y a `docs/referencias.md`.
- **No tiene licencia:** se lee y se porta el comportamiento, sin copiar código.

## Qué hacer
1. **Inventario de SkyGfx.** Qué cambia frente al PC y de qué datos sale. Lo conocido, a verificar:
   - **filtro de color de PS2**: post-proceso con los colores `PostFx1`/`PostFx2` del timecyc. El PC los aplica distinto;
     la 02g ya los lee;
   - **iluminación de edificios de PS2**: cómo se combinan el prelight y el ambiente; difiere del pipeline de PC de la
     02f/03e;
   - **radiosidad o brillo de PS2**: el "bloom" de PS2;
   - **niebla y distancia de PS2**;
   - pipeline de vehículos y de peds: anotarlo para las fases de vehículos y peds, no hacerlo ahora;
   - otras opciones: grano, rastros (trails), reflejos.
2. Decidir con el usuario qué entra en la primera versión. Recomendado: filtro de color, iluminación de edificios y
   radiosidad.
3. Implementarlo como **opción** (por ejemplo `GraphicsStyle = PC | PS2` en `TimeOfDay` o en un componente propio). Por
   defecto queda lo que el usuario elija.
   - Los post-procesos van como componentes de post-proceso de s&box.
   - La iluminación va como variante de `renderware.shader`. Coordinar con la 04a si las dos tocan el shader.
4. Capturas del mismo punto y hora en PC (nuestro), en PS2 (nuestro) y en SkyGfx, si el usuario puede correrlo en la
   instalación con mods.

## Criterio
- Con la opción PS2, el mapa se parece a SkyGfx en PS2 en los mismos puntos y horas: Grove Street al atardecer, el
  centro de LS al mediodía, el Strip de noche.
- El usuario lo compara.
- Con la opción PC, todo queda como antes.

## Estado
- [ ] SkyGfx clonado e inventariado
- [ ] Alcance acordado con el usuario
- [ ] Filtro de color
- [ ] Iluminación de edificios de PS2
- [ ] Radiosidad
- [ ] Comparado por el usuario
