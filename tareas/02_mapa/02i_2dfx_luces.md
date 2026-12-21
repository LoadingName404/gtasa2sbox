---
modelo: sonnet
esfuerzo: medium
depende: [02e, 02g]
toca: [sbox/gtasa_mount/Code/World/Effects/]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02i: 2DFX, coronas, luces y objetos con hora

## Qué hacer
1. A partir de los 2DFX que parsea la 02b/02d: luces con corona (faroles, semáforos, neones) con horario y
   parpadeo, y partículas fijas (humo, fuentes; con `effects.fxp` solo si es simple, si no dejarlo como propuesta).
2. Coronas como sprites que miran a la cámara (`LECCIONES_NFSMW.md` §5), color y tamaño de los datos, solo de noche
   según el `timecyc`. Pool de `PointLight` para las más cercanas (decidir con el usuario, por la luz horneada).
3. `tobj`: objetos que solo existen en ciertas horas (prender/apagar según `CClock`).

## Referencias
`references/re/gta-reversed/source/game_sa/Fx/`, `Coronas.cpp`, `PointLights.cpp`, `Entity/`, `Models/` (2DFX); nfsc2sbox `WorldEmitters.cs`.

## Estado
- [x] Coronas y luces (probado por script en Play; falta la prueba del usuario). Pool de `PointLight` hecho pero apagado, a decidir con el usuario. Partículas fijas: no hechas (necesitan `effects.fxp`), propuesta abajo.
- [x] tobj por hora (ya lo hacía el escáner de la 02e; verificado en el código)

Documentación: `docs/luces_2dfx.md`. Cómo probar: elegir "San Andreas", poner la hora de noche (menú de Sandbox → hora, 21–5 h) y caminar por Grove Street, el centro de LS o el Strip de Las Venturas; comparar con el juego original a la misma hora.
