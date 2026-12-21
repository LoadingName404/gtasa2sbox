---
modelo: sonnet
esfuerzo: high
depende: [03f (PR 7), 03h]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Effects/, RenderWare/Code/GTA/Resource/World/Effects/; gtasa2sbox: references/misc/Project2DFX (clon)]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04c: luces 2DFX mejoradas (estilo Project2DFX)

Lee antes `tareas/04_fidelidad/README.md`, sobre todo la parte de licencias.

## Qué pide el usuario
Mejorar el 2DFX con lo que hace **Project2DFX** (https://github.com/ThirteenAG/III.VC.SA.IV.Project2DFX). Lo principal
es que de noche se vean las luces de la ciudad a lo lejos (farolas, ventanas, carreteras), no solo las cercanas.

## Referencia y licencia
- Clonar en `references/misc/Project2DFX` con `--depth 1`. Lo autorizó el usuario el 2026-12-17. El repo pesa unos
  115 MB: avisar si el clon es grande. Agregarlo a `_scripts/clone_all.sh` y a `docs/referencias.md`.
- **Es GPL-3.0. No se copia ni su código ni sus datos al fork.** Sus listas de luces precalculadas (archivos de luces LOD)
  tampoco: hay que generarlas al montar, desde los 2DFX de los DFF del usuario. Se lee para entender qué hace y con
  qué parámetros.

## Qué hacer
1. Inventario de Project2DFX para SA:
   - **luces LOD**: coronas lejanas en la posición de las luces 2DFX de los modelos que no están cargados;
   - distancia de dibujo de coronas;
   - tamaño de corona por distancia;
   - luces de los semáforos y de la carretera;
   - qué cambia de día y de noche.
2. Decidir con el usuario qué entra. Recomendado: luces LOD de noche y distancia de coronas.
3. **Luces LOD desde los datos del juego.** Al montar, recorrer los 2DFX de luz de los modelos del mapa y sus instancias
   (lectores de la 03c y `fx2d-census`) y guardar una lista compacta por celda. Las coronas lejanas se dibujan baratas
   (instanciadas), solo de noche, con el color y tamaño del 2DFX.
   - Va como opción, porque ver luces más allá de la distancia de dibujo del juego no es 1:1. Va marcado
     `APPROXIMATION:` y anotado en la bitácora: el usuario fijó la distancia al máximo **del juego** y esto la supera
     solo para las luces, a pedido suyo.
4. Medir el costo (cuadro y memoria) de noche, mirando Los Santos desde una colina.

## Criterio
- De noche, desde Mulholland o desde una colina, se ven las luces de la ciudad a lo lejos, parecido a Project2DFX.
- Sin costo visible de día y poco de noche.
- El usuario lo compara.

## Estado
- [ ] Project2DFX clonado e inventariado
- [ ] Alcance acordado con el usuario
- [ ] Luces LOD desde los datos
- [ ] Medido y comparado por el usuario
