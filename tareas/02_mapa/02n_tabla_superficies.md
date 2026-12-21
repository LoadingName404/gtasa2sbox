---
modelo: qwen
esfuerzo: low
supervisa: sonnet
destino: sbox/gtasa_mount/Code/Collision/SurfaceMap.cs
verificar: ninguno
depende: [02c]
toca: [sbox/gtasa_mount/Code/Collision/SurfaceMap.cs]
---
> **ALTO:** esta tarea la ejecuta **Qwen** en local (ejecutor de la 01f), preparada y revisada por **Sonnet**. Si eres
> otro modelo, no la ejecutes (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02n: tabla superficies del juego → surfaces de s&box

Escribe **un solo archivo**: `sbox/gtasa_mount/Code/Collision/SurfaceMap.cs`, copiando la plantilla de abajo. Una
línea por superficie de la lista. Elige el surface de s&box de la lista permitida que más se parezca. No agregues
clases, métodos ni `using`.

Superficies de s&box permitidas (solo estas, escritas exactamente así, entre comillas): "cardboard", "ceramic",
"dirt", "fabric", "flesh", "glass", "grass", "metal", "metal.sheet", "plastic", "plastic.sheet", "rubber", "water",
"wood", "wood.sheet". Si ninguna se parece (asfalto, hormigón, piedra...) escribe `null`.
Reglas: pasto/césped/plantas/arbustos → "grass"; tierra/barro/arena/grava → "dirt"; agua → "water"; madera → "wood";
vidrio → "glass"; metal → "metal"; plástico → "plastic"; tela/alfombra → "fabric"; cartón → "cardboard"; goma → "rubber".

Completa la plantilla reemplazando cada `?` por una de esas cadenas o por `null`. Conserva TODAS las líneas, en el
mismo orden, sin agregar ni quitar ninguna. Devuelve el archivo completo.

```csharp
namespace GtaSa.Mount;

static class SurfaceMap
{
	public static string Sbox( string gtaName )
	{
		switch ( gtaName )
		{
			case "DEFAULT": return ?;
			case "TARMAC": return ?;
			case "TARMAC_FUCKED": return ?;
			case "TARMAC_REALLYFUCKED": return ?;
			case "PAVEMENT": return ?;
			case "PAVEMENT_FUCKED": return ?;
			case "GRAVEL": return ?;
			case "FUCKED_CONCRETE": return ?;
			case "PAINTED_GROUND": return ?;
			case "GRASS_SHORT_LUSH": return ?;
			case "GRASS_MEDIUM_LUSH": return ?;
			case "GRASS_LONG_LUSH": return ?;
			case "GRASS_SHORT_DRY": return ?;
			case "GRASS_MEDIUM_DRY": return ?;
			case "GRASS_LONG_DRY": return ?;
			case "GOLFGRASS_ROUGH": return ?;
			case "GOLFGRASS_SMOOTH": return ?;
			case "STEEP_SLIDYGRASS": return ?;
			case "STEEP_CLIFF": return ?;
			case "FLOWERBED": return ?;
			case "MEADOW": return ?;
			case "WASTEGROUND": return ?;
			case "WOODLANDGROUND": return ?;
			case "VEGETATION": return ?;
			case "MUD_WET": return ?;
			case "MUD_DRY": return ?;
			case "DIRT": return ?;
			case "DIRTTRACK": return ?;
			case "SAND_DEEP": return ?;
			case "SAND_MEDIUM": return ?;
			case "SAND_COMPACT": return ?;
			case "SAND_ARID": return ?;
			case "SAND_MORE": return ?;
			case "SAND_BEACH": return ?;
			case "CONCRETE_BEACH": return ?;
			case "ROCK_DRY": return ?;
			case "ROCK_WET": return ?;
			case "ROCK_CLIFF": return ?;
			case "WATER_RIVERBED": return ?;
			case "WATER_SHALLOW": return ?;
			case "CORNFIELD": return ?;
			case "HEDGE": return ?;
			case "WOOD_CRATES": return ?;
			case "WOOD_SOLID": return ?;
			case "WOOD_THIN": return ?;
			case "GLASS": return ?;
			case "GLASS_WINDOWS_LARGE": return ?;
			case "GLASS_WINDOWS_SMALL": return ?;
			case "EMPTY1": return ?;
			case "EMPTY2": return ?;
			case "GARAGE_DOOR": return ?;
			case "THICK_METAL_PLATE": return ?;
			case "SCAFFOLD_POLE": return ?;
			case "LAMP_POST": return ?;
			case "METAL_GATE": return ?;
			case "METAL_CHAIN_FENCE": return ?;
			case "GIRDER": return ?;
			case "FIRE_HYDRANT": return ?;
			case "CONTAINER": return ?;
			case "NEWS_VENDOR": return ?;
			case "WHEELBASE": return ?;
			case "CARDBOARDBOX": return ?;
			case "PED": return ?;
			case "CAR": return ?;
			case "CAR_PANEL": return ?;
			case "CAR_MOVINGCOMPONENT": return ?;
			case "TRANSPARENT_CLOTH": return ?;
			case "RUBBER": return ?;
			case "PLASTIC": return ?;
			case "TRANSPARENT_STONE": return ?;
			case "WOOD_BENCH": return ?;
			case "CARPET": return ?;
			case "FLOORBOARD": return ?;
			case "STAIRSWOOD": return ?;
			case "P_SAND": return ?;
			case "P_SAND_DENSE": return ?;
			case "P_SAND_ARID": return ?;
			case "P_SAND_COMPACT": return ?;
			case "P_SAND_ROCKY": return ?;
			case "P_SANDBEACH": return ?;
			case "P_GRASS_SHORT": return ?;
			case "P_GRASS_MEADOW": return ?;
			case "P_GRASS_DRY": return ?;
			case "P_WOODLAND": return ?;
			case "P_WOODDENSE": return ?;
			case "P_ROADSIDE": return ?;
			case "P_ROADSIDEDES": return ?;
			case "P_FLOWERBED": return ?;
			case "P_WASTEGROUND": return ?;
			case "P_CONCRETE": return ?;
			case "P_OFFICEDESK": return ?;
			case "P_711SHELF1": return ?;
			case "P_711SHELF2": return ?;
			case "P_711SHELF3": return ?;
			case "P_RESTUARANTTABLE": return ?;
			case "P_BARTABLE": return ?;
			case "P_UNDERWATERLUSH": return ?;
			case "P_UNDERWATERBARREN": return ?;
			case "P_UNDERWATERCORAL": return ?;
			case "P_UNDERWATERDEEP": return ?;
			case "P_RIVERBED": return ?;
			case "P_RUBBLE": return ?;
			case "P_BEDROOMFLOOR": return ?;
			case "P_KIRCHENFLOOR": return ?;
			case "P_LIVINGRMFLOOR": return ?;
			case "P_CORRIDORFLOOR": return ?;
			case "P_711FLOOR": return ?;
			case "P_FASTFOODFLOOR": return ?;
			case "P_SKANKYFLOOR": return ?;
			case "P_MOUNTAIN": return ?;
			case "P_MARSH": return ?;
			case "P_BUSHY": return ?;
			case "P_BUSHYMIX": return ?;
			case "P_BUSHYDRY": return ?;
			case "P_BUSHYMID": return ?;
			case "P_GRASSWEEFLOWERS": return ?;
			case "P_GRASSDRYTALL": return ?;
			case "P_GRASSLUSHTALL": return ?;
			case "P_GRASSGRNMIX": return ?;
			case "P_GRASSBRNMIX": return ?;
			case "P_GRASSLOW": return ?;
			case "P_GRASSROCKY": return ?;
			case "P_GRASSSMALLTREES": return ?;
			case "P_DIRTROCKY": return ?;
			case "P_DIRTWEEDS": return ?;
			case "P_GRASSWEEDS": return ?;
			case "P_RIVEREDGE": return ?;
			case "P_POOLSIDE": return ?;
			case "P_FORESTSTUMPS": return ?;
			case "P_FORESTSTICKS": return ?;
			case "P_FORRESTLEAVES": return ?;
			case "P_DESERTROCKS": return ?;
			case "P_FORRESTDRY": return ?;
			case "P_SPARSEFLOWERS": return ?;
			case "P_BUILDINGSITE": return ?;
			case "P_DOCKLANDS": return ?;
			case "P_INDUSTRIAL": return ?;
			case "P_INDUSTJETTY": return ?;
			case "P_CONCRETELITTER": return ?;
			case "P_ALLEYRUBISH": return ?;
			case "P_JUNKYARDPILES": return ?;
			case "P_JUNKYARDGRND": return ?;
			case "P_DUMP": return ?;
			case "P_CACTUSDENSE": return ?;
			case "P_AIRPORTGRND": return ?;
			case "P_CORNFIELD": return ?;
			case "P_GRASSLIGHT": return ?;
			case "P_GRASSLIGHTER": return ?;
			case "P_GRASSLIGHTER2": return ?;
			case "P_GRASSMID1": return ?;
			case "P_GRASSMID2": return ?;
			case "P_GRASSDARK": return ?;
			case "P_GRASSDARK2": return ?;
			case "P_GRASSDIRTMIX": return ?;
			case "P_RIVERBEDSTONE": return ?;
			case "P_RIVERBEDSHALLOW": return ?;
			case "P_RIVERBEDWEEDS": return ?;
			case "P_SEAWEED": return ?;
			case "DOOR": return ?;
			case "PLASTICBARRIER": return ?;
			case "PARKGRASS": return ?;
			case "STAIRSSTONE": return ?;
			case "STAIRSMETAL": return ?;
			case "STAIRSCARPET": return ?;
			case "FLOORMETAL": return ?;
			case "FLOORCONCRETE": return ?;
			case "BIN_BAG": return ?;
			case "THIN_METAL_SHEET": return ?;
			case "METAL_BARREL": return ?;
			case "PLASTIC_CONE": return ?;
			case "PLASTIC_DUMPSTER": return ?;
			case "METAL_DUMPSTER": return ?;
			case "WOOD_PICKET_FENCE": return ?;
			case "WOOD_SLATTED_FENCE": return ?;
			case "WOOD_RANCH_FENCE": return ?;
			case "UNBREAKABLE_GLASS": return ?;
			case "HAY_BALE": return ?;
			case "GORE": return ?;
			case "RAILTRACK": return ?;
			default: return null;
		}
	}
}
```

---

## Notas para el supervisor (Qwen no ve esto)
- Antes de lanzar: pegar arriba la plantilla real (una clase estática con un `switch` de nombre → surface), la lista
  de nombres de `surfinfo.dat` que sacó la 02c y la lista de surfaces de s&box disponibles.
- Verificar: compila en el editor (`read_console`), cubre todas las superficies, sin inventos. Anotar qué se
  corrigió a mano.

## Estado
- [x] Plantilla y listas preparadas
- [x] Ejecutada (Qwen, 1 intento) y revisada por Sonnet. Corregido a mano: asfalto, hormigón, piedra, escalones de piedra y DEFAULT → `null` (Qwen puso "metal"); puertas/contenedores → metal; setos y bosque denso → grass; suelo de 7-Eleven → ceramic. Falta compilar en el editor.
