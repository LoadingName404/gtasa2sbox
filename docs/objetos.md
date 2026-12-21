# Objetos dinámicos y rompibles (tarea 02o)

Las instancias del mapa cuyo modelo tiene datos en `object.dat` (formato en [formatos.md](formatos.md)) son en el juego
`CDummyObject` que pasan a `CObject` cerca del jugador: quietos hasta que un golpe los suelta, con vida, modelo dañado,
destrozo, rotura en pedazos, explosión y efecto de partículas. En el mount las **decisiones** son las del juego (portadas en
la biblioteca) y la **física** la hace s&box.

## Dónde está

| Parte | Archivo |
|---|---|
| Lector `object.dat` | `src/GtaSaFormats/Formats/Data/ObjectDat.cs` |
| Breakable PLG | `src/GtaSaFormats/Formats/Dff/DffBreakable.cs` (`DffGeometry.ReadBreakable()`) |
| Reglas portadas (golpes, daño, uproot, explosión, reaparición, grupos de rotura) | `src/GtaSaFormats/Formats/World/DynamicObjects.cs` |
| Unidades del juego (paso de 1/50 s) | `GtaSpace.TimeStepSeconds`, `GtaSpaceSbox.SpeedToSbox/SpeedToGta/ImpulseToSbox/ImpulseToGta` |
| object.dat y datos por modelo (DFF, Breakable, `_dam`, COL) | `sbox/gtasa_mount/Code/World/Objects/GtaObjectData.cs` |
| El `CObject` en la escena | `Code/World/Objects/GtaDynamicObject.cs` (lo pone `GtaWorldStreamer.CreateObject`) |
| Pedazos (`BreakObject_c`) | `Code/World/Objects/GtaBreakPieces.cs` |
| Efectos y explosión | `Code/World/Objects/GtaObjectFx.cs` |
| Consola | `GtaSaTool objects` (`--modelo`, `--pos x,y --radio m`, `--tsv`), `GtaSaTool breakable-hash` |
| Pruebas en Play | `_scripts/sbox/objetos_capturas.py` |

## Unidades

El juego integra en pasos de 1/50 s (`CTimer::ms_fTimeStep` = 1 a 50 fps). Velocidad = m por paso; un impulso
(`ApplyMoveForce`, la "intensidad" de un choque, el uproot limit) = kg × m por paso. Gravedad 0,008 m/paso² = 20 m/s²
(s&box usa ~20,3). Pasar a s&box: velocidad × 50 × 39,37; impulso × 50 × 39,37.

## Golpes (port de `CPhysical`, `CObject::ObjectDamage`, `CWeapon`, `CWorld::TriggerExplosionSectorList`)

- **Choque** (`CPhysical::ApplyCollision` contra objeto quieto): intensidad = masa de choque × velocidad normal; un peatón
  (el jugador de Sandbox, masa 70) solo puede soltarlo; un vehículo u objeto primero lo daña (`ObjectDamage` si > 20,
  × 3 en moto) y después lo suelta si la intensidad pasa el **uproot limit** (≥ 9999 o masa ≥ 99998: nunca). Un vehículo
  que pisa algo que se destroza le hace 50. El juego no daña objetos contra edificios ni el suelo.
- **Daño** (`ObjectDamage`, 0x5A0D90): vida 1000 − daño × multiplicador; si el golpe × multiplicador pasa de 150 o la vida
  llega a 0 se aplica el efecto: `_dam`, destrozar (desaparece), romper (Breakable: pedazos; por caras si el golpe pasa
  smash × 150). Después `TryToExplode` y el fx de object.dat. Un modelo sin `_dam` se queda igual al "cambiar".
- Consecuencia de los datos: una farola (`lamppost3`: uproot 240, romper) chocada por un coche **se parte** (el daño de 150
  llega antes que el uproot); un coche de 1500 kg a 15 m/s da 450. Lo que se suelta sin romperse son los de efecto 0/1
  (hidrantes, bancos, cajas, bolsas…).
- **Bala**: sin efecto de rotura (< 200) suelta lo de uproot ≤ 0 y lo empuja (2 de impulso); un rompible por bala recibe 151
  (o 151 × smash); siempre 50 de daño de bala.
- **Explosión**: hace explotar lo que explota; suelta lo quieto si la "distancia visible" de la explosión pasa el uproot (o es
  `bar_barrier10/12`); suelto, lo empuja (masa / 1400 × fuerza × distancia visible, z ≥ 0,2) y le hace 300 × fuerza, con
  fuerza = min(1, 2 (radio − d) / radio).
- **`CObject::Explode`** (barriles, surtidores, misiles): explosión `EXPLOSION_OBJECT` (radio 10 m) 0,5 m arriba; si es
  rompible se hace 10 000 de daño, si no salta (+0,5 m/paso hacia arriba).
- **Hidrante** (`fire_hydrant`) arrancado: chorro de agua (`TriggerWaterHydrant`).

## Cuerpo físico

Quieto: la colisión exacta del streamer (`ModelCollider` estático). Al soltarse: `Rigidbody` con la masa de object.dat,
frenado = −ln(resistencia del aire) × 50 por segundo (`ApplyAirResistance`), centro de masa al 20 % de la altura en árboles
y palmeras (`CObject::Init`), y formas convexas del COL: cajas y esferas tal cual, la malla como envolvente convexa.

## Pedazos (`BreakObject_c`)

`SetBreakInfo` arma un grupo por material (o por triángulo si se destrozó por caras), `CalcGroupCenter` los centra y elige
el eje más delgado, `SetGroupData` les da la velocidad de object.dat + azar y un giro de 3–6°/paso. `Update`: gravedad 1/125
m/paso², giro libre 5 cuadros y después se acuestan sobre su eje delgado; contra el suelo (una sola línea vertical al
romperse) rebotan × 0,85 / 0,8 y se paran por debajo de 0,05 m/paso. Viven 256–288 cuadros. Color = color de vértice ×
color del material + ambiente del cuadro. **No son cuerpos rígidos en el juego** (no chocan con nada más): se portan así.
En s&box cada grupo es un objeto con su malla fija y su transformación (reescribir los vértices de una malla dinámica no se
veía: queda la forma inicial).

## Reaparición

`CPopulation::ManageObject` (0x615DC0, Ghidra): el objeto vuelve a ser dummy cuando él y su posición original están a más de
80 m del jugador (750 m las bases de misiles); el dummy no guarda el daño, así que al acercarse está como nuevo. En el mount
se mira cada 0,5 s con la cámara; y si el streamer destruye la instancia, al volver se crea nueva.

## Medidas (Grove Street, Play)

268 objetos dinámicos creados alrededor del spawn (106 a menos de 120 m): farolas, vallas `DYN_*`, semáforos, cajas, bolsas,
hidrantes, puertas. Probado por script (`objetos_capturas.py`): cuerpo de 1500 kg a 15 m/s contra una farola → se parte en 3
pedazos que caen y se acuestan; balas contra una valla `DYN_F_R_WOOD_1b` → 29 pedazos; jugador contra una caja → se suelta
y queda empujada; al alejarse 200 m y volver, todo como nuevo.

## Aproximaciones

- Masa de choque sin el brazo de palanca (`1 / (r×n² / masa de giro + 1 / masa)` → masa); elasticidad del que choca 0.
- Tras soltar o destrozar en un choque, s&box ya resolvió el choque contra un objeto quieto: se devuelve la velocidad normal
  al otro como un choque 1D con la masa de object.dat.
- Explosiones de Sandbox: sin "distancia visible" ni radio del juego; se usan los de granada/coche (300, 9 m).
- Golpes cuerpo a cuerpo: desde la 04e el daño de Sandbox (escala de 100 de vida) cuenta como el golpe del juego y se multiplica por 10
  como en `FightHitObj` (no el de `melee.dat`): ver [vida_objetos.md](vida_objetos.md). Moto = un componente con "Bike"/"Motorcycle".
- Efectos: prefabs del motor en vez de `effects.fxp` (sin lector todavía); sin humo ni chispas de los pedazos al tocar el
  suelo; los pedazos desaparecen de golpe en vez de desvanecerse; destrozado por caras con más de 128 triángulos, se juntan.
- Vidrios (`CGlass`), puertas batientes/con llave, objetos colgantes y bolas de pool: sin portar (respuestas especiales).
- Farolas caídas que dejan pasar a peatones y vehículos (`bIsLampPost` con up.z < 0,66): sin portar.
- Red: cada cliente simula sus objetos del mapa (el mundo del streamer es local); desde la 04e los **golpes** viajan (`ObjectNet`) y
  todos ven la misma rotura; las posiciones de lo suelto no. Ver [vida_objetos.md](vida_objetos.md) y BITACORA.
