# Vegetación procedural (tarea 02l)

Port de `CPlantMgr` / `CGrassRenderer` / `CProcObjectMan` (gta-reversed + decompilado de Ghidra del 1.0 US).
Biblioteca: `src/GtaSaFormats/Formats/Plants/`. Mount: `Code/World/Plants/` (`GtaPlants`, `GtaPlantsData`).
Herramienta: `GtaSaTool plants-census [carpeta] [--pos x,y,z] [--lista]`.

## Datos
- `data/plants.dat`: 18 campos por fila, `;` comentarios, hasta 57 superficies, 3 definiciones por superficie (modelo, uv,
  color RGB + alfa, intensidad, escalas, viento, densidad). Hoy 68 filas / 42 superficies = exactamente las 42 con
  `ProcPlant` de `surfinfo.dat` (validado en ambos sentidos).
- `data/procobj.dat`: 14 campos, `#` comentarios, 95 filas / 17 superficies / 56 modelos, todos en el IDE. `minDist` se
  fuerza a ≥ 80.
- Modelos `models/grass/grass0_1..4.dff`, `grass1_1.dff`; texturas `txgrass{slot&1}_{uv}` de `models/grass/plant1.txd`.
  Quirk del juego: el slot 0 usa `grass0_1..4`; los slots 1–3 usan `{grass0_1, grass1_1, grass0_1, grass1_1}`.

## Algoritmo
- Triángulos de plantas: los 256 más cercanos dentro de 100 m, sobre entidades de hasta 340 m (máx. 40 en caché).
- Plantas por definición: `(área·densidad + 8) & 0xFFF8` (de 8 en 8, mínimo 8).
- `DrawTriPlants` hace `srand((int)semilla)` con semilla en [0,1) → **siempre `srand(0)`**. Por planta, orden de `rand()`:
  X, Y, escalaXY, escalaZ, viento. Las plantas a menos de `3 − 2` m de la cámara se saltan pero consumen los `rand()`.
- Color = `uint16(min(I,255)·canal)/256`; alfa = A de plants.dat (40–50), multiplicado por la luz del triángulo
  (`tColLighting`, nibble bajo día / alto noche, /15, mezclado por el balance día/noche). Desvanece de 60 a 80 m.
- Objetos procedurales: solo con el centro del triángulo a ≥ 80 m y dentro de 100 m (anillo 80–100 m). `srand(suma de
  componentes de vértices + modelId)`; orden: escala xy, escala z, rotación, desplazamiento z. Son entidades con colisión.

## Aproximaciones (también en BITACORA)
- **Recorte por alfa en vez de mezcla**: la variante translúcida del shader del mundo no se dibujaba con estas mallas
  dinámicas (probado en Play); con `F_ALPHA_TEST` sí. Por eso la hierba es opaca, sin el alfa 40–50 del juego.
- La luz del triángulo (5–7/15 de día en césped) se levanta hacia 1 (`0,5 + 0,5·luz`) para compensar la falta de mezcla.
- Viento por actualización de vértices a ~6 Hz (`CalculateWindBending`).
- Tope de 300 objetos y 14 000 plantas. Calidad gráfica fija en Alta (sin opciones gráficas, decisión del usuario).
