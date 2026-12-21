---
modelo: sonnet
esfuerzo: medium
depende: [03j]
toca: [sbox-mounts: RenderWare/Code/GTA/GTAMount.cs (material sin textura), RenderWare/Code/GTA/GTAMount.Files.cs, RenderWare/Code/RenderWare/DffModelBuilder.cs, RenderWare/Code/GTA/Resource/TextureLoader.cs; gtasa2sbox: src/ForkHarness (censo)]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **medium**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03k: texturas de error (cuadros rosa y negro) repartidas por el mapa

Lee antes `tareas/03_renderware/README.md` y `tareas/03_renderware/03j_shaders_slang.md`.

## Lo que ve el usuario (2026-12-20, editor con el fork)
Por todo el mapa aparecen modelos con la **textura de error de s&box** (cuadros rosa y negro).

Punto de ejemplo, guardado del juego del usuario:
- jugador en **(1743.32, -1652.14, 21.67) m GTA**, ojos pitch 15.61, yaw -129.63, FOV 58.4, 13:50. Es la terraza con
  mesas y sombrillas de Pershing Square, en el centro de Los Santos;
- captura: `extracted/capturas/texturas_mal/punto1_camara.png`. Las sombrillas `kb_canopy_test` tienen la tela con cuadros
  rosa y negro.

## Lo ya averiguado (chat general)
- `kb_canopy_test` (IDE 642, TXD `canopy`) tiene dos materiales: `kb_canopy128` (la tela) y `wood02`.
- **`kb_canopy128` no existe en ningún TXD de `gta3.img`**: se buscó el nombre en todo el archivo y solo aparece dentro del propio
  DFF. `canopy.txd` solo tiene `kb_canopybse64`, `weathered wood2 64HV` y `wood02`. En el juego, RenderWare deja ese material
  sin textura y lo dibuja con su color (blanco × prelight).
- En el fork, esos materiales usan `renderware_untextured.vmat` (`GTAMount.cs`, línea ~128). El comentario dice "Plain white,
  for untextured materials", pero el material se crea **sin asignarle ninguna textura**. Seguramente desde que los shaders pasaron
  a Slang (03j), una textura no asignada sale como la textura de error. Antes salía blanca. Hay que verificarlo.
- El primer mount lo resolvía en `ModelMaterials.cs`, líneas 80–90: "como RenderWare: si `RwTextureRead` no la encuentra…".

## Qué hacer
1. **Censo** con el arnés (`src/ForkHarness`) sobre todos los modelos del mapa. Para cada material con nombre de textura,
   buscarla en su TXD y en la cadena de padres (`txdp`, sección del IDE) igual que el juego. Separar:
   - (a) no está en ninguna parte (dato del juego, como `kb_canopy128`): va sin textura, como RenderWare;
   - (b) está en un TXD padre o en otro sitio que el loader no mira: es un error del loader y hay que arreglar la búsqueda;
   - (c) cuántos modelos e instancias afecta cada caso.
2. **Material sin textura como el juego:** asignar explícitamente una textura blanca (`Texture.White` o equivalente) en
   `renderware_untextured`, y en cualquier material cuya textura no se encuentre. Revisar cómo declaran el valor por defecto las
   superficies Slang de la 03j.
3. Si sale casos (b), arreglar la búsqueda de TXD padre en `GTAMount.Files.cs` o en `TextureLoader`, comparando con el
   lector de la 03c y con `CTxdStore` (gta-reversed).
4. Capturas antes y después en el punto de Pershing Square y en otros dos puntos que salgan del censo.

## Criterio
- Ninguna textura de error en el mapa. Las sombrillas de Pershing Square se ven blancas o del color de su material, como en el
  juego (el usuario compara con el original).
- Si hubo casos (b), sus modelos muestran la textura correcta.

## Estado
- [ ] Censo de texturas no encontradas (a/b)
- [ ] Material sin textura en blanco
- [ ] Búsqueda en TXD padre (si hace falta)
- [ ] Capturas y confirmación del usuario
