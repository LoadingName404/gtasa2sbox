# GTA SA → s&box

**Mount de Grand Theft Auto: San Andreas (PC) para s&box**: lee en tiempo real los archivos de la instalación del
jugador (modelos, texturas, colisiones, mapa, vehículos, peds, animaciones, sonido) y los registra como recursos
`mount://gtasa/...`. El código se escribe desde cero en C#, portando el comportamiento del juego. Los assets nunca se
copian al proyecto ni se redistribuyen. Proyecto personal. Responde siempre en español.

**Objetivo:** jugar **Sandbox** con cosas de GTA SA: el mapa de San Andreas como mapa de Sandbox, y vehículos, peds,
armas y objetos como entidades del menú de Sandbox. **No es un modo de juego** ni se busca jugar GTA SA en s&box
(nada de misiones, HUD, policía, economía, tráfico ni IA de ciudad), a diferencia de nfsc2sbox.

- Estado técnico: [BITACORA.md](BITACORA.md). Plan y decisiones: [PLAN.md](PLAN.md).
- Tareas por categoría (`tareas/01_preparacion/`, `tareas/02_mapa/`…), un chat por subtarea: [tareas/README.md](tareas/README.md).
  Si el usuario te asigna una, lee su `.md` y cumple la **regla de modelo** de su encabezado.
- Documentación técnica acumulada: [docs/README.md](docs/README.md).
- Lecciones heredadas (leer antes de diseñar algo): [LECCIONES_NFSC.md](LECCIONES_NFSC.md) (cómo se hace un mount) y
  [LECCIONES_NFSMW.md](LECCIONES_NFSMW.md) (organización, render, red, rendimiento).
- Proyectos hermanos, **solo referencia, no se modifican**: `C:\Users\wilia\proyectos\nfsc2sbox` (mount funcionando),
  `C:\Users\wilia\proyectos\nfsmw2s&box`, `C:\Users\wilia\proyectos\sbox-public`.
- Git (rama `main`) con remoto en GitHub, **repositorio público**. Commits y `push` solo si el usuario lo pide. `references/`, `tools/`, `research/`,
  `ghidra/`, `re/` y `extracted/` no se versionan.

@tareas/00_COMUN.md
