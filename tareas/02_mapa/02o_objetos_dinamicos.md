---
modelo: opus
esfuerzo: high
depende: [02e, 02c, 02k (coordinar World/)]
toca: [src/GtaSaFormats/Formats/Data/ObjectDat.cs, src/GtaSaFormats/Formats/Dff/ (Breakable), sbox/gtasa_mount/Code/World/Objects/, src/GtaSaTool/Program.Objects.cs]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02o: objetos dinámicos y rompibles (`object.dat` + física de s&box)

## Idea (decisión del usuario, 2026-12-13)
Los objetos del mapa que en el juego se mueven o rompen (farolas, vallas, conos, cajas, vidrios, hidrantes,
basureros…) usan la **física de s&box** (`Rigidbody`, colisión, impactos). No se porta el motor de física de GTA SA.
**Los datos sí son del juego**: qué objeto es dinámico, su masa, cuánto aguanta y qué hace al romperse salen de
`object.dat` y del Breakable PLG de los DFF.

## Cómo lo hace el juego (portar la decisión, no la física)
- `data/object.dat` (`CObjectData`), una línea por modelo: masa, masa de giro, resistencia al aire, elasticidad,
  flotación, **uproot limit** (fuerza para arrancarlo del suelo), multiplicador de daño, **efecto de daño** (0 nada,
  1 cambia de modelo, 2 se parte, 20 se destroza, 21 cambia y se destroza, 200/202 breakable…), respuesta especial
  (farola, caja chica o grande, valla…), efecto de partículas (`fx`) y su posición, velocidad de rotura.
- Las instancias del IPL cuyo modelo tiene datos en `object.dat` son `CObject` (dinámicos), no `CBuilding`. La 02e
  todavía los trata como estáticos (pendiente anotado en `BITACORA.md`).
- **No todo se destroza:** las farolas, señales y vallas se doblan o caen y quedan en el suelo (se pueden empujar); los
  conos y basureros se empujan; los vidrios y las cajas se rompen en pedazos (Breakable PLG o `fx`). Lo decide el
  efecto de daño de cada modelo.
- Referencias: gta-reversed `CObjectData`, `CObject::ObjectDamage`, `CObject::ProcessControl`, `BreakablePlugin`,
  `BreakManager_c`; re3/reVC `ObjectData`, `CObject` (en VC es casi igual).

## Qué hacer
1. Lector `ObjectDat.cs` en la biblioteca. Validarlo contra gta-reversed o una herramienta de la comunidad y volcarlo
   con `GtaSaTool objects` (cuántos modelos, de qué tipo, cuántos con Breakable).
2. Decodificar el Breakable PLG (`DffGeometry.BreakableData` ya trae los bytes crudos): pedazos con sus vértices,
   triángulos y materiales.
3. En el streamer, las instancias dinámicas se crean como prop con `Rigidbody`:
   - **dormidas y fijas** (como el juego: no se mueven hasta que algo supera su uproot limit);
   - con masa de `object.dat` (`APROXIMACIÓN:` en la conversión de unidades de masa e impulso).
4. Al recibir un impacto que supera el límite se aplica el efecto de daño del juego:
   - soltarse y caer (farolas, vallas);
   - cambiar de modelo;
   - partirse en pedazos (Breakable, como gibs físicos que desaparecen al rato);
   - destrozarse con un efecto de partículas de s&box parecido al `fx` del juego (`APROXIMACIÓN:`).
5. Reaparición: el juego los repone al alejarse. Aquí basta con que el streamer los recree como nuevos cuando la
   instancia sale y vuelve a entrar al rango.
6. Red: la física es del host (entidades de Sandbox). Ver `LECCIONES_NFSMW.md` antes de decidir qué se sincroniza.

## Criterio
- Chocar o golpear una farola la tumba y queda en el suelo; un cono sale empujado; un vidrio o una caja se rompe en
  pedazos con partículas. Comparar con el juego en Grove Street y en el centro de LS.
- No baja el rendimiento del streaming (criterio de la 02k).

## Estado
Hecha el 2026-12-13 (falta la prueba del usuario). Detalle en `docs/objetos.md` y BITACORA § "Objetos dinámicos y rompibles".
- [x] Lector `object.dat` validado (`ObjectDat.cs`; `GtaSaTool objects`; `_scripts/objectdat_validate.py` contra el `sscanf`
  de `msvcrt`: 156 entradas, 869 modelos, 0 valores distintos)
- [x] Breakable PLG decodificado (`DffBreakable.cs`; 264 geometrías iguales a DragonFF con `_scripts/breakable_validate.py`)
- [x] Objetos dinámicos con física de s&box (`GtaDynamicObject`: quietos con la colisión exacta hasta pasar el uproot limit;
  después `Rigidbody` con la masa y el frenado de object.dat y formas convexas del COL)
- [x] Efectos de daño y reaparición (`_dam`, destrozo, pedazos de `BreakObject_c` en `GtaBreakPieces`, explosión de objetos,
  fx con prefabs del motor, hidrante; reaparición de `CPopulation::ManageObject` a 80 m)
- Paso 4: los pedazos se portan como en el juego (no son cuerpos rígidos: solo chocan con el suelo), no como gibs físicos.
- Red: cada cliente simula los objetos del mapa (el mundo del streamer es local, no va por red); ver BITACORA.
