---
modelo: sonnet
esfuerzo: high
depende: [03d, 03e]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/{Water,Effects,Interiors,Plants,Objects}/ (nuevos), RenderWare/Code/GTA/Resource/World/{Water,Effects,Interiors,Plants,Objects}/ (nuevos), RenderWare/Code/GTA/Resource/World/WorldLoader.Water.cs, RenderWare/Code/GTA/Resource/World/WorldLoader.cs (una línea por sistema), RenderWare/Assets/shaders/renderware_water.shader]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03f: agua, luces, interiores, vegetación y objetos (PR 6 a PR 10)

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` § 03b.

Un sistema por vez, cada uno en **su propio PR**. El usuario lo prueba antes de pasar al siguiente. Todos son solo de SA
(tabla de III/VC de la 03b), salvo que se diga otra cosa. En cada uno:
- La lógica del juego va en `Code/GTA/Game/<Sistema>/`, sin dependencias del motor, y el arnés la compila.
- El componente va en `Code/GTA/Resource/World/<Sistema>/`.
- `WorldLoader.BuildScene` agrega el componente con **una línea**, solo para SA.
- Se recupera en `src/ForkHarness` el comando de `GtaSaTool` del sistema.

## PR 6: agua (02h)
| Archivo del fork | De (gtasa2sbox) |
|---|---|
| `Code/GTA/Game/Water/WaterLevel.cs`, `WaterGeometry.cs` (nuevos: `CWaterLevel`, olas, bloques) | `Formats/Water/GameWater.cs`, `WaterGeometry.cs` |
| `Code/GTA/Resource/World/Water/WaterSurface.cs`, `WaterVolumes.cs` (nuevos: malla con olas, nado) | mount `Water/GtaWater.cs`, `GtaWaterVolumes.cs`, `GtaWaterData.cs`, `WaterShader.cs` |
| `Code/GTA/Resource/World/WorldLoader.Water.cs`: SA usa `WaterSurface`; III/VC, su malla | — |
| `Assets/shaders/renderware_water.shader`: rama de SA (dos capas de `waterclear256`, color y alfa del timecyc) | `Assets/shaders/gtasa_water.shader` |

Su ambiente de agua (`WorldLoader.Ambience.cs`, cajas de sonido) se queda: usa los polígonos de `WaterData`. Los 2
polígonos invisibles no se dibujan (bandera de la 03c). Comando del arnés: `water-dump`.

## PR 7: luces 2DFX y coronas (02i)
| Archivo del fork | De (gtasa2sbox) |
|---|---|
| `Code/GTA/Game/Effects/Lights2d.cs` (nuevo: `Light2dLogic`, `CoronaPool`) | `Formats/World/Lights2d.cs` |
| `Code/GTA/Resource/World/Effects/Coronas.cs`, `ModelLights.cs` (nuevos) | mount `World/Effects/GtaCoronas.cs`, `ModelLights.cs` |

Su `SpawnLight` (7 477 `PointLight` y coronas apagadas) queda para III/VC. En SA mandan las 64 coronas del juego, con las
luces puntuales apagadas como decidió la 02i. Comparar la lógica de destellos con la de III/VC (`CCoronas` de re3/reVC). Si
coincide, dejarla genérica y anotarlo. Comando del arnés: `fx2d-census`.

## PR 8: interiores ENEX (02j)
| Archivo del fork | De (gtasa2sbox) |
|---|---|
| `Code/GTA/Game/Interiors/EntryExits.cs` (nuevo) | `Formats/World/EntryExits.cs` |
| `Code/GTA/Resource/World/Interiors/Interiors.cs` (nuevo: marcadores, cruzar, fundido, teletransporte, colores extra) | mount `World/Interiors/GtaInteriors.cs` |

Usa `WorldStreamer.SwitchAreaAsync` (03d) y la sección `enex` (03c). Comando del arnés: `enex-census`.

## PR 9: vegetación procedural (02l)
| Archivo del fork | De (gtasa2sbox) |
|---|---|
| `Code/GTA/Game/Plants/PlantField.cs`, `PlantScatter.cs` (nuevos) | `Formats/Plants/PlantField.cs`, `PlantScatter.cs` |
| `Code/GTA/Resource/World/Plants/Plants.cs`, `PlantsResources.cs` (nuevos) | mount `World/Plants/GtaPlants.cs`, `GtaPlantsData.cs`, `ModelMaterials.ForPlants` |

Usa `PlantsData` (03c) y las superficies por triángulo (03d). Comando del arnés: `plants-census`.

## PR 10: objetos dinámicos y rompibles (02o)
| Archivo del fork | De (gtasa2sbox) |
|---|---|
| `Code/GTA/Game/Objects/DynamicObjects.cs` (nuevo) | `Formats/World/DynamicObjects.cs` |
| `Code/GTA/Resource/World/Objects/DynamicObject.cs`, `BreakPieces.cs`, `ObjectFx.cs`, `ObjectInfo.cs` (nuevos) | mount `World/Objects/GtaDynamicObject.cs`, `GtaBreakPieces.cs`, `GtaObjectFx.cs`, `GtaObjectData.cs` |
| `Code/GTA/Resource/World/Streaming/WorldStreamer.cs` (03d): poner el componente a cada instancia con datos | `GtaWorldStreamer` (02o) |

Usa `ObjectData` y `Breakable` (03c). En III/VC sigue su "dinámico si la masa es < 99 000". Comando del arnés: `objects`.

## Criterio
Cada sistema se ve y se comporta como en gtasa2sbox, con el visto bueno del usuario, y III/VC siguen igual.

## Estado
- [x] PR 6: agua (14-12-2026, en el clon y sin commit; falta que el usuario la pruebe. Detalle en `docs/fusion_renderware.md` § 03f)
- [x] PR 7: luces 2DFX y coronas (14-12-2026, en el clon y sin commit; falta que el usuario lo pruebe. Detalle en `docs/fusion_renderware.md` § 03f, PR 7)
- [x] PR 8: interiores (14-12-2026, en el clon y sin commit; falta que el usuario lo pruebe. Detalle en `docs/fusion_renderware.md` § 03f, PR 8)
- [x] PR 9: vegetación procedural (14-12-2026, en el clon y sin commit; falta que el usuario lo pruebe. Detalle en `docs/fusion_renderware.md` § 03f, PR 9)
- [x] PR 10: objetos dinámicos y rompibles (17-12-2026, en el clon y sin commit; falta que el usuario lo pruebe. Detalle en `docs/fusion_renderware.md` § 03f, PR 10)
