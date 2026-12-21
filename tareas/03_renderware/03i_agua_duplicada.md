---
modelo: sonnet
esfuerzo: medium
depende: [03f (PR 6), 03h (si el arreglo toca cómo se entregan los shaders)]
toca: [sbox-mounts: RenderWare/Code/GTA/Resource/World/WorldLoader.Water.cs, RenderWare/Code/GTA/Resource/World/Water/, RenderWare/Assets/shaders/renderware_water.shader]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03i: agua de SA con la textura de VC y parpadeo (error de la fusión)

Lee antes `tareas/03_renderware/README.md` y `docs/fusion_renderware.md` § 03f, PR 6.

## Lo que ve el usuario (2026-12-17)
- El agua de SA tiene **la textura del agua de Vice City** (cáusticas), no la de SA (`waterclear256` en dos capas).
- Al mover la cámara **parpadea, como si hubiera dos texturas**.

## Hipótesis (verificar)
Se dibujan dos superficies en el mismo plano: la malla de agua de ellos (`WorldLoader.Water`, la de III/VC) y nuestro
`WaterSurface`. El parpadeo sería z-fighting. Otra posibilidad: `renderware_water.shader` cae en la rama de III/VC
porque falta su variante de SA en el cliente (ver 03h).

## Qué hacer
1. Contar en la escena de SA cuántos objetos de agua hay y con qué shader y variante.
2. En SA solo debe existir `WaterSurface` con su rama del shader. Su malla queda solo para III y VC.
3. Comprobar la textura (`waterclear256`), el color y el alfa del timecyc. Comparar con gtasa2sbox y con el juego en el
   mismo punto, por ejemplo el canal de Los Santos y la playa de Santa María.
4. Probarlo en el editor y en el cliente.

## Criterio
- El agua de SA se ve como en gtasa2sbox: textura de SA, sin parpadeo, con olas.
- III y VC siguen con su agua.
- El usuario lo confirma.

## Estado
- [x] Causa encontrada (20-12-2026): textura equivocada, no agua duplicada
- [x] Arreglado en el editor (falta el cliente)
- [ ] Confirmado por el usuario

### Diagnóstico (20-12-2026, sin cambios de código)
- Escena de SA en el editor (`_scripts/sbox/fork_agua_diag.py`): **un solo `WaterSurface`**, con `Flat water` y `Water with waves`
  (`renderware_water_sa_flat/detail.vmat`, `F_GTA_WATER`). Ningún otro `ModelRenderer` de agua: la malla de III/VC (`world_water`)
  **no** se crea en SA (`WorldLoader.Water.cs` sale antes). Los demás `water` son el ambiente (`SoundBoxComponent`) y los 311
  volúmenes de nado (`BoxCollider` + `WaterVolume`, sin render). La hipótesis de las dos superficies queda descartada.
- La malla plana (fuera del rectángulo de la cámara) y la de olas (dentro) son disjuntas por construcción (`WaterGeometry`).
- Textura: `waterclear256` en las dos capas, se ve como el agua de SA (cáusticas verdes-azuladas translúcidas con olas), tanto en
  el editor (`extracted/capturas/03f_agua_fork/`) como en el **cliente** (`--game facepunch.sandbox`, `agua_costa/olas/mar` en
  `extracted/capturas/03j_03i_cliente/`, 20-12). El shader carga ("loaded") sin avisos.
- Lo más probable es que el informe del 17-12 fuera del shader legacy anterior a la 03j (Slang): ahí `GtaWater` no se activaba en
  el cliente. Sin capturas de aquel día no se puede confirmar. Parpadeo al mover la cámara: no hay captura estática que lo muestre.
- **Falta:** que el usuario mire el agua de Santa María y del canal de Los Santos con la build actual y diga si sigue pasando. Si
  sigue, pedirle una captura en movimiento y mirar la actualización de los búferes dinámicos de `WaterMesh` (cada cuadro) y el
  orden de las mallas translúcidas.

### Causa real y arreglo (20-12-2026)
`waterclear256` existe en **7 TXD** de la instalación de SA (`particle`, `rczero_track`, `pershingsq`, `hotelbackpool_sfs`, `lawwhitebuilds`,
`vgndwntwn3`, `ballyswater`) y `FindTexture` por nombre devolvía la primera, `rczero_track`: unas cáusticas fuertes que el usuario
reconoció como las de VC (los dos juegos comparten restos). `WaterSurface` ahora pide `particle/waterclear256`, el TXD que carga
`CWaterLevel::InitialiseWaterpro`, y solo si no existe cae a la búsqueda por nombre. Comparación editor antes/después:
`extracted/capturas/03i_agua_diag/antes_olas.png` y `03f_agua_fork/02_olas_cerca.png` (más oscura, ondulación fina).
Pendiente: comprobarlo en el cliente y que el usuario lo confirme; revisar si otros `FindTexture` por nombre (plantas, 2DFX) caen
en el mismo problema de copias en varios TXD.
