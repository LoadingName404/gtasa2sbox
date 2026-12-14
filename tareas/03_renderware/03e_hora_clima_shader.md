---
modelo: opus
esfuerzo: high
depende: [03b, 03c]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/WorldLoader.Environment.cs, RenderWare/Assets/shaders/, RenderWare/Code/GTA/Weather/ (nuevo)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 03e: hora, clima, cielo, niebla y shader del mundo

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md`. **La 03b puede haber reescrito esta tarea**:
manda lo que diga ella.

## Qué hacer (borrador)
1. Ellos construyen el mundo a una hora fija (13:00, SUNNY) con `TimeCycle.Get( weather, Hour )`. Hay que llevar
   nuestro reloj y clima dinámicos:
   - `GtaTimeOfDay`, `GtaWeatherData`, `GameTimeCycle`;
   - el cielo `SkyShader`.

   Que el usuario pueda cambiar la hora y el clima.
2. Shaders:
   - ellos tienen `renderware.shader`, `renderware_world.shader`, `renderware_sky.shader` y `renderware_water.shader`;
   - nosotros tenemos `gtasa_world.shader` (prelight día/noche, alfa) y `gtasa_sky.shader`.

   Combina en los suyos lo que falte, como el segundo juego de colores de vértice que mezcla día y noche.
3. III y VC: los dos tienen timecyc, aunque con formato distinto (re3 y reVC). La 03b decide si se cubren ahora.
4. Pide capturas al mediodía, al atardecer y de noche, y compáralas con el juego.

## Criterio
- La hora y el clima cambian como en gtasa2sbox.
- El mapa se ve igual o mejor que en gtasa2sbox, comparado con el juego en los mismos puntos y horas.

## Estado
- [ ] Pendiente de la 03b
