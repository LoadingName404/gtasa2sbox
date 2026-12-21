---
modelo: opus
esfuerzo: high
depende: [03b, 03c]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Weather/ (nuevo), RenderWare/Code/GTA/Resource/World/Weather/ (nuevo), RenderWare/Code/GTA/Resource/World/WorldLoader.Environment.cs, RenderWare/Code/RenderWare/DffModelBuilder.cs, RenderWare/Code/GTA/Resource/TextureLoader.cs (solo MaterialLoader), RenderWare/Assets/shaders/renderware.shader, renderware_sky.shader]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03e: hora, clima, cielo y el pipeline de edificios del juego (PR 5)

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` § 03b ("Hora, clima y shader").

**Decisión de la 03b:**
- En SA, la hora fija (13:00, `BuildEnvironment`) pasa a ser nuestro componente dinámico.
- Los edificios de SA se iluminan como en el juego (02f): prelight día/noche con `DNBalance`, `Amb` del timecyc, sin luz
  direccional y el alfa del juego. Ellos usan el prelight como albedo dentro de la iluminación PBR, con sol.
- III y VC quedan como están.

Puede ir en paralelo con la 03d. Único archivo que podrían compartir: `RenderWare/DffModelBuilder.cs`, si el arreglo de la
fuga (PR 3) cae ahí. Ese commit va primero.

## Archivos
| Archivo del fork | Qué | De (gtasa2sbox) |
|---|---|---|
| `Code/GTA/Game/Weather/GameClock.cs`, `GameWeather.cs`, `GameTimeCycle.cs`, `ColourSet.cs`, `GameSky.cs` (nuevos) | port de `CClock`, `CWeather` (listas por zona), `CTimeCycle` (cajas `tcyc`, colores extra) y `CClouds`, sin dependencias del motor (lo compila el arnés: `timecyc-sim`) | `src/GtaSaFormats/Formats/Weather/` |
| `Code/GTA/Resource/World/Weather/TimeOfDay.cs`, `WeatherData.cs`, `SkyMaterial.cs`, `WorldLighting.cs` (nuevos, de `GtaTimeOfDay`, `GtaWeatherData`, `SkyShader` y `GtaWorldLighting`) | el componente: hora, minuto, reloj detenido, velocidad y clima editables y en red; sol, ambiente, niebla lineal, far clip de la cámara, cielo, exposición fija; globales del shader | `sbox/gtasa_mount/Code/Weather/`, `Materials/GtaWorldLighting.cs` |
| `Code/GTA/Resource/World/WorldLoader.Environment.cs` | SA: agrega `TimeOfDay` en lugar de la luz, niebla y cielo fijos; III/VC igual | `GtaTimeOfDay` |
| `Assets/shaders/renderware.shader` | combo del pipeline de edificios de SA: prelight día/noche (segundo color de vértice, de la 03c), `Amb`, alfa del juego (140 / 100 DrawLast / 0 NoZBufferWrite), dos caras. Sin el combo, igual que hoy (III/VC) | `Assets/shaders/gtasa_world.shader` |
| `Assets/shaders/renderware_sky.shader` | el cielo de SA (degradado del timecyc, sol y coronas, nubes de `CClouds`) como rama aparte; III/VC igual | `Assets/shaders/gtasa_sky.shader` |
| `Code/RenderWare/DffModelBuilder.cs` | materiales con el combo y el alfa del juego según los flags del IDE (DrawLast, Additive, NoZBufferWrite) | `Materials/ModelMaterials.cs` |
| `Code/GTA/Resource/TextureLoader.cs` (solo `MaterialLoader`) | lo mismo para los materiales por textura | `ModelMaterials.cs` |

`IdeModelInfo` no se lleva: son sus definiciones.

## Entrega del shader
Ellos traen `Assets/shaders/*.shader` en formato VFX legacy (aviso de la 03a). Nosotros tuvimos que incrustar la fuente y
compilarla cuando la pide la escena (`MountShader`, crash 15 de la bitácora: compilar en `Mount()` colgaba el cliente).
Probar primero su camino **en el cliente** (abrir, cancelar y volver a abrir el mapa). Si falla, llevar `MountShader` a
`Code/GTA/Resource/MountShader.cs`.

## III y VC
Su timecyc ya se lee (III 4 × 24, VC 7 × 24). Hacerlos dinámicos necesita su propio `CTimeCycle::Update` (24 horas, sin
cajas) y sus listas de clima (re3/reVC). Si cuesta poco, va en este PR; si no, se anota para uno posterior.

## Criterio
- La hora y el clima cambian como en gtasa2sbox.
- Capturas al mediodía, al atardecer y de noche en Grove Street, el centro de LS y el Strip, comparadas con el juego en los
  mismos puntos y horas. Tiene que verse igual o mejor que en gtasa2sbox.
- III y VC se ven como antes.

## Estado
En el clon (`renderware-gtasa`), sin commit. Detalle en `docs/fusion_renderware.md` § 03e.
- [x] Hora, clima y cielo (2026-12-14): `GTA/Game/Weather/` + `TimeOfDay`; far clip, niebla, sol, ambiente y cielo por cuadro;
  hora y clima editables desde el inspector (`ClientEditable`, sincronizados desde el host). III/VC sin cambios (13:00 fijas).
- [x] Shader de edificios y alfa del juego (2026-12-14): `F_GTA_BUILDING`, `F_GTA_NO_DEPTH_WRITE`, `F_GTA_TWO_SIDED` en
  `renderware.shader`; `F_GTA_SKY` en `renderware_sky.shader`. APPROXIMATION: color de fondo = horizonte para los bordes
  de la vegetación (Borealis no pone esas variantes en la capa translúcida; bitácora, punto 24).
- [ ] Shader probado en el cliente (falta el junction `mounts\gtasa` al clon: lo crea el usuario)
- [ ] Capturas comparadas por el usuario (las del fork están en `extracted/capturas/03e_fork/`)
