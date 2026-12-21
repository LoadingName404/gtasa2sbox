---
modelo: opus
esfuerzo: high
depende: [03f (PR 8), 04d]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/Interiors/Interiors.cs, RenderWare/Code/GTA/Resource/World/Streaming/WorldStreamer.cs (SwitchAreaAsync), RenderWare/Code/GTA/Resource/World/Weather/TimeOfDay.cs (color extra), RenderWare/Code/GTA/Resource/World/Collision/ (si hace falta separar interiores); gtasa2sbox: docs/red.md, docs/interiores.md]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04g: interiores, muerte y multijugador

Lee antes `tareas/04_fidelidad/README.md`, `docs/interiores.md`, `docs/red.md` (§ 5.0 y § 5.5) y
`docs/fusion_renderware.md` § 03f, PR 8.

## Qué reporta el usuario (2026-12-20)
- **Si muere dentro de un interior, reaparece en Grove Street con el cielo del interior** (el color extra, el "inframundo") y
  **sin colisión en el suelo**.
- Pregunta de diseño: **¿cómo funcionan el clima y los interiores en multijugador?**

## Cómo está hoy (leído del código del fork)
- **Hora y clima:** globales. El host los decide y viajan por red (`TimeOfDay`, `Sync( FromHost )`).
- **Área (interior) y cielo del interior:** **locales a cada cliente.** `Interiors` mueve solo al jugador local, cambia el área del
  streamer (`SwitchAreaAsync`, que es `CGame::currArea`) y pone el color extra del timecyc (`StartExtraColour`). Nada de eso va por
  red: `docs/red.md` § 5.5 decidió que no hacía falta porque la colisión de todo el mapa, interiores incluidos, está cargada siempre
  (04d).
- **Salir de un interior** solo pasa al cruzar una puerta. Si el jugador reaparece, se teletransporta o usa noclip, el área, el
  cielo, el agua oculta y lo que dibuja el streamer siguen siendo los del interior. Por eso el bug.

## Consecuencias en multijugador que hay que resolver
1. **Jugadores en áreas distintas:** quien está afuera ve flotando en el cielo, sin el interior alrededor, a quien está adentro.
   Los interiores de SA están en otro lugar del espacio. Y al revés: quien está adentro ve a los de afuera "atravesando" su
   interior, si hay geometría del área 0 en la misma posición.
2. **Props spawneados dentro de un interior** se ven flotando para los demás.
3. **Interiores superpuestos:** hay que comprobar con los datos si varios interiores de áreas distintas ocupan el mismo espacio.
   Con toda la colisión cargada (04d), un jugador chocaría con la geometría de otro interior. El juego no filtra la colisión por
   área (§ 2 de `red.md`), pero tampoco tiene a dos jugadores en áreas distintas.
4. **El cielo del interior** es local, y está bien así. El clima global no debe pisarlo, y él no debe pisar el clima global.

## Cómo lo hace el juego (verificar)
- Al morir o al ser arrestado en un interior, el juego vuelve al área 0 y quita el color extra antes de reaparecer en el hospital o
  la comisaría. Buscar en gta-reversed `CRestart`, `CGameLogic::RestorePlayerStuffDuringResurrection`, `CPlayerInfo` y
  `CEntryExitManager` (dónde ponen `CGame::currArea = 0` y llaman a `CTimeCycle::StopExtraColour`).
- Referencia para varios jugadores: SA-MP usa "interior" y "virtual world" por jugador, y no muestra a quien está en otro. No hay
  que copiar código; sirve para saber qué espera un jugador de SA en multijugador.

## Qué hacer
1. **Arreglar el bug de la muerte**, como el juego. Cuando el jugador local reaparece, o termina fuera del interior por
   cualquier otro camino (teletransporte, noclip, comando de Sandbox), hay que volver al área 0:
   - `SwitchAreaAsync( 0, … )` en el streamer;
   - `StopExtraColour`;
   - el agua otra vez visible.

   Detectarlo de forma general (por ejemplo: el pawn local cambió, o su posición quedó fuera de la caja del interior actual) y no
   solo con un evento de muerte de Sandbox.
2. **Diseñar el multijugador de los interiores** y escribirlo en `docs/red.md` antes de programar. Recomendado, a decidir con el
   usuario:
   - el **área de cada jugador** viaja por red (propiedad sincronizada en su pawn o su conexión);
   - cada cliente **oculta** a los jugadores, props y ragdolls que no están en su área, como SA-MP. Los props guardan el área en
     la que se crearon;
   - si el censo del punto 3 encuentra interiores superpuestos, separar su colisión por área (tags de colisión por área, y cada
     jugador choca solo con la suya y con la del área 0 si corresponde);
   - el cielo extra sigue local a cada cliente; la hora y el clima siguen globales.
3. **Censo** con el arnés: cajas de cada área (instancias de cada `area` de los IPL) y qué pares se superponen.
4. Probar:
   - morir dentro de un interior y reaparecer: cielo, colisión y agua del exterior;
   - teletransportarse afuera con noclip: lo mismo;
   - con dos clientes (lo hace el usuario): uno adentro y otro afuera. No se ven entre sí (o lo que se decida) y ninguno cae.

## Criterio
- Morir en un interior lleva al exterior con el cielo, la colisión y el agua correctos.
- En multijugador, cada jugador ve y choca solo con lo de su área, y el clima sigue igual para todos.
- El usuario lo prueba con dos clientes.

## Estado
- [ ] Comportamiento del juego al morir en un interior documentado
- [ ] Bug de la muerte y de la salida por otros caminos arreglado
- [ ] Censo de áreas superpuestas
- [ ] Diseño de red de los interiores acordado con el usuario
- [ ] Área por red y ocultar lo de otras áreas
- [ ] Probado con dos clientes
