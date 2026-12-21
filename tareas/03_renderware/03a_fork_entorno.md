---
modelo: sonnet
esfuerzo: medium
depende: [fork creado por el usuario]
toca: [C:\Users\wilia\proyectos\sbox-mounts (clon del fork), docs/fusion_renderware.md]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03a: fork, rama al día y entorno de prueba

Lee antes `tareas/03_renderware/README.md` (reglas de la categoría).

## Antes (lo hace el usuario)
- Crear el fork de `Facepunch/sbox-mounts` en su cuenta de GitHub, con **todas las ramas** (desmarcar "copy the main
  branch only"). Si no, se trae `renderware` desde `upstream`.
- Pasar la URL del fork al chat.

## Qué hacer
1. Clonar el fork en `C:\Users\wilia\proyectos\sbox-mounts`. `origin` es el fork y `upstream` es
   `https://github.com/Facepunch/sbox-mounts` (solo lectura: preguntar antes de agregar el remoto).
2. Crear la rama `renderware-gtasa` desde `renderware`.
3. **Ponerla al día con `upstream/main`** con un merge, no un rebase: no se reescribe su historia. La rama está 688
   commits atrás y en ese tiempo los mounts pasaron de `addon` a `mount`.
   - Ver cómo quedaron los otros proyectos, por ejemplo `UnrealEngine2/.sbproj` (`"Type": "mount"`, `Mounts: [...]`).
   - Aplicar ese cambio a `RenderWare/.sbproj`.
   - Resolver conflictos y anotar cada uno.
4. Compilar y probar:
   - Elegir y documentar el camino: abrir `RenderWare/.sbproj` en el editor o usar `BuildMounts.bat`, que necesita
     `FACEPUNCH_ENGINE` apuntando a un `sbox-public` compilado.
   - Preguntar al usuario antes de instalar nada.
   - Avisarle que quite o renombre el junction `mounts\gtasa` de gtasa2sbox, porque los idents chocan.
5. Probar sus tres mounts tal como están:
   - que monten;
   - que el mapa de SA salga en la pantalla de mapas y se pueda recorrer;
   - con modelos, texturas, peds y vehículos visibles.

   Anotar el tiempo de carga, la memoria y qué falla. Si no tienes III o VC instalados, dilo y sigue solo con SA.
6. Redactar en inglés, en `docs/fusion_renderware.md`, el mensaje para el autor de la rama o el Discord de s&box:
   - que estamos juntando un port más completo de SA con su rama;
   - qué aportamos;
   - si la rama sigue viva y cómo prefieren recibirlo.

   Lo envía el usuario.

## Criterio
- La rama `renderware-gtasa` compila en el s&box actual.
- El usuario carga San Andreas desde el fork.
- `docs/fusion_renderware.md` tiene los pasos para compilar y probar, los conflictos y el estado inicial (qué anda y
  qué no).

## Estado
- [x] Fork clonado, rama creada (`renderware-gtasa` desde `renderware`, fork de LoadingName404)
- [x] Al día con `upstream/main` (tipo `mount`): merge de `origin/main` sin conflictos; el fork ya estaba al día, no hizo falta `upstream`
- [x] Compila y monta (desde el editor, sin errores; shaders VFX legacy ignorados)
- [x] Probado por el usuario (el mapa carga con `map mount://gtasa/world.scene`; diferencias en `docs/fusion_renderware.md`)
- [x] Mensaje para Facepunch redactado (en `docs/fusion_renderware.md`; lo envía el usuario)

Pendiente menor: medir tiempo de carga y memoria, comprobar peds/vehículos en el mapa y III/VC (sin instalar o sin probar).
Ruta del mapa cambiada a `maps/sanandreas.scene` en el fork, sin probar.
