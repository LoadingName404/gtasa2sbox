---
modelo: opus
esfuerzo: high
depende: [03j, 03e]
toca: [sbox-mounts: RenderWare/Assets/shaders/renderware.shader (variante de edificios), RenderWare/Code/GTA/Resource/World/Weather/ (sol y ambiente), RenderWare/Code/GTA/Resource/World/Effects/ (luces 2DFX), RenderWare/Code/GTA/Resource/World/Streaming/WorldStreamer.cs (sombras de los renderers)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04f: iluminación dinámica entre el mapa, el jugador y los props

Lee antes `tareas/04_fidelidad/README.md`, `docs/shaders.md`, `docs/luces_2dfx.md` y `docs/fusion_renderware.md` § 03e y § 03h.

## Qué reporta el usuario (2026-12-20)
- **El mapa no ilumina al jugador ni a los props spawneados.** El sol, el ambiente y las luces del mapa no los afectan como se
  esperaría.
- **Las luces dinámicas no iluminan el mapa.** Al prender la linterna, solo se iluminan los props spawneados; los edificios y el
  suelo quedan igual.

## Por qué pasa (a verificar)
- Los edificios de SA usan el pipeline del juego (02f/03e, `F_GTA_BUILDING`): prelight día/noche + `Amb` del timecyc, **sin
  luces del motor**. Es 1:1 con el juego, que no ilumina los edificios con luces dinámicas. Pero en Sandbox se ve roto: la linterna
  y las luces de los props no tocan el mapa.
- Para el jugador y los props, `TimeOfDay` crea una `DirectionalLight` y una `AmbientLight` desde el timecyc. Hay que comprobar
  cuánto aportan de verdad (color, intensidad, exposición fija).
- Las luces 2DFX del mapa (farolas, ventanas) se dibujan solo como coronas. Las luces puntuales están apagadas por decisión de la
  02i (rendimiento y la NVIDIA colgada; ver el arreglo de s&box del 2026-12-19, "Bound the point light shadow face loop").
- Las sombras del mapa sobre el jugador dependen de si los renderers de los edificios proyectan sombra.

## Cómo lo hace el juego (referencia de lo que es 1:1)
- Peds y vehículos: luz direccional del sol (`m_vecDirnLightToSun` / colores del timecyc), ambiente y hasta varias luces puntuales
  cercanas (`CPointLights`: las 2DFX de farolas, faros, explosiones) en `SetLightsForInfraredGoggles`/`SetLightingFromCol` y
  `ActivateDirectional`/`SetLightColoursForPedsCarsAndObjects`. Buscarlo en gta-reversed (`CRenderer`, `CPointLights`,
  `Lights.cpp`).
- Edificios: solo prelight. Las luces dinámicas sobre el suelo se dibujan como manchas proyectadas (`CShadows`: faros,
  linterna de policía, explosiones).

## Qué hacer
1. **Medir el estado actual**, con capturas de noche y de día en Grove Street, con el jugador y un prop:
   - qué luces hay en la escena y con qué valores;
   - si los edificios proyectan sombra.
2. **El mapa ilumina al jugador y a los props**, como en el juego:
   - sol y ambiente del timecyc con la intensidad correcta frente a los edificios (que se vean del mismo brillo que el mapa a
     la misma hora);
   - de noche, luces puntuales de las 2DFX cercanas al jugador (pocas, sin sombra, solo en un radio corto, como `CPointLights`),
     o la aproximación que decida la tarea, medida en rendimiento;
   - sombras del mapa sobre el jugador y los props, si no cuesta demasiado.
3. **Las luces dinámicas iluminan el mapa** (`APPROXIMATION:`, a pedido del usuario: en el juego los edificios no reciben luces
   dinámicas). Agregar a la variante de edificios la suma de las luces dinámicas del motor (linterna, luces de props, explosiones)
   sobre el prelight, sin cambiar cómo se ve el mapa sin ellas. Que sea una opción y quede activada por defecto.
4. Rendimiento: medir el tiempo de cuadro en el recorrido Grove → Downtown de día y de noche, antes y después.

## Criterio
- De día, el jugador y los props se ven iluminados por el sol como el mapa que los rodea. De noche, las farolas cercanas los
  iluminan.
- La linterna ilumina las paredes y el suelo del mapa.
- Sin el jugador ni luces dinámicas cerca, el mapa se ve igual que antes.
- El usuario lo prueba de día y de noche.

## Estado
- [x] Estado actual medido (`fork_iluminacion.py --nombre antes`; sin sombras del sol, `mult` = 1 en peds y props, linterna sin
  efecto en el mapa)
- [x] Sol y ambiente sobre el jugador y los props (`SetupLightingForEntity`: brillo de contacto de la colisión, antiluces,
  `Amb_Obj`/`Illumination` × `mult`, gamma → lineal)
- [x] Luces 2DFX cercanas sobre el jugador y los props (hasta 8 `PointLight` sin sombra, port de `CPointLights::AddLight`; los
  edificios las ignoran porque ya están en su prelight)
- [x] Luces dinámicas sobre el mapa (`renderware_building.shader`, gancho `Light`; opción `TimeOfDay.DynamicLightsOnMap`, prendida)
- [x] Rendimiento medido (recorrido de día y de noche, con y sin: sin diferencia; sombras del sol +0,7 ms de GPU, apagadas)
- [ ] Probado por el usuario

Hecho en el fork, sin commit. Detalle, cifras y aproximaciones en `docs/iluminacion.md`; pendiente 36 de `BITACORA.md`.
