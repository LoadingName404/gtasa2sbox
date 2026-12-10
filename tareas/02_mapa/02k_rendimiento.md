---
modelo: opus
esfuerzo: high
depende: [02e, 02f]
toca: [sbox/gtasa_mount/Code/World/ (coordinar con 02e)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02k: rendimiento y distancia de dibujo

## Qué hacer
1. Medir antes de tocar (patrón de `nfsmw2s&box/tools/sbox/test_fps_events.cs`): tiempo por cuadro volando por el
   mapa a velocidad de auto, picos de carga, memoria, recolección de basura.
2. Presupuestos: modelos por cuadro, memoria de streaming, sombras. Agrupar por celda si la 02e no lo hizo y hace
   falta (`APROXIMACIÓN:`).
3. Opciones gráficas expuestas (distancia de dibujo como el menú del juego).

## Criterio
Sin cuadros de más de ~34 ms al cruzar el mapa (lo que se logró en Carbon).

## Estado
- [ ] Medición base
- [ ] Criterio cumplido
