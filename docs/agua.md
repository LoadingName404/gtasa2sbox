# Agua (tarea 02h)

Port de `CWaterLevel` (gta-reversed `WaterLevel.cpp` + Ghidra sobre `gta_sa.exe` 1.0 US donde el decompilado de gta-reversed no
alcanza). Formato de `water.dat`: [formatos.md](formatos.md) § water.dat. Código:

| Dónde | Qué |
|---|---|
| `src/GtaSaFormats/Formats/Data/WaterDat.cs` | Lector de `water.dat` (`WaterDatFile`) |
| `src/GtaSaFormats/Formats/Water/GameWater.cs` | `CWaterLevel`: tablas de vértices/cuadriláteros/triángulos, bloques de 500 m, nivel del agua, olas, normal |
| `src/GtaSaFormats/Formats/Water/WaterGeometry.cs` | Geometría del cuadro (agua plana + malla con olas de 2 m) y desplazamiento de las texturas |
| `sbox/gtasa_mount/Code/Water/` | `GtaWaterData` (lee `water.dat` al montar), `WaterShader`, componente `GtaWater` (malla y API) |
| `sbox/gtasa_mount/Assets/shaders/gtasa_water.shader` | Shader (Borealis) |
| `GtaSaTool water-dump`, `_scripts/water_validate.py`, `_scripts/sbox/agua_capturas.py` | Volcado, validación y capturas |

## Datos

- 307 polígonos (301 cuadriláteros y 6 triángulos); `CWaterLevel::WaterLevelInitialise` deduplica vértices por (x, y, z)
  en una tabla de 1021 (`MAX_NUM_WATER_VERTICES`, el mismo número que sale de la instalación de Steam: 1021 / 301 / 6, o sea,
  los arreglos del juego están llenos). Cuadriláteros ordenados por (y, x): v0 = (minX, minY), v1 = (maxX, minY),
  v2 = (minX, maxY), v3 = (maxX, maxY). Triángulos: v0 y v1 con la misma y (x creciente), v2 el tercero (ángulo recto en v0 o v1).
- El mundo (±3000 m) son 12×12 bloques de 500 m; cada bloque guarda sus cuadriláteros y triángulos (solape estricto del bbox).
  Fuera del mundo hay agua a z = 0 con olas grandes 1,0 y chicas 0.
- Flags: bit 0 = visible (sin él el polígono no se dibuja ni cuenta); bit 1 = profundidad limitada. `water.dat` de Steam:
  flujo 0 en todos los vértices; flags 1 (284), 3 (21), 0 (2). `water1.dat` (configuración alterna): 267 polígonos, todos invisibles.

## Nivel del agua en un punto

`GetWaterLevelNoWaves( x, y, z )`: fuera del mundo → nivel 0, olas 1,0 / 0. Si no, busca el polígono del bloque que contiene
(x, y) (bordes estrictos) e interpola altura y olas (cuadriláteros: bilineal por la diagonal que usa el juego, 0x6E5BB0;
triángulos: baricéntrica, 0x6E5E90). Prueba de profundidad: `false` si `nivel − 6 > z` y el polígono tiene profundidad
limitada; si no, `nivel + 20 ≥ z`.

`GetWaterLevel( x, y, z, tocandoAgua )`: sin olas como arriba; si `!tocandoAgua && nivel − z > 3` → `false`; si no suma las
olas (`AddWaveToResult`, 0x6E81E0): muestrea en `2·floor(x/2)` y +2 (cuadrícula de 2 m), interpola en dos triángulos y saca la
normal con los productos cruzados. (El decompilado de Ghidra pierde un ×2 de `FADD ST0,ST0`: se leyó el ensamblador.)

### Olas

`CalculateWave( x, y, t, bigWaves, smallWaves, wavyness )`: con `abs(x)`, `abs(y)`,
`mult = WaveMultX[(x/2)&7] · WaveMultY[(y/2)&7] · Wavyness`
(X: 1, 0,85, 0,73, 0,77, 0,75, 0,8, 0,73, 0,8; Y: 0,75, 0,9, 0,95, 0,82, 0,7, 0,75, 0,9, 1). Tres ondas con períodos
5000, 3500 y 3000 ms, índice de la tabla de seno de 256 entradas `(int)(fase·40,7436638) & 0xFF`; amplitudes
2,0·grandes, 1,0·chicas y 0,5·chicas; fases: `t·0,00125663704 + (x+y)·0,09817477`, `t·0,0017951959 + y·0,12083049 + x·0,24166098`,
`t·0,0020943952 + y·0,31415927`. Color de la malla: `colorMult = max(nivel, 0)·0,65 + 0,27` con `nivel = (nx+ny+nz)·0,577` y brillo del
sol `clamp(8·nivel − 5, 0, 0,99)·SunGlare`.

## Render (`RenderWater`, 0x6EF650)

- Color: RGB del timecyc (`WaterRed/Green/Blue`) como bytes; alfa `a = (int)(WaterAlpha · 0,5)` (el timecyc ya lo duplicó) para
  la capa 1; capa 0: `min(255, (a<<8)/(256−a))`.
- Dos capas de la **misma** textura `waterclear256` (128×128 en `models/particle.txd`), de 25 m y de 12,5 m: `uv = mundo(m)/tamaño + desplazamiento`.
  Agua plana: capa 0 de 25 m con α0 y capa 1 de 12,5 m con α1; color × 0,577. Malla con olas: capa de 12,5 m (desplazamiento
  `Second`) con α0, y encima la de 25 m (`First`) con α1; color del vértice `RGB · colorMult`.
- Estados: textura repetida, niebla, `SRCALPHA/INVSRCALPHA`, **sin escribir Z**, alfa de vértice.
- Malla con olas: celdas de 2 m dentro de ±48 m de la cámara (`DETAILEDWATERDIST`); la amplitud de las olas se desvanece:
  `d = dist/48`; `d ≤ 0,75` → 1; `≤ 1` → `(1−d)·4`; si no 0.
- Desplazamiento de textura por cuadro (`CWaterLevel::Update`): `f1 = dt·flujoX·0,04`; `A += 0,08·f1`; `B += 0,04·f1` (se envuelve);
  `a1 = (ms & 0xFFF)·0,0015339808`; `Second = (sin a1, cos a1)·Wavyness·0,08 + A`; `a2 = (ms & 0x1FFF)·0,000766990`;
  `First = (B.x, cos a2·0,024 + B.y)`. Acumuladores desde 0,5. Con flujo 0 solo queda el vaivén.

## En s&box

- `GtaWater` (se agrega a la escena de San Andreas): dos mallas dinámicas (`GtaModelVertex`), plana (se rehace al cambiar el rango o cada 250 m de cámara) y con olas
  (cada cuadro, ~2,5–5 ms de CPU, medido 74 FPS con agua y 75 sin ella en el editor).
- El shader hace las dos capas en un solo paso: `alfa = 1 − (1−aA)(1−aB)` y color `(tA·aA·(1−aB) + tB·aB)/alfa`.
  Globales `GtaWaterShift` (desplazamientos) y `GtaWaterAlpha`; la textura y el color van en el material. Mundo en metros del juego en `TEXCOORD`.
- API: `GtaWater.TryGetWaterLevel( posSbox, out surfaceZ, out normal, touchingWater )` (nivel con olas del cuadro actual, en unidades de s&box).

## APROXIMACIÓN (anotadas también en BITACORA.md)

- Las dos capas en un solo paso del shader (el juego las dibuja en dos pasadas con mezcla; mismo resultado salvo redondeos).
- La malla con olas usa una cuadrícula global de 2 m con la diagonal elegida por contención del centro; el juego parte los polígonos grandes (`BigPolySize`) y los recorta a mano. Mismo resultado salvo en los bordes de los polígonos.
- Sin fondo marino (`seabd32`, z = −70) en los bordes del mundo ni espuma/estelas (`waterwake`), sin niebla ni color bajo el agua (`UnderWaterness`), sin reflejo del sol (queda `SunGlare` en el vértice).
- Flujo (`FindNearestWaterAndItsFlow`): no portado (vale 0 en toda la instalación de Steam).
- Reloj propio en ms desde que se crea el componente (el juego usa `CTimer::m_snTimeInMilliseconds`).
- Volumen de agua para nadar (decidido con el usuario, 2026-12-13): ver abajo. Cajas, sin olas ni flujo.

## Nadar en Sandbox

`GtaWaterVolumes` (componente `GtaWater`, opción `Volumes`): por cada polígono de `water.dat` (los 307, también los invisibles, que en el juego
sí dan nivel de agua) un `GameObject` con etiqueta `water`, `BoxCollider` trigger y `WaterVolume` (`WaveAmplitude` 0), y cuatro placas para el mar de fuera
del mundo (z 0, hasta 6000 m más allá del borde). Caja = bbox del polígono, de su altura media a 250 m más abajo. `WaterVolume` está marcado obsoleto en
favor de `WaterBody`, pero `WaterBody` dibuja su propia superficie (refracción, reflejos): no sirve debajo de nuestra malla.
Probado en Play (`agua_capturas.py --solo nadar`): el jugador de Sandbox que cae de 8 m al mar entra en `MoveModeSwim` (`IsSwimming` true,
`WaterLevel` 1,0), frena por la fricción del agua y queda nadando en vez de caer hasta el fondo (en (400, −2300) el fondo está a −29 m); se sube con el
control de nado de Sandbox. Sin flotación propia: Sandbox no se la da a su controlador con `WaterVolume`.
