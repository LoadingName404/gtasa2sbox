# Guía común para todas las tareas

Léela entera antes de empezar. Después lee `BITACORA.md` (estado técnico) y `PLAN.md` (decisiones y fases).

## El proyecto

Mount de **GTA San Andreas (PC)** para **s&box**. La biblioteca de formatos (`src/GtaSaFormats`) lee los archivos
originales; el mount (`sbox/gtasa_mount`) los convierte en recursos de s&box (`mount://gtasa/...`) y expone
componentes y datos del juego. Proyecto personal.

**Objetivo:** jugar **Sandbox** con cosas de GTA SA: el mapa de San Andreas como mapa de Sandbox, y vehículos, peds,
armas y objetos como entidades del menú de Sandbox. **No es un modo de juego** ni se busca jugar GTA SA en s&box
(nada de misiones, HUD, policía, economía, tráfico ni IA de ciudad), a diferencia de nfsc2sbox.

| Ruta | Qué es |
|---|---|
| `E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas` | **Instalación principal** (Steam, AppID 12120, build 459558). Fuente de datos. **No se modifica.** |
| `E:\Program Files (x86)\Rockstar Games\Grand Theft Auto San Andreas` | Copia con mods (modloader, CLEO) y un `gta_sa.exe` de 14 383 616 bytes (probable 1.0 US, verificar) + `gta_sa.pdb`. Útil para Ghidra. **No se modifica.** |
| `C:\Program Files (x86)\Steam\steamapps\common\sbox` | s&box. Los mounts locales van en `mounts\` (junction). |
| `C:\Users\wilia\proyectos\sbox-public` | Código fuente de s&box (motor, Borealis, editor). **Referencia; no se modifica.** Consultarlo en vez de adivinar: `git pull --ff-only`, y como es checkout parcial, `git show HEAD:ruta` / `git grep -n patrón HEAD`. |
| `C:\Users\wilia\proyectos\nfsc2sbox` | Mount de NFS Carbon ya funcionando. **Referencia; no se modifica.** |
| `C:\Users\wilia\proyectos\nfsmw2s&box` | Port de NFS MW. **Referencia; no se modifica.** |
| `references/`, `tools/`, `research/` | Repos y herramientas de la comunidad (sin versionar). **No se modifican.** |
| `ghidra/`, `re/` | Proyecto de Ghidra y decompilado por función (sin versionar). |
| `docs/` | Documentación técnica acumulada. Ampliarla es parte de cada tarea. |
| `extracted/` | Salidas de herramientas para inspección. Nunca se versiona ni publica. |
| `sbox/gtasa_mount/` | Proyecto de s&box de tipo `mount` (ident del mount: `gtasa`). |
| `src/GtaSaFormats/` | Biblioteca C# de formatos, compartida por el mount (junction `Code/Formats`) y la consola. |
| `src/GtaSaTool/` | Consola para volcar y validar formatos sin abrir el editor. |
| `_scripts/` | Scripts de mantenimiento. |

## Reglas

1. **Responde siempre en español.**
2. **Portar, no inventar.** Se porta lo necesario para que cada cosa se vea y se comporte como en el juego dentro de
   Sandbox (streaming del mapa, luz y clima, manejo, animación), no la lógica de partida. Antes de escribir un sistema, busca cómo lo hace el juego (gta-reversed, plugin-sdk, re3/reVC,
   librw, SanAndreasUnity, documentación de GTAMods, Ghidra sobre `gta_sa.exe` 1.0 US; lista en `docs/referencias.md`). Si algo no se
   encuentra o no es 1:1, márcalo con un comentario `APROXIMACIÓN:` y anótalo en `BITACORA.md`.
3. **Todo sale de los datos.** Nada fijo a un modelo: vehículos, peds, armas y objetos se registran desde
   `gta.dat`, `*.ide`, `*.ipl`, `handling.cfg`, `carcols.dat`, `weapon.dat`, `timecyc.dat`… Nunca valores a mano.
4. **Un solo lector por formato** en `src/GtaSaFormats`. Debe pasar la lista blanca de s&box: nada de
   `System.IO.File`, `unsafe`, P/Invoke ni `Array.Clone()`. Recibe `byte[]`/`Stream` y lanza
   `InvalidDataException` con datos malos.
5. **Validar cada lector contra una herramienta de la comunidad** (mismo número de entradas, mismos valores) y
   recorrer **toda** la instalación sin errores con `GtaSaTool` antes de ir al editor.
6. **Versiones:** no supongas una sola. Lee las versiones de RenderWare en DFF/TXD y detecta la versión del juego
   al montar (Steam vs 1.0). Las direcciones del ejecutable de gta-reversed son de 1.0 US, no de la versión de Steam.
7. **Ejes y unidades** en un solo archivo de conversión; la biblioteca entrega en ejes y metros del juego. Nombra
   variables con el espacio (`posGta`, `posSbox`).
8. **Python:** `python -I`. **Rutas sin `&`** en lo que pase por `.bat` o `cmd`.
9. **No publiques, no crees otros remotos, no instales paquetes o programas ni crees junctions sin preguntar.** Publicar
   lo hace solo el usuario.
10. **Nunca escribas en las instalaciones del juego.** Para probar algo que modifica archivos, copia a `extracted/`.
11. **Archivos propios por tarea.** Si necesitas algo de otro sistema, agrega una API mínima y anótalo.

## Git

Rama `main` con remoto en GitHub (**público**: lo ve cualquiera). Commit y `push` solo si el usuario lo pide
(`tarea 03: lector IMG`). Nunca `reset --hard`, `push --force` ni reescribir historia. Nada de rutas privadas, logs
ni datos del juego en lo versionado. **Nunca** agregues assets ni ejecutables de GTA SA, ni con `git add -f`.

## s&box

- Cómo se hace un mount, rutas `mount://`, montaje perezoso, hotload, texturas, modelos, escenas, prefabs, sonido,
  animación, Borealis: `LECCIONES_NFSC.md`. Operar el editor por consola (`sbox-cli`): `LECCIONES_NFSMW.md` §4.
- Junction de desarrollo (la crea el usuario):
  `mklink /J "C:\Program Files (x86)\Steam\steamapps\common\sbox\mounts\gtasa" "C:\Users\wilia\proyectos\gtasa2sbox\sbox\gtasa_mount"`
- Junction de formatos: `_scripts\link_formats.bat`.

## Quién prueba qué

El usuario juega y compara con el GTA SA original. Tú pruebas por script (volcados, valores, capturas) y al final
dices **exactamente qué probar** y con qué comparar.

## Al terminar

- Actualiza `BITACORA.md`: solo la sección de tu sistema y "Dudas abiertas / pendientes". Cambios pequeños.
- Lleva lo aprendido de formatos y del juego a `docs/`.
- Marca en el `.md` de tu subtarea qué quedó hecho (sección "Estado") y su estado en el `README.md` de su categoría.
- Trabajo nuevo fuera de tu tarea: propónlo en `tareas/README.md` ("Propuestas") o avísale al chat general de la
  categoría.
