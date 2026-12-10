---
modelo: opus
esfuerzo: high
depende: [02b, 02c, 02d]
toca: [sbox/gtasa_mount/Code/World/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

# Tarea 02e: escena de San Andreas y streaming

## Qué hacer
1. `SceneLoader` "San Andreas" (`mount://gtasa/scenes/sanandreas.scene`) con un `SpawnPoint` (posición de inicio del
   jugador tomada de los datos; si no se puede, `APROXIMACIÓN:` documentada), luz y Tonemapping provisionales hasta la
   02g. Sandbox debe poder elegirla como mapa.
2. Componente `WorldStreamer`: **portar** la lógica del juego (`CStreaming`, sectores de `CWorld`, `CRenderer`
   visibilidad por distancia de dibujo del IDE, intercambio LOD ↔ detalle), no la de Carbon. Sigue a la cámara o al
   jugador.
3. Cargador asíncrono con presupuesto en el hilo principal (patrón `LoadAsync` + 6 ms + un modelo a la vez,
   `LECCIONES_NFSC.md` §4.1), caché por modelo, LRU con el presupuesto de memoria del juego. Colisión de la zona
   cargada antes de soltar al jugador.
4. Decidir, midiendo con Borealis: un `ModelRenderer` por instancia (fiel) o agrupado por celda (`APROXIMACIÓN:`).
   Precisión: objetos centrados en su posición (el mapa mide ~6 km).
5. Excluir lo que el juego no dibuja en mundo abierto (instancias de interiores, objetos de misión) según los datos.

## Criterio
Caminar desde Grove Street hasta el centro de Los Santos sin caer, sin huecos y sin tirones grandes; LOD a lo lejos.

## Referencias
`references/re/gta-reversed/source/game_sa/Streaming.cpp`, `StreamingInfo.cpp`, `Renderer.cpp`, `World.cpp`, `IplStore.cpp`, `Sector.h`;
`references/engine/reVC/src/core/Streaming.cpp`, `render/Renderer.cpp`; nfsc2sbox `Code/World/TrackStreamer.cs`.

## Estado
- [ ] Escena con SpawnPoint
- [ ] Streamer portado + LOD
- [ ] Criterio cumplido
