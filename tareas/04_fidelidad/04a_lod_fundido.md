---
modelo: opus
esfuerzo: high
depende: [03d, 03h]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Streaming/WorldScanner.cs, RenderWare/Code/GTA/Resource/World/Streaming/WorldStreamer.cs, RenderWare/Assets/shaders/renderware.shader (alfa por instancia)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04a: fundido LOD ↔ detalle como en San Andreas

Lee antes `tareas/04_fidelidad/README.md` y `docs/mapa.md` § "Tarea 02k".

## Qué pide el usuario
La 02k quitó el hueco: ya no desaparece el LOD antes de que exista el detalle. Pero el cambio sigue siendo **instantáneo**.
En SA es **suave**: el LOD se desvanece mientras aparece el modelo normal. Hay que imitarlo 1:1.

## Cómo lo hace el juego (verificar en gta-reversed)
- Las entidades tienen un alfa de fundido que sube o baja unos cuadros por paso. Se dibujan aparte en una lista de
  entidades que se están fundiendo.
- Hay que encontrar:
  - cuánto dura, cuánto sube el alfa por cuadro y si depende del tiempo o de los cuadros;
  - qué se funde, el LOD o el detalle, o los dos a la vez;
  - qué pasa con la profundidad y el orden mientras dura.
- Dónde mirar:
  - `CRenderer::SetupEntityVisibility`, `CRenderer::AddEntityToRenderList`;
  - `CVisibilityPlugins` (lista de fundido, `RenderFadingEntities`, alfa por distancia);
  - `CEntity`/`CModelInfo` (`m_nAlpha`, `m_bDontFadeOut` o similares);
  - el `CVisibilityPlugins` de re3 y reVC, para comparar con III y VC.
- Anotar en `docs/mapa.md` lo encontrado con las direcciones de 1.0 US.

## Qué hacer
1. Portar el alfa de fundido al escaneo (`WorldScanner`), sin motor: que el arnés lo compile y lo pruebe con el simulador
   `world-stream` (alfa por instancia y cuadro).
2. En el streamer, pasar el alfa a cada renderer. El shader necesita un alfa por instancia. Opciones:
   - mezcla real: cuidado con la capa translúcida de Borealis y con lo que encuentre la 03h;
   - fundido por tramado (dither), que no necesita ordenar. Si no es 1:1, marcarlo `APPROXIMATION:`.
3. Medir: que no suba el tiempo de cuadro (criterio de la 02k) y que el criterio de 0 huecos se mantenga.
4. Capturas seguidas de un cruce LOD → detalle, comparadas con el juego (el usuario graba el original).

## Criterio
- El cambio de LOD a detalle se ve suave y con la misma duración que en SA, a pie y a 30 m/s.
- Sin huecos ni costo visible.
- El usuario lo compara con el juego.

## Estado
- [x] Comportamiento del juego documentado (`docs/mapa.md` § Tarea 04a, con direcciones de 1.0 US). Resumen: el alfa es del
  **modelo** (`CBaseModelInfo::m_nAlpha`), arranca en 0 al cargarse (255 si lo carga `LoadScene`) y sube +16 por cuadro
  (16 cuadros = 0,53 s con el limitador de 30); **solo se funde el detalle**, sobre su LOD, que sigue opaco debajo hasta que el
  detalle llega a 255; en el borde de la distancia el detalle se desvanece por distancia con su LOD debajo.
- [x] Port en el escaneo (arnés): `ModelAlphas.cs` (nuevo) y `WorldScanner` (`Fade`, `PreRender`, `DrawAlpha`, `Fading`).
  `ForkHarness world-stream` a 7 y 30 m/s: 0 huecos, 0 semihuecos, entradas de 16 pasos.
- [x] Alfa por instancia en el shader: el alfa va al `ModelRenderer.Tint`; Borealis dibuja tramado lo opaco con `Tint.a < 1`
  (`D_OPAQUE_FADE`) y `renderware.shader` mete el fundido en `Opacity` y escala lo que mezcla. APPROXIMATION: tramado, no mezcla.
- [x] Medido por script en el cliente: duración real 0,50 s de mediana (SA 0,533), recorrido a 30 m/s con 0 huecos y el
  mismo tiempo de cuadro que sin fundido (13,3 ms; GPU +0,1 ms). Capturas en `extracted/capturas/04a_cliente/`.
- [ ] Comparado por el usuario con el juego (falta).

Sin commit en el fork (`renderware-gtasa`), como el resto de las tareas 03/04. Archivos: `GTA/Game/Streaming/ModelAlphas.cs`
(nuevo), `WorldScanner.cs`, `WorldStreamer.cs`, `Assets/shaders/renderware.shader`. En gtasa2sbox: `src/ForkHarness/Stream.cs`,
`ForkHarness.csproj` (referencia a `Sandbox.Graphics.dll`, que pide la build 26.12.17), `_scripts/sbox/fork_fundido_capturas.py`
(nuevo) y `fork_recorrido.py --sin-fundido`.
