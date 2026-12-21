---
modelo: opus
esfuerzo: high
depende: [02e, 02f, 02g]
toca: [sbox/gtasa_mount/Code/World/GtaWorldStreamer.cs, sbox/gtasa_mount/Code/Weather/GtaTimeOfDay.cs (solo niebla y ZFar), src/GtaSaFormats/Formats/World/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02k: rendimiento, distancia de dibujo y LOD sin popping

## Lo que reportó el usuario al probar la 02e (2026-12-13)
- **Popping LOD → detalle:** el LOD desaparece y queda un hueco hasta que aparece el modelo normal.
- **Niebla demasiado cerca:** la distancia de dibujo del timecyc se siente como la de PS2.
- **Decisión del usuario:** el mapa se ve siempre con los modelos normales y con la distancia de dibujo al máximo.
  Los LOD no deben notarse.
- **Corrección del usuario (2026-12-13):** "distancia de dibujo al máximo" es **lo máximo que se puede configurar en GTA SA**
  (el deslizador del menú en 1,8), **no** ver el mapa de una punta a la otra. Lo de abajo que hablaba de un radio mayor
  que el del juego, de escalar la niebla y de ver el centro desde Grove Street con modelos normales quedó tachado.

## Causa probable del popping (verificar)
`WorldScanner` decide dibujar el detalle cuando su modelo está **cargado**. En el juego, `CreateRwObject` es inmediato,
así que el LOD se apaga en el mismo cuadro en que se dibuja el detalle. En el mount, `Apply` crea los objetos con
presupuesto (`createBudgetMs`), de modo que el detalle puede estar en `Render` sin existir todavía: el LOD ya se apagó
y queda el hueco. También puede influir que s&box sube la malla al primer cuadro. **Regla:** un LOD sigue prendido
hasta que el detalle que lo reemplaza existe y tiene el renderer prendido. Lo mismo al revés: del detalle al LOD.

## Qué hacer
1. **Medir antes de tocar** (patrón de `nfsmw2s&box/tools/sbox/test_fps_events.cs`): tiempo por cuadro volando por el
   mapa a velocidad de auto, picos de carga, memoria y recolección de basura. Usar el recorrido por script de la 02e.
2. **Arreglar el popping** con la regla de arriba. Validarlo con capturas en un cruce LOD ↔ detalle (antes y después).
3. **Distancia de dibujo al máximo del juego** (por defecto; corregido por el usuario): el deslizador "Distancia de dibujo"
   del menú en **1,8** (`CRenderer::ms_lodDistScale`, rango 0,925–1,8; el juego trae 1,2). En el juego ese deslizador solo
   agranda las distancias de los modelos (`m_fLODDistMultiplier`); el far clip y la niebla siguen siendo los del timecyc y
   la memoria de streaming queda en 50 MB. Medir que 1,8 cabe y que no se recargan modelos.
   - ~~Radio mayor que el del juego, niebla/ZFar escalados (Project2DFX), subir la memoria por el radio nuevo.~~
   - "Como el juego por defecto" = poner `MenuDrawDistance` en 1,2.
4. Presupuestos: modelos por cuadro, memoria y sombras. Agrupar por celda si hace falta (`APROXIMACIÓN:`).
5. Exponer las opciones (radio, modo) como propiedades del streamer y del reloj.

## Criterio
- No hay cuadros de más de ~34 ms al cruzar el mapa (lo que se logró en Carbon).
- No se ve ningún hueco ni parpadeo al pasar de LOD a detalle, ni a pie ni a 30 m/s.
- ~~La niebla empieza lejos: desde Grove Street se ve el centro de Los Santos con modelos normales.~~ (corregido: la niebla
  es la del timecyc, como el juego con la distancia al máximo).

## Estado

Hecha y probada por script el 2026-12-13; **falta la prueba del usuario** en el juego. Detalle en `docs/mapa.md` § "Tarea 02k".

- [x] **Medición base** (editor 26.12.11, Play, Grove → Downtown a 30 m/s, menú 1,2, sin las reglas nuevas): mediana 13,3 ms,
  p99 29–63 ms, 5–31 cuadros > 34 ms por tramo de 200 m, 0 huecos visibles con la creación normal. Perfil del armado de
  modelos: 52 modelos > 8 ms de hilo principal (máx. 47 ms): leer y parsear el DFF (≤ 34 ms) y `Texture.Load` (leer,
  parsear y decodificar el TXD, una vez por textura; ≤ 33 ms).
- [x] **Popping arreglado**: el recorrido separa "modelo cargado" de "objeto listo" (`WorldScanner.Scan( …, instanceReady )`):
  un LOD sigue prendido hasta que existe el objeto de su detalle, un detalle sigue hasta que su LOD está listo, y el que se
  apaga espera 2 cuadros (`HideDelayFrames`). Simulación (`world-stream --crear 5`): 58 → 0 instancia-cuadro con hueco.
  Editor con la creación de objetos congelada (`_scripts/sbox/lod_hueco_capturas.py`): 529 → 0 cuadros con hueco en 126 m;
  capturas en `extracted/capturas/02k_hueco/` (antes se ve el cielo a través del suelo; después el LOD lo tapa).
- [x] **Distancia al máximo del juego**: `MenuDrawDistance` = 1,8 por defecto (×1,8 con FOV 70). Cabe en los 50 MB del juego
  (~1600 modelos, 49 MB, LRU sin pedidos colgados); ~2300 dibujados (vs ~1650 a 1,2); niebla y far clip del timecyc.
- [x] **Picos**: el DFF, su COL, los vértices y sus texturas se leen y decodifican en un hilo de trabajo; en el principal solo se
  crean recursos (máx. 4–6 ms por modelo; uno de 28 ms, `airpurt2_las`). Varios modelos en vuelo (`MaxConcurrentLoads` 4) y
  destrucción con presupuesto (`DestroyBudgetMs`).
- [~] **Criterio**: 0 huecos a 7 y 30 m/s. Cuadros > 34 ms: 1–7 por cada ~1000 a 30 m/s y 1–6 por cada ~5300 a 7 m/s, casi todos
  coinciden con una recolección gen0 del **editor** (asigna ~8 MB/s solo; el mundo, 300 B por cuadro) o con la captura del
  script. Falta medirlo en el cliente.
