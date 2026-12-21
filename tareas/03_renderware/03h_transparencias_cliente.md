---
modelo: opus
esfuerzo: high
depende: [03e]
toca: [sbox-mounts: RenderWare/Assets/shaders/renderware.shader, RenderWare/Code/RenderWare/DffModelBuilder.cs, RenderWare/Code/GTA/Resource/TextureLoader.cs (MaterialLoader), RenderWare/Code/GTA/Resource/MountShader.cs (nuevo, si hace falta), RenderWare/Code/GTA/Resource/World/Weather/]
---
> **ALTO:** esta tarea es para **Opus** con esfuerzo **high**. Si tu modelo no es Opus, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 03h: transparencias y niebla en el cliente (errores de la fusión)

Lee antes `tareas/03_renderware/README.md` y **`docs/diagnostico_cliente_fork.md`**: los datos ya recogidos, sin
conclusiones.

## Lo que ve el usuario (2026-12-17, capturas del cliente)
- **No se ve ninguna textura con transparencia**: árboles sin hojas, palmeras sin hojas, rejas de alambre sin alambre.
  Solo se ven las partes opacas: troncos, marcos y tablas.
- **No hay niebla**: el horizonte queda recortado contra el cielo, sin degradado.
- El sol **sí** se ve, igual que el cielo.
- Borrar las copias `* copy.shader_c` no cambió nada.
- En el **editor** las hojas se ven, pero **parpadean**.
- Con el primer mount (`gtasa_mount`) no pasaba.

## Dato nuevo (2026-12-17): las capturas por script sí tienen hojas, la partida del usuario no
- Las capturas que saco por script en el editor (`fork_plantas_capturas.py`, `fork_objetos_capturas.py`) **sí muestran las hojas**
  (palmeras y árboles de Grove Street). El usuario, cargando el mapa por su cuenta, **no las ve**, y dice que ya pasa también
  en el editor.
- Diferencia de camino: el usuario escribe en la consola `map mount://gtasa/maps/sanandreas.scene` (reinicia la partida);
  los scripts usan `Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene" )` ya dentro de Play. `map` es un comando
  protegido: `ConsoleSystem.Run( "map ..." )` desde `run_csharp` da `Can't run 'map'`. El intento está en
  `_scripts/sbox/fork_mapcmd_capturas.py` (con `--cambio` usa `ChangeSceneAsync`, para comparar).
- Registro de la carga del usuario con `map` (13:13:16): `LoadScene of 627 models in 1 ms` (reutiliza los modelos de la carga anterior de
  la misma sesión del editor; la carga por script de las 13:09 tardó 302 ms), los cuatro shaders `loaded`, luz, niebla, cielo y exposición
  de GTA activos, sin errores de shader.
- Captura de la cámara de la partida del usuario en ese momento (`extracted/capturas/03f_mapcmd/vista_usuario_0.png`, desde una azotea junto
  al lavadero): las palmeras tienen fronda y hay un árbol redondo verde al fondo. El usuario dice que en su partida no se ven las hojas; esa
  captura la saqué yo con `camera_screenshot`, no es lo que muestra su pantalla.
- Sin resolver: qué muestra su pantalla y la mía a la vez, y qué cambia entre las dos (¿otra cámara?, ¿otro renderizado del cliente frente al
  de `camera_screenshot`?, ¿sesión recién iniciada o con modelos ya cargados?).

## Pistas
- Las hojas usan `F_GTA_BUILDING` + `F_ALPHA_BLEND`, que Borealis no trata como translúcido: van a la capa opaca, sobre el
  color de fondo y escribiendo profundidad, con `clip( alpha - g_flGtaAlphaRef … )`. Eso explica el parpadeo del editor
  y quizás el cliente: el orden y la profundidad dependen de la capa.
- El cliente usa los `.shader_c` del proyecto y el editor recompila la fuente. El primer mount incrustaba la fuente y la
  compilaba en el cliente (`MountShader`, crash 15 de la bitácora). Hay que comprobar si el `.shader_c` que carga el
  cliente trae las variantes `F_GTA_*`. Que `Shader.Load` diga "loaded" no lo demuestra.
- La niebla y el alfa pueden ser la misma causa: una variante que el cliente no tiene o que compila distinto.
- La hierba del PR 9 se arregló con `F_GTA_CUTOUT` (alfa recortado, sin mezcla). En el juego los edificios descartan
  por `alpharef` (02f).

## Qué hacer
0. **Comparar la captura de `camera_screenshot` con la pantalla real**: pedir al usuario una captura (F12) de su partida en el mismo
   punto y compararla con la del script (puede que `camera_screenshot` renderice con otra ruta que la vista del jugador).
1. **Reproducir en el cliente por script**, con capturas antes y después. En el editor no se reproduce. Puntos:
   - árboles de Grove Street;
   - las rejas del puente del canal;
   - una vista lejana para la niebla.
2. Encontrar la causa con datos: qué shader y qué variante usa cada material en el cliente, y si la niebla llega al
   shader. Anotar en `docs/diagnostico_cliente_fork.md` lo que se descarte.
3. Arreglarlo. Las opciones van de menor a mayor cambio:
   - alfa recortado (`F_GTA_CUTOUT`) para los materiales de edificios con alfa que el juego dibuja con `alpharef`,
     con mezcla real solo donde haga falta (`APPROXIMATION:` si cambia lo que se ve);
   - si el `.shader_c` es el problema, traer `MountShader` (fuente incrustada y compilada en el cliente).
4. Arreglar también el **parpadeo del editor**, con capturas seguidas antes y después.

## Criterio
- En el cliente se ven las hojas de los árboles y palmeras y las rejas de alambre, sin parpadeo.
- La niebla del timecyc se ve en el horizonte, igual que en el editor y en gtasa2sbox.
- El usuario lo confirma en el cliente.

## Estado
- [x] Reproducido en el cliente por script (`_scripts/sbox/fork_transparencias.py`, capturas en `extracted/capturas/03h_*`).
  `camera_screenshot` no existe en el cliente y en el editor no ve lo mismo que la pantalla: se captura con `screenshot` (F12).
- [x] Causa encontrada (`docs/diagnostico_cliente_fork.md`, segunda parte): Borealis no cuenta `F_ALPHA_BLEND` como
  translúcido y la capa opaca dibuja el color con prueba "igual" tras la prepasada, donde la variante con mezcla hacía
  `discard`; la niebla, por `CUSTOM_MATERIAL_INPUTS`, que deja la posición del material en el origen.
- [x] Transparencias arregladas (en el clon, sin commit): `F_TRANSLUCENT` en `renderware.shader` y `DffModelBuilder`,
  `F_ALPHA_TEST` en las plantas, fuera `F_GTA_CUTOUT`. En el cliente se ven hojas, reja de alambre y cables.
  La hierba con `F_ALPHA_TEST` necesitó además `m.Opacity = 1` tras el recorte (*alpha to coverage* la recortaba en la
  prepasada).
- [x] Niebla arreglada: `Material::Init( i.vPositionWithOffsetWs.xyz, i.vPositionSs )`. En el cliente se ve.
- [ ] Parpadeo del editor: con la cámara quieta no se reproduce ni antes ni después (5 capturas seguidas, 0–3 píxeles
  distintos). La causa probable (mezcla en la capa opaca) ya no está. Falta que el usuario lo confirme moviéndose.
- [ ] Confirmado por el usuario
- `renderware.shader_c` ya regenerado por el editor con la fuente final. Falta también comparar con el juego
  el tono de las copas a contraluz (toman azul del cielo, igual que en gtasa2sbox).
