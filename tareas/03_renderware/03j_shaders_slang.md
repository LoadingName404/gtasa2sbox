---
modelo: opus
esfuerzo: high
depende: [03h]
toca: [sbox-mounts: RenderWare/Assets/shaders/ (los cuatro), RenderWare/Code/RenderWare/DffModelBuilder.cs, RenderWare/Code/GTA/Resource/TextureLoader.cs (MaterialLoader), RenderWare/Code/GTA/Resource/World/ (donde se creen materiales: cielo, agua, plantas)]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03j: pasar los shaders de `RenderWare` a Slang (bloquea la carga del mapa)

Lee antes `tareas/03_renderware/README.md` y `docs/diagnostico_cliente_fork.md`.

## Qué pasó (2026-12-17)
Justo después de que la 03h arreglara las transparencias y la niebla, salió la build **26.12.17** de s&box. Desde
entonces la carga del mapa se queda en "compilando shader renderware". El registro (`sbox\logs\sbox-dev.log`) muestra:

```
17:06:22  shaders/renderware.shader: legacy shader format (VFX). It's still supported for the legacy window, …
17:11:51  Borealis.Vulkan: shaders/renderware.shader compiled, but doesn't load here: Resource header version 9, expected 12
17:12:02  … renderware_sky.shader compiled, but doesn't load here: Resource header version 9, expected 12
          … renderware_water.shader: legacy shader format (VFX) …
```

- Los cuatro shaders del proyecto están en **formato VFX legacy**, como los trajo la rama de Facepunch.
- El compilador legacy produce recursos con cabecera **9**, pero el motor nuevo espera **12**.
- Cada shader tarda unos 5 minutos en compilar (por la cantidad de variantes `F_GTA_*`) y después no carga. Por eso
  parece colgado.
- **Facepunch ya migró sus mounts:** el 2026-12-16 pasó los shaders de Quake a superficies Slang (`import sbox.surface.v1;`,
  `struct … : ISurface`) en el commit
  https://github.com/Facepunch/sbox-mounts/commit/f130828b08aef2180d9605b2062ecc63746c9a8e. El PR a Facepunch va a necesitar
  Slang de todas formas.

## Qué hacer
1. **Leer cómo lo hizo Facepunch:**
   - el commit de Quake y los demás shaders ya convertidos en `upstream/main`;
   - la documentación de superficies Slang de s&box (`sbox.game/dev/doc`, o el código fuente en `C:\Users\wilia\proyectos\sbox-public`):
     cómo se declaran texturas, atributos, `[Feature]`, alfa probado, translucidez, niebla y color de vértice
     secundario.
2. **Probar el convertidor del editor** ("Upgrade it from the prompt the editor shows") sobre una copia en `extracted/`,
   para ver qué deja hecho. Lo más probable es que no entienda las variantes propias, así que la conversión va a mano.
3. **Convertir los cuatro shaders**, sin perder nada de lo que hicieron la 03e y la 03h:
   - `renderware.shader` y `renderware_world.shader`:
     - edificios de SA: prelight día/noche con `DNBalance`, `Amb`, sin luz direccional;
     - alfa del juego: `alpharef`, DrawLast, NoZBufferWrite, dos caras;
     - translúcido como lo dejó la 03h;
     - alfa probado de las plantas;
     - la niebla con la posición correcta;
     - III y VC como estaban.
   - `renderware_sky.shader`: degradado del timecyc, sol, coronas y nubes (`F_GTA_SKY`), y el cielo de III/VC.
   - `renderware_water.shader`: la rama de SA (dos capas de `waterclear256`) y la de III/VC. Coordinar con la 03i.
   - Ajustar dónde el código crea materiales con esos shaders y sus variantes (`DffModelBuilder`, `MaterialLoader`,
     cielo, agua, plantas). Las features pasan a ser propiedades del material.
4. Borrar los `.shader_c` viejos y las copias `*.shader.legacy` que ya no sirvan. Nada de eso entra al PR.
5. **Probar en el editor y en el cliente**, con capturas antes y después en los puntos de la 03h:
   - árboles de Grove Street;
   - reja del puente del canal;
   - vista lejana con niebla;
   - cielo con sol;
   - agua;
   - una noche.
6. Medir el tiempo de compilación y de carga del mapa: que no vuelva a tardar minutos.

## Criterio
- El mapa carga en el cliente y en el editor con la build 26.12.17 o posterior, sin el aviso de formato legacy.
- Se ve igual que al terminar la 03h (hojas, rejas, niebla, sol, agua, noche).
- III y VC siguen cargando.
- El usuario lo confirma.

## Estado
- [x] Conversión de Facepunch estudiada (Quake, Source 1, UE2; `core/shaders/sky.shader`; código del motor en `sbox-public`)
- [x] `renderware.shader` / `renderware_world.shader` (superficies Slang)
- [x] `renderware_sky.shader` (módulo autónomo, como el cielo del motor)
- [x] `renderware_water.shader` (superficie Slang; las dos capas de SA y el agua de III/VC)
- [x] C# de materiales: `F_TRANSLUCENT`, `F_RENDER_BACKFACES`, `F_WRITE_DEPTH`; `.shader_c` viejos y `*.shader.legacy` borrados
- [x] Dos cuelgues de la 26.12.17 arreglados de paso: `ModelLoader` (`Model.Load` síncrono) y volúmenes de nado al cargar la escena
- [x] Probado en el cliente (5,5 s, sin avisos legacy) y en el editor; capturas en `extracted/capturas/03j_*`
- [ ] III y VC: no están instalados, sin probar
- [ ] Confirmado por el usuario

Detalle: `docs/fusion_renderware.md` § 03j, `docs/borealis.md` § Superficies Slang, BITACORA punto 32. Todo en el clon del fork,
sin commit.
