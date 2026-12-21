# Iluminación entre el mapa, el jugador y los props (tarea 04f, 20-12-2026)

Todo en el fork (`C:\Users\wilia\proyectos\sbox-mounts`, rama `renderware-gtasa`, sin commit). Medido con
`_scripts/sbox/fork_iluminacion.py` (capturas y sondas en `extracted/capturas/04f_*`, no se versionan).

## Cómo lo hace el juego (gta-reversed y `re/gtasa_decomp/`)

- **Edificios** (pipeline de edificios, `CCustomBuildingDNPipeline`): sólo prelight día/noche + `Amb` del timecyc. Las farolas y
  el sol ya están horneados en los colores de vértice. **No reciben luces dinámicas**: faros, linterna y explosiones sobre el
  suelo son manchas proyectadas (`CShadows`). Objetos del mapa sin prelight (`m_bLightObject`): `CEntity::SetupLighting`
  (0x553DC0) prende la direccional con `SetLightColoursForPedsCarsAndObjects( 0.5 × antiluces )`.
- **Peds, vehículos y objetos** (`CRenderer::SetupLightingForEntity`):
  - `mult = (GetLightingFromCol( true ) × 0.95 + 0.05) × antiluces`;
  - `GetLightingFromCol( true ) = (AmbBeforeBrightness R+G+B) / 3 + m_fContactSurfaceBrightness`;
  - `SetLightColoursForPedsCarsAndObjects( mult )`: ambiente = `Amb_Obj × mult` (+ `BrightnessAdded`, 0 por defecto);
    direccional = `Illumination × 0,99609375 × LightsMult × mult`.
  - Todo se suma **en gamma** por vértice (luz de RW D3D9) y se recorta a 1.
- **Brillo de contacto** (`CPed::ProcessEntityCollision`, 0x5E2530): la colisión que pisa el ped trae `tColLighting` (dos
  nibbles, día y noche; `CollisionSurfaces.FromTrace` en el fork). El objetivo es `lerp( día, noche, DNBalance ) × 0,5 / 15` y el
  valor se acerca a razón `0,1 × timeStep` (la constante de 0x8D21E4 = 0,1, leída del exe 1.0 US). Por eso bajo un puente o en
  un callejón oscuro CJ se oscurece: es la "sombra" del mapa sobre los peds en el juego (los edificios no proyectan sombra).
- **Antiluces:** una luz 2DFX de color negro (`CPointLights::AddLight` con color 0) multiplica el `mult` de lo cercano por
  `distancia / radio`.
- **Luces puntuales** (`CPointLights`): `AddLight` sólo si la luz está a menos de radio + 15 m de la cámara; el color se apaga
  en el último 25 % de esa distancia; hasta 32. `GenerateLightsAffectingObject` las convierte en direccionales extra de
  intensidad 1 hasta la mitad del radio y lineal a 0 en el radio. El color de una 2DFX es
  `color × LightFade × TimeFade / 256` (`TimeFade` ya trae `SpriteBrightness / 10` y el parpadeo).
- `MAX_INVISIBLE_ENTITY_DISTANCE` = 30 m: las entidades fuera de pantalla a menos de 30 m igual pasan por `PreRender` (sus
  luces siguen prendidas detrás de la cámara).

## Qué había antes (medido, `04f_antes`)

- El sol era una `DirectionalLight` de color 1 sin sombras, y la `AmbientLight` era `Linear( Amb_Obj )`: el ped y los props se
  veían con `mult` = 1, mucho más claros que el mapa (de noche, esfera blanca (233, 224, 130) contra suelo (40, 29, 14)).
- `GtaObjectLightScale` y `GtaPrelitLightScale` no los fijaba nadie: leían 0, y los objetos del mapa sin prelight no recibían
  sol.
- La linterna casi no tocaba el mapa: suelo (40, 29, 14) → (42, 31, 17).
- Sin luces puntuales de las farolas (apagadas desde la 02i).
- Una "Point Light" de radio 3,3 m siempre prendida: el brillo de la physgun de Sandbox (`w_physgun/muzzle/wm-glow`). Es una
  luz dinámica más; ahora también ilumina el suelo cercano.

## Qué se hizo

- **`renderware_building.shader`** (nuevo): la variante de edificios sale de `renderware.shader` porque necesita el gancho
  `Light` y el compilador no acepta `Shade` con `Light` (ver `docs/borealis.md`). La luz del juego va en la emisión
  (`GameLight`: prelight, prelight + `Amb`, objetos sin prelight con `Amb_Obj` + sol × `GtaObjectLightMult`, o nada) y la luz del
  motor apagada (`DiffuseScale = SpecularScale = 0`). El gancho `Light` suma sólo luces puntuales y focos que **no** son del
  mapa: sin luces dinámicas cerca el color es el del juego, exacto. Opción `TimeOfDay.DynamicLightsOnMap` (atributo
  `GtaDynamicLightsOff`, prendida por defecto). Lo usan los edificios del mapa (`DffModelBuilder.BuildingShader`) y la hierba.
- **Luz de entidades** (`TimeOfDay.UpdateEntityLighting`, opción `LightFromCollision`): traza hacia abajo desde la cámara,
  lee el `tColLighting` de lo que pisa y porta el brillo de contacto y `mult` (`EntityLighting`). El sol y el ambiente de la
  escena son los del juego con ese `mult`.
- **Gamma contra lineal** (`TimeOfDay.LinearLight`): el juego suma `ambiente + luz × N·L` en gamma y s&box suma luz lineal.
  El ambiente va como `Linear( ambiente )` (el lado en sombra sale igual que en el juego) y cada luz como el lineal que da la suma
  del juego a N·L = 0,5, la media del hemisferio iluminado. Calibrado a N·L = 1, el lado al sol salía un tercio más claro a
  N·L 0,44.
- **Farolas sobre el jugador** (`Coronas`, opción `PointLights`, ahora prendida, hasta `WorldLighting.MaxMapLights` = 8):
  port de `AddLight` (radio + 15 m, fundido del 25 %, antiluces) con las 2DFX procesadas también fuera de pantalla a menos de
  30 m. Cada luz es una `PointLight` sin sombra, `Attenuation = 30000 / R²` (entera hasta R/2 como el juego, luego cae), color
  `LinearLight( color 2DFX, ambiente del ped )`. Sus posiciones van al shader (`GtaMapLight0..7`) y los edificios las ignoran:
  ya están en el prelight.
- **Sombras del sol:** `TimeOfDay.SunShadows` sigue apagada por defecto (el juego no tiene: sólo las de los peds y manchas).

## Resultados (`04f_despues3`, editor, esfera blanca y ped `male01` en Grove Street)

| Punto | `mult` | Lado al sol s&box / juego | Lado en sombra s&box / juego |
|---|---|---|---|
| 12 h bajo el puente | 0,507 | (196, 187, 180) / (163, 155, 149), N·L 0,44 | (114, 105, 98) / (106, 98, 92) |
| 19 h | 0,516 | (224, 224, 181) / (189, 189, 152) | (140, 140, 97) / (132, 132, 94) |
| 0 h, farola a 6 m | 0,259 | (125, 112, 78) / (86, 84, 63) sin la farola | (81, 69, 37) / (57, 55, 34) sin la farola |
| 23 h (2470, −1660) | 0,161 | (76, 74, 64) / (72, 70, 63), N·L 0,93 | (51, 49, 40) / (46, 44, 36) |

- Lo que queda de diferencia a N·L medio es la caída de s&box (no es Lambert puro) y el especular del material de la esfera.
- Linterna sobre el mapa: suelo (39, 28, 14) → (57, 48, 37) en Grove de noche; (16, 15, 9) → (44, 39, 25) junto a la farola.
- El mapa sin luces dinámicas: en la parte de arriba de las capturas (sin la esfera, el ped ni el arma), menos de 1,3 % de
  píxeles con más de 24 de diferencia contra `04f_antes` (follaje que se mece).
- Coronas con las luces puntuales: 0,45-0,6 ms de CPU.

## Rendimiento (recorrido Grove → Downtown, `fork_recorrido.py --hora H [--sin-04f] [--sombras]`)

Editor, 7 m/s, 985 m en 5 tramos de 200 m (logs `_scripts/sbox/logs/fork_recorrido_04f_*.log`, no se versionan). "Sin 04f"
apaga `LightFromCollision`, `DynamicLightsOnMap` y `Coronas.PointLights` (el shader de edificios nuevo sigue).

| Pasada | Cuadro: mediana / p95 (ms) | GPU: mediana (ms) | Huecos |
|---|---|---|---|
| 12 h, con 04f | 13,3-13,4 / 13,8-17,1 (el 17,1 es del tramo 0, con un hotload del editor en medio) | 1,7-1,8 | 0 |
| 12 h, sin 04f | 13,3-13,4 / 13,7-13,8 | 1,7 | 0 |
| 0 h, con 04f | 13,3 / 13,7-13,8 | 1,7-1,8 | 0 |
| 0 h, sin 04f | 13,3 / 13,7-13,8 | 1,7-1,8 | 0 |
| 12 h, con 04f y sombras del sol | 13,3-13,4 / 13,7-13,8 | 2,4-2,5 | 0 |

- El cuadro está topado por el refresco (75 Hz = 13,3 ms): la 04f no se nota; Coronas cuesta lo mismo con y sin luces
  puntuales (0,6 ms de CPU, lo que más pesa es la lógica de las 2DFX de la 03f).
- Las sombras del sol suman ~0,7 ms de GPU. Quedan apagadas: el juego no tiene, su direccional es **fija**
  (`m_vecDirnLightToSun`, suroeste a 45°, no sigue al sol del cielo) y se sumarían al oscurecimiento por el brillo de contacto.
  Con ellas prendidas, en el punto de Grove bajo el puente no cambió nada: hacia esa dirección el puente no tapa.

## Aproximaciones

- Un solo `mult` por cuadro, tomado de la colisión bajo la cámara, para todas las entidades (el juego lo calcula por entidad).
- La caída de las luces puntuales es la curva de s&box ajustada para que sea entera hasta R/2; el juego baja lineal.
- Gamma contra lineal: igual que el juego en el lado en sombra y a N·L 0,5; entre medio, la caída de s&box.
- Las luces de las farolas se reconocen en el shader por la dirección (`LightSample` no trae la posición): una luz dinámica en
  exactamente la misma recta que una farola no ilumina los edificios.
- Las luces dinámicas sobre el mapa (pedido del usuario; el juego no las tiene).
- Después de un hotload del código en el editor, el brillo de contacto queda fijo y las coronas no ven luces hasta volver a
  abrir la escena (sólo en desarrollo).
