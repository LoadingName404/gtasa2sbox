---
modelo: sonnet
esfuerzo: high
depende: [02b, 02f, 02e]
toca: [src/GtaSaFormats/Formats/Dff/ (UvAnim), sbox/gtasa_mount/Code/Materials/ (parámetro UV), sbox/gtasa_mount/Assets/shaders/gtasa_world.shader (transformación UV), sbox/gtasa_mount/Code/World/Anim/, src/GtaSaTool/Program.UvAnim.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 02p: texturas animadas (UV anim) y objetos `anim` del mapa

## Qué reportó el usuario (2026-12-13)
Las texturas que en el juego se mueven están quietas. Ejemplos para comparar:
- el letrero del bar cerca de Grove Street;
- los letreros y neones de los casinos en la calle principal de Las Venturas (The Strip).

## Cómo lo hace el juego
- **Animación UV (lo principal).** El DFF trae un `UvAnimDictionary` (chunk `0x2B`) con animaciones de RenderWare
  (`RtAnimAnimation`, interpolador UV: fotogramas con matriz UV 2×3 o escala, giro y traslación). Cada material nombra
  las suyas en el `UvAnimPlg` (`0x135`). Cada cuadro el juego avanza el tiempo
  (`CEntity` → `MaterialUpdateUVAnimCB`, 0x532D70: `RpMaterialUVAnimAddAnimTime` + `RpMaterialUVAnimApplyUpdate`) y el
  material dibuja con esa matriz UV.
  - Hoy: `DffFile.HasUvAnimDictionary` solo detecta el chunk y `DffMaterial.UvAnimations` lee los nombres. **Falta
    decodificar el diccionario.**
  - Referencias: `references/engine/librw/src/uvanim.cpp` y `anim.cpp` (formato exacto), gta-reversed
    `Entity.cpp` (`MaterialUpdateUVAnimCB`, cuándo se actualiza), DragonFF (exportador de UV anim, para validar).
- **Objetos `anim` del IDE** (54 en el censo de la 02d). Son clumps con jerarquía animados con un IFP de `anim.img`
  (por ejemplo, letreros que giran). Hoy el mount arma solo el atómico (pendiente 4 de `BITACORA.md`).
  - Referencias: gta-reversed `CAnimatedBuilding` / `CClumpModelInfo` y la tarea de animación de peds, si ya hay
    lector IFP.
- **No confundir** con los `tobj` (cambian de modelo según la hora, son de la 02i) ni con las luces 2DFX: muchos neones
  de Las Venturas combinan las tres cosas. Hay que revisar qué tiene cada letrero antes de culpar a esta tarea.

## Qué hacer
1. **Censo.** Con `GtaSaTool uvanim`: cuántos DFF del mapa tienen diccionario, cuántas animaciones y qué materiales
   las usan. Incluir los modelos del bar de Grove Street y de los casinos del Strip.
2. **Lector del diccionario** en la biblioteca. Validarlo contra librw o DragonFF: mismas animaciones, misma duración y
   mismos fotogramas.
3. **Shader del mundo.**
   - Agregar una transformación UV por material (matriz 2×3) en `gtasa_world.shader`.
   - Coordinar con la 02f: es su archivo. El cambio es mínimo y va anotado.
   - El material sin animación queda igual (identidad).
4. **Reproducción.**
   - Un componente que avanza el tiempo de cada animación como el juego (en bucle, interpolando entre fotogramas)
     y actualiza los atributos del renderer.
   - Que sea barato: una sola actualización por modelo y por cuadro, compartida entre instancias. En el juego el
     tiempo es por material, no por instancia (verificar en `MaterialUpdateUVAnimCB`).
5. **Objetos `anim` del IDE.**
   - Armar la jerarquía y reproducir su IFP.
   - Si no hay lector IFP todavía, dejarlo propuesto en `tareas/README.md` y cerrar la parte UV.

## Criterio
- El letrero del bar de Grove Street y los letreros de los casinos del Strip se mueven igual que en el juego: misma
  velocidad y mismo sentido. Comparar de noche y de día.
- Sin costo visible en el tiempo por cuadro (criterio de la 02k).

## Estado
- [ ] Censo de UV anim
- [ ] Lector del diccionario validado
- [ ] Shader con transformación UV
- [ ] Reproducción en el mapa
- [ ] Objetos `anim` del IDE (o propuesta si falta IFP)
