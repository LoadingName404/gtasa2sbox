---
modelo: opus
esfuerzo: high
depende: [02e, 02f, 02g]
toca: [sbox/gtasa_mount/Code/World/GtaWorldStreamer.cs, sbox/gtasa_mount/Code/Weather/GtaTimeOfDay.cs (solo niebla y ZFar), src/GtaSaFormats/Formats/World/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02k: rendimiento, distancia de dibujo y LOD sin popping

## Lo que reportó el usuario al probar la 02e (2026-12-13)
- **Popping LOD → detalle:** el LOD desaparece y queda un hueco hasta que aparece el modelo normal.
- **Niebla demasiado cerca:** la distancia de dibujo del timecyc se siente como la de PS2.
- **Decisión del usuario:** el mapa se ve siempre con los modelos normales y con la distancia de dibujo al máximo.
  Los LOD no deben notarse.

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
3. **Modo "distancia máxima"** (por defecto), marcado `APROXIMACIÓN:`:
   - Modelos normales hasta un radio grande y configurable, que sale de las distancias del IDE multiplicadas
     (equivalente a `MenuDrawDistance` 1.8 o más). Los LOD quedan solo más allá de ese radio para que el horizonte no
     quede vacío. Cargar todo el estado en detalle no cabe en memoria: hay que medirlo y anotarlo.
   - La niebla y el ZFar acompañan al radio nuevo: `FogStart`/`FarClip` del timecyc escalados (colores intactos). Así
     lo hacen los mods de PC tipo Project2DFX; sirven de referencia.
   - Subir el tope de memoria de streaming (`StreamingMemory`, 50 MB del juego) a lo que pida el radio nuevo.
   - Dejar un modo "como el juego" (valores originales) para comparar.
4. Presupuestos: modelos por cuadro, memoria y sombras. Agrupar por celda si hace falta (`APROXIMACIÓN:`).
5. Exponer las opciones (radio, modo) como propiedades del streamer y del reloj.

## Criterio
- No hay cuadros de más de ~34 ms al cruzar el mapa (lo que se logró en Carbon).
- No se ve ningún hueco ni parpadeo al pasar de LOD a detalle, ni a pie ni a 30 m/s.
- La niebla empieza lejos: desde Grove Street se ve el centro de Los Santos con modelos normales.

## Estado
- [ ] Medición base
- [ ] Popping arreglado
- [ ] Modo distancia máxima (detalle + niebla + memoria)
- [ ] Criterio cumplido
