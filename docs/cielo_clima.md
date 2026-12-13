# Hora, clima, luz, niebla y cielo (tarea 02g)

s&box no trae un sistema de hora ni de clima: tiene piezas fijas (`DirectionalLight`, `AmbientLight`, `Fog`,
`SkyBox2D`, `Tonemapping`). La 02g porta el de GTA SA y mueve esas piezas cada cuadro.

| Pieza del juego | Port | Dónde |
|---|---|---|
| `timecyc.dat` (`CTimeCycle::Initialise` 0x5BBAC0) | `TimeCycFile` | `src/GtaSaFormats/Formats/Data/TimeCyc.cs` |
| `CClock` | `GameClock` | `Formats/Weather/GameClock.cs` |
| `CWeather` | `GameWeather` | `Formats/Weather/GameWeather.cs` |
| `CColourSet` | `ColourSet` | `Formats/Weather/ColourSet.cs` |
| `CTimeCycle` (colores, cajas `tcyc`, sol) | `GameTimeCycle` | `Formats/Weather/GameTimeCycle.cs` |
| `CClouds::RenderSkyPolys`/`Render`, coronas del sol, `CCoronas::LightsMult` | `GameSky` | `Formats/Weather/GameSky.cs` |
| `SetLightsWithTimeOfDayColour`, niebla, cielo, exposición | componente `GtaTimeOfDay` | `sbox/gtasa_mount/Code/Weather/` |
| Dibujo del cielo | `gtasa_sky.shader` | `sbox/gtasa_mount/Assets/shaders/` |

La lógica del juego vive en la biblioteca (sin tipos de s&box) para poder simularla sin el editor:
`GtaSaTool timecyc-sim` corre un día entero en un segundo.

## timecyc.dat

Formato y validación en [formatos.md](formatos.md#timecycdat--formatsdatatimecyccs-tarea-02g). Resumen: 23 climas × 8
horas (0, 5, 6, 7, 12, 19, 20, 22), 52 columnas leídas con un `sscanf` cuyas variables se reutilizan entre líneas.

- El de PC no trae la columna 52 (`DirectionalMult`): el ejecutable usa basura de la pila. **APROXIMACIÓN:** 1,0 (lo que
  dicen 180 de las 184 filas de `timecycp.dat`). Afecta solo a la intensidad de la luz direccional.
- La línea 320 (SANDSTORM_DESERT 22:00) está rota en el archivo de Rockstar (`255` en vez de tres valores): el juego lee
  20 campos y el resto queda con los de la fila anterior (SANDSTORM 20:00). El lector lo reproduce.
- `timecycp.dat` (PS2) no lo abre el ejecutable de PC.

## Orden de un cuadro (`CGame::Process`)

`CClock::Update` → `CWeather::Update` → `CTimeCycle::Update` (= `CalcColoursForPoint(cámara)`) →
`CCoronas::DoSunAndMoon` + `CCoronas::Update` → `SetLightsWithTimeOfDayColour` → render (`RenderSkyPolys`,
`CClouds::Render`, mundo, coronas). `GtaTimeOfDay.OnUpdate` sigue ese orden.

`CTimer::ms_fTimeStep` = duración del cuadro / 20 ms, recortado a [0,00001; 3]. El componente lo calcula de
`Time.Delta`.

## Reloj (`CClock`)

1 minuto de juego = 1000 ms (`CClock::Initialise(1000)`); el juego arranca a las 12:00. `Update` avanza un minuto como
mucho por llamada; los segundos salen del tiempo desde el último minuto. `SetGameClock` pone la hora (lo usa el
componente cuando se edita la hora desde el menú).

## Clima (`CWeather`)

- Cuatro regiones + la de por defecto, por posición de la cámara (`FindWeatherRegion`): LV (x > 1000, y > 910),
  desierto (−850 < x < 1000, y > 1280), SF (x < −1430, −580 < y < 1430), LA (250 < x < 3000, −3000 < y < −850).
- Cada región tiene una lista de 64 climas (comparadas byte a byte con el exe en 0x8D5EB0…0x8D5FB0). Cuando el minuto
  vuelve a 0, el clima viejo pasa a ser el nuevo y el nuevo es el siguiente de la lista (o el forzado). Por encima de
  z 950 la lista no avanza.
- `InterpolationValue` = (segundos/60 + minutos)/60: la transición dura la hora entera.
- Derivados: lluvia y tormenta de arena (suben/bajan 0,005 por paso), `CloudCoverage`, `Foggyness`, `ExtraSunnyness`,
  arco iris (de nublado a soleado, primera media hora, de 7 a 20 h), viento, `WetRoads`, `TrafficLightsBrightness`.
- Relámpagos (solo con lluvia vieja y nueva): ráfagas que paran con 9,4 % por cuadro, empiezan con 0,6 %, parpadean
  cada 50 ms. **APROXIMACIÓN:** el juego tira los dados por cuadro (depende de los FPS; el limitador de PC lo deja en
  25); aquí se simula en pasos fijos de 1/25 s. Con relámpago el juego pone el ambiente en 1 y el horizonte (y la
  niebla) en blanco. Trueno y vibración: no (sin sonido todavía).

## Colores (`CTimeCycle::CalcColoursForPoint`)

1. Las 4 filas (hora actual y siguiente × clima viejo y nuevo) se mezclan: primero por hora, luego por clima. Los
   climas con esmog de LA se mezclan con su versión limpia según la altura de la cámara (de 20 a 220 m).
2. Cielo × `(1/LightsMult + 3)/4` (se aclara cuando el sol deslumbra), tope 255.
3. Sol: `VectorToSun = normalize(0,7 + sin a, −0,7, 0,2 − cos a)`, `a = minutos·π/720`. Sale del este-sureste,
   culmina hacia las 14 h y se pone hacia las 18:45.
4. Cajas `tcyc` de los IPL (8 en la instalación): colores extra (hora = `ExtraColor % 8`, clima 21 o 22), distancia de
   dibujo (hay 5) y multiplicador de LOD (hay 4), con caída por distancia (`Falloff`, z × 3).
5. Ambiente / 255. Arriba de z 200 la distancia de dibujo baja hasta 1000 (en z 500). Fuera de ±3000 el LOD se alarga.
6. `FogReduction` sube mirando hacia abajo (forward.z < −0,9) y estira la distancia de dibujo (tope 64 × 10,15625).
   Las cull zones (sin lluvia, túneles) no están: sin `InTunnelness` ni bajo el agua todavía.
7. El brillo del menú (256 por defecto) no cambia nada y no se porta.

## Luz (`SetLightsWithTimeOfDayColour`)

- Ambiente de edificios `Amb · LightsMult` y de objetos `Amb_Obj · LightsMult` → `GtaWorldLighting.SetAmbient` (shader
  del mundo, 02f). Balance día/noche → `GtaWorldLighting.SetDayNightBalance`.
- Luz direccional **fija**: `m_vecDirnLightToSun` = (cos −3π/4 · cos π/4, sin −3π/4 · cos π/4, sin π/4) ≈
  (−0,5; −0,5; 0,707), escrita en `CTimeCycle::Initialise` (verificado en el exe). No sigue al sol. Color gris
  `Illumination · 0,99609375 · LightsMult`. En s&box es un `DirectionalLight` sin sombras (el juego no las tiene).
- `AmbientLight` de s&box = `Amb_Obj` en lineal, para lo que no usa el shader del mundo (props y jugador de Sandbox).
  APROXIMACIÓN: el juego no tiene esos objetos.
- `CCoronas::LightsMult`: sube 0,03 por paso hasta 1 y baja 0,06 por paso (mínimo 0,6) mientras la corona grande del
  sol está en pantalla y sin edificios delante (`GetIsLineOfSightClear` solo con edificios → traza que ignora lo
  dinámico).

## Niebla

RenderWare: niebla lineal por profundidad de vista, color = cielo de abajo (`GetFogRed` = `m_nSkyBottomRed`), de
`FogStart` (puede ser negativo: niebla ya en la cámara) a `FarClip`, que también es el plano lejano de la cámara. En
s&box: `Fog` en modo distancia, métrica `ViewDepth`, exponente 1, opacidad máxima 1, sin afectar al cielo; el
componente pone el ZFar de la cámara en `FarClip` (opción `LimitCameraFarClip`). APROXIMACIÓN: s&box mezcla la niebla
en lineal; el juego en gamma.

## Cielo (`gtasa_sky.shader` en un `SkyBox2D`)

Todo en gamma, sumado y saturado como en el framebuffer de 8 bits del juego, y pasado a lineal al final.

- **Degradado** (`RenderSkyPolys`): planos verticales a 30 m delante de la cámara según su frente horizontal. Con
  `g = alto/distancia` sobre esos planos: g ≥ 0,5 arriba; 0,5…0 degradado arriba→horizonte; 0…−0,1 horizonte;
  −0,1…−0,3 horizonte→gris; debajo gris. El gris (`m_BelowHorizonGrey`, 30–60 según la hora) se acerca al horizonte
  con la altura de la cámara (25…105 m) o la niebla. APROXIMACIÓN: los planos del juego miden ±42 m de ancho; aquí el
  degradado no tiene bordes.
- **Sprites** (`CSprite`, aditivos ONE/ONE; tamaño en pantalla `W/z·70/FOV`): en s&box son cuadros en el plano de la
  vista de 1,4 × 1,05 m por unidad de tamaño (= el juego a FOV 70 en 4:3). Texturas de `particle.txd` (fondo negro):
  - Sol: dos coronas `coronastar` en `cámara + VectorToSun · FarClip · 0,95` (así su tamaño aparente depende de la
    distancia de dibujo, como en el juego): núcleo `SunCore`, tamaño `SunSize · 2,7335`, visible si z > −0,1; corona
    `SunCorona`, `SunSize · 6`, si z > 0 y sin edificios delante. Se desvanecen 1,5 por paso (3,4 s). Con niebla, alto
    × (1 + Foggyness) y color ÷ eso. Sin destellos de lente (pendiente).
  - Luna `coronamoon` en `cámara + (0, −100, 15)` (al sur), tamaño 10 (`MoonSize` 3 · 2 + 4), de **0:00 a 7:20** con el
    máximo a las 3:40 (220 minutos; el comentario de gta-reversed "20:20–3:40" está mal, verificado en el exe). Color
    (b, b, 0,85·b) apagado por nubosidad y niebla. En PC las fases no funcionan (el framebuffer no tiene alfa): luna
    llena siempre.
  - Estrellas del logo R* (`coronastar`): 11 formando la R al este (x = 100) y el asterisco grande, de 22 a 6 h
    (aparecen durante la hora 22, se van durante la hora 5). Parpadean (`rand()` por cuadro; aquí sorteado a 25 Hz).
    La nubosidad no las apaga.
  - 12 nubes bajas `cloud1` a 800 m en horizontal y a 40–142 m de altura absoluta, 448 × 42 m, color `LowClouds`
    apagado por nubosidad, niebla y cielo muy despejado.
  - Arco iris: 6 líneas de colores en (i · 1,5; 100; 5) × `Rainbow`.
- **No portado** (propuestas): nubes volumétricas (`cloudhigh`), nubes de abajo desde altura (`cloudmasked`), niebla
  móvil, estela de estrella fugaz, destellos de lente del sol, reflejo del sol en el agua (02h), lluvia y arena
  (partículas), calima.

## Exposición

El juego escribe su color en gamma tal cual. `Tonemapping` global (volumen infinito) en modo `Linear`, sin
autoexposición (Sandbox trae AgX con autoexposición: aclara la noche).

## Componente `GtaTimeOfDay`

Propiedades editables desde el menú de Sandbox (`ClientEditable`) y sincronizadas desde el host
(`Sync(SyncFlags.FromHost)`): `Hour`, `Minute`, `FreezeTime`, `SecondsPerGameMinute` (1 = el juego), `Weather`
(automático o uno fijo con `ForceWeatherNow`). Los clientes corren su reloj y toman el clima viejo/nuevo del host.
Opciones: `CameraOverride` (cámara que hace de `TheCamera`), `LimitCameraFarClip`, `SunShadows`, `TakeOverScene`
(apaga cielos, soles, ambientes y nieblas que ya tenga la escena). API para el streamer (02e): `GtaTimeOfDay.Current`,
`FarClipMeters`, `LodDistMult`.

## Herramientas

- `GtaSaTool timecyc-dump [--archivo timecycp.dat] [--tsv extracted/..] [--fila clima,hora]`.
- `python -I _scripts/timecyc_validate.py [--archivo timecycp.dat]`: compara el lector con el `sscanf` de la CRT.
- `GtaSaTool timecyc-sim [--clima N] [--pos x,y,z] [--cada minutos]`: un día con el port.
- Paso `cielo` de `_scripts/sbox/smoke_test.py` y `python -I _scripts/sbox/cielo_capturas.py` (capturas en Play en
  `extracted/capturas/02g/`).
