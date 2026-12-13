# Luces 2DFX y coronas (tarea 02i)

Port de `CEntity::ProcessLightsForEntity` (0x6FC7A0), `CCoronas::RegisterCorona` / `Update` / `Render` y `CRegisteredCorona::Update`
(0x6FABF0) de gta-reversed. Sin editor se valida con `GtaSaTool fx2d-census`.

## Qué hace el juego
- El efecto 2DFX de tipo **luz** (`Dff2dLight`, 80 B) está en la geometría del atómico de objeto (`DffFile.ObjectEffects`); la
  posición es del modelo. 2 139 luces en 297 modelos (2 203 en todos los DFF: 64 están en geometrías que el juego descarta).
  Todas con la textura `coronastar` (de `particle.txd`, `mount://gtasa/txd/particle/coronastar.vtex`).
- Para cada entidad **dibujada** (lista de render, `PreRender`), si no está volcada (`up.z ≥ 0,96`): por cada efecto,
  - **Horario:** `AtDay && AtNight` → siempre; solo `AtDay` → con `LightFade = 1 − balance` mientras balance < 1; solo `AtNight` →
    `LightFade = balance` mientras balance > 0. `balance` = `GetDayNightBalance` (noche hasta las 6, día 7–20, noche desde las 21).
    Sin ninguna de las dos banderas no se prende nunca (el censo: 1 026 solo noche, 727 día y noche, 215 solo día).
  - **Destello** (`e2dCoronaFlashType`): 0 fija; 1/2 aleatorio (con `seed = m_nRandomSeed ^ tabla[C % 8]`); 3/4/5 intermitente a
    4×/2×/1× (`(ms + C·128/256/512) & 0x200/0x400/0x800`); 6 "desconocido"; 8 cruce de tren (solo con script); 9 puentes;
    10 solo lluvia (`TimeFade = Rain`); 11–13 ciclos de 10 s que dependen de la posición. 7 (semáforo): no hace nada aquí.
  - **Parpadeos** de las banderas (`Blinking1/2/3`), `CheckDirection` (solo se ve desde el lado al que apunta, `offset · (cámara − corona)`).
  - **Corona:** color × `SpriteBrightness / 10 · brillo`, alfa = `LightFade · 255`, tamaño `CoronaSize`, alcance `CoronaFarClip`
    (distancia horizontal), acercada 0,8 m a la cámara, desvanecido 15/paso (20 ms), `OnlyLongDistance` = `neonFade` (no se ve a
    menos de 35 m, entra entre 35 y 50), `CheckObstacles` = línea de vista contra lo estático. Con `ApplyOnVersion` registra la
    corona negra (lámpara apagada, que además sirve de "pie" del desvanecido).
  - **Luz puntual** (`CPointLights::AddLight`), sombra estática y luces de niebla: ver APROXIMACIONES.
  - `EFFECT_SUN_GLARE`: corona del color del sol (`SunCore`) según el ángulo con el sol y `CWeather::SunGlare` (solo con sol).
- **Corona** (`CRegisteredCorona`): 64 como máximo. Al dibujar: fuera de pantalla si `CalcScreenCoors` falla (< near + 1 o ≥ far
  clip) o el centro queda fuera; la intensidad es `FadedIntensity · clamp((far − z) / (far/2))` (plena hasta la mitad de su alcance);
  se estira y oscurece con niebla (`scale = min(40, z) · Foggyness / 40 + 1`); nada a menos de 1,3 m, entra entre 1,3 y 2,3 m. El
  tamaño en pantalla es `tamaño · ancho/z · 70/FOV`: con el FOV de 70° del juego, **medio lado = tamaño × 1,4 m**.

## En el mount (`sbox/gtasa_mount/Code/World/Effects/`)
- `ModelLights`: luces por modelo, llenado por `DffModelLoader.Build` (ya lee el DFF).
- `GtaCoronas` (componente, en la escena de San Andreas): cada cuadro recorre `GtaWorldStreamer.ForEachDrawn`, evalúa
  `Light2dLogic.Process`, registra en `CoronaPool`, actualiza el pool (línea de vista con `Scene.Trace`, desde 0,3 m hacia la
  cámara para no chocar con el poste) y dibuja 64 `SpriteRenderer` aditivos, uno por corona. Estado de solo lectura:
  `Entities`, `Evaluated`, `LightsOn`, `Registered`, `Drawn`, `Dropped`, `Milliseconds`. Medido: 0,3–0,5 ms por cuadro.
- Biblioteca: `Formats/World/Lights2d.cs` (`Light2dLogic`, `CoronaPool`, banderas de `Dff2dLight`), `DffFile.ObjectEffects`.

## `tobj`
Ya lo hacía la 02e: `WorldScanner` no dibuja un `tobj` fuera de `[TimeOn, TimeOff)` con la hora del reloj de `GtaTimeOfDay`
(`WorldRules.IsVisibleAtHour`, `CClock::GetIsTimeInRange`), cada cuadro; al cambiar la hora se prende o apaga solo.

## APROXIMACIONES
- **Frustum:** el juego solo procesa las entidades de la lista de render (dentro del frustum); la nuestra es un círculo de 360°.
  Se filtran las luces por el frustum de la cámara con 1,5× de margen (`InView`); sin eso las luces de atrás llenaban las 64 coronas.
  Sin `bChangeBrightnessImmediately` (al girar la cámara las coronas entran con el desvanecido de 0,3 s).
- Prueba de profundidad: el sprite siempre se oculta tras el mundo; el juego solo lo hace con las de línea de vista.
- Color: el juego suma en gamma; el sprite pasa su color a lineal (`Lin`). `Brightness` de `GtaCoronas` ajusta a ojo.
- Destello 11–13: gta-reversed escribe `9 * (offset % 10000 / 10000)` (siempre 0, error de transcripción); se usa
  `9 * (offset % 10000) / 10000`.
- Sin sombras estáticas de luz (`StoreStaticShadow`), reflejos en calle mojada, flares de faros ni luces de niebla. Semáforos
  (`CTrafficLights`) y cruces de tren (script) sin portar: sin tráfico ni scripts.
- Partículas fijas (`Particle` 2DFX, 64 en el mapa: humo, vapor, fuentes…): **no hechas**, necesitan `effects.fxp` (formato por
  leer). Propuesta en `tareas/README.md`.
- Luces puntuales de s&box (`GtaCoronas.PointLights`): hechas pero **apagadas**, ver pregunta pendiente.
