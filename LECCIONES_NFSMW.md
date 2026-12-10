# Lecciones del port de NFS Most Wanted a s&box, para arrancar el mount de GTA SA

Escrito el 2026-12-10 desde el proyecto `C:\Users\wilia\proyectos\nfsmw2s&box`: port del manejo, modelos, sonido y
efectos de NFS Most Wanted PC 1.3 a s&box. Hoy es una base de vehículos para Sandbox con 38 autos publicados.

Aquí va solo lo que se aprendió en ese proyecto. Lo específico de los mounts de s&box (cargadores, `mount://`, la
condición de Steam, el tipo de proyecto `mount`) lo cubre el documento del chat de NFS Carbon
(`C:\Users\wilia\proyectos\nfsc2sbox`), que ya hizo un mount funcionando.

---

## 1. Qué sirve y qué no, al pasar de "addon con datos" a "mount"

En MW **extraíamos** los datos del juego con herramientas en Python (modelos, texturas, sonidos y física, pasados a
JSON, PNG y WAV), los metíamos en un addon y se publicaban. Un mount **lee los archivos originales en tiempo real**
desde la instalación del jugador. Consecuencias:

| En MW | En un mount de GTA SA |
|---|---|
| Herramientas Python que convierten a JSON/PNG/WAV, código `.csx` (Breen) que los lee | Lectores de formatos en **C# compilado** dentro del mount: los formatos se leen en el motor, no antes |
| Límite de tamaño de los datos en `.csx` (más de 128 MiB en la tabla de red "Scripts" trababa la carga al 68 %) | No aplica: los datos no viajan; **cada jugador necesita GTA SA instalado** |
| Reglas de Breen (`.csx` sin `struct`, sin `out`, crashes al mutar `Vector3`…) | No aplican al código compilado del mount, pero sí la **lista blanca** de APIs de s&box (sin `System.IO` con rutas reales, etc.) |
| Modelos armados con `Model.Builder` en tiempo de ejecución | Igual: el mount también arma modelos por código, así que valen las lecciones de render de la sección 5 |
| Publicar en el Workshop lo hace el usuario | Ver con el chat de NFSC cómo se distribuye un mount (hoy los mounts locales van en la carpeta `mounts/` de s&box) |

**Lo que sí se lleva tal cual:** la organización del trabajo, la ingeniería inversa, operar el editor por
consola, las lecciones de render, red, rendimiento y sonido, y la disciplina de "portar, no inventar".

**Ventaja de Python que conviene conservar:** las herramientas de inspección. Un lector de formato en Python o en
una consola C# aparte, que vuelque un `.dff`, `.txd` o `.ipl` a texto o PNG, acelera mucho depurar sin abrir el
editor. Lo ideal es **un solo lector por formato** (una biblioteca C# compartida por el mount y las herramientas de
consola), para no mantener dos versiones que se separan.

---

## 2. Organización del trabajo (lo que mejor funcionó)

- **`CLAUDE.md` corto + `tareas/00_COMUN.md`** con todas las reglas, que se carga en cada chat (`@tareas/00_COMUN.md`).
  Las reglas que se repiten en cada chat (idioma, no publicar, no tocar la instalación del juego, `python -I`) van ahí
  una sola vez.
- **`BITACORA.md`**: estado técnico completo, una sección por sistema y una lista "Dudas abiertas / pendientes"
  numerada. Cada chat edita solo su sección, con cambios pequeños (varios chats la editan a la vez).
  También lleva una **tabla de herramientas** con cómo regenerar cada cosa.
- **`PLAN.md`**: fases y decisiones grandes, con fecha y el porqué.
- **Un chat por tarea**, con su `.md` en `tareas/`: encabezado con `modelo:` (opus/sonnet/qwen), `esfuerzo:`,
  `depende de:` y `toca:` (los archivos que modifica, para saber qué tareas pueden ir en paralelo), un bloque
  "Qué hacer" por pasos y una sección **"Estado"** con casillas al final. Si el modelo del chat no es el de la tarea,
  no se ejecuta.
  - Opus para diseño, ingeniería inversa difícil y depuración; Sonnet para tareas acotadas; Qwen local solo para
    ahorrar tokens y siempre supervisado por un chat de Claude.
  - Tareas grandes, en carpeta con subtareas (tuneo tenía 01–08).
  - Al terminar una tanda, se **borran las tareas hechas** (quedan en el historial de git) y se deja una nota en
    `tareas/README.md`.
- **Git local, sin remoto.** Commits por tarea solo cuando el usuario lo pide; nunca `reset --hard` ni reescribir
  historia. La copia del juego y los repos de referencia **no se versionan**.
- **Comentario `APROXIMACIÓN:`** en el código cada vez que algo no es 1:1 con el juego (falta en el decomp, el motor
  no lo permite, valor a ojo), con su entrada en la BITACORA. Así después se encuentra todo lo que hay que revisar.
- **"Quién prueba qué":** Claude prueba por script (valores, capturas, consola) y al final dice **exactamente qué
  probar** en el juego y con qué comparar del original. El usuario es quien juega.
- **Pensar en "base" desde temprano.** En MW se empezó atado a un auto (el BMW) y después hubo que convertirlo en
  base de vehículos (tareas 02–09). En GTA SA hay cientos de vehículos, peds, armas y objetos: diseñar desde el día 1
  para que todo salga de los datos (`vehicles.ide`, `handling.cfg`, `peds.ide`, `weapon.dat`…), nunca nada fijo a un
  modelo.

---

## 3. Ingeniería inversa: portar, no inventar

- **Regla 1:** antes de escribir un sistema, buscar cómo lo hace el juego y traducirlo con los mismos nombres y la
  misma estructura. En MW se usó el decomp comunitario (`nfsmw-main`) y, cuando faltaba una función o era distinta en
  PC, **Ghidra sobre el ejecutable de PC**.
- **Tener todo el ejecutable decompilado en disco** cambió el ritmo: `re/speed_decomp/` tiene un `.c` por función
  con los nombres de `symbols.json`, más un índice `index.tsv` (dirección, tamaño, nombre, archivo). Con Grep se
  encuentra cualquier cosa sin abrir Ghidra. Para GTA SA conviene lo mismo desde el primer día (ver herramientas
  en `nfsmw2s&box/tools/ghidra/`).
- **Para GTA SA:** existe un proyecto comunitario de ingeniería inversa de `gta_sa.exe` 1.0 US (gta-reversed) y la
  documentación de formatos de GTAMods/GTAForums. **Verificar** qué versión cubren: la versión de Steam actual no es
  la 1.0 US. Los archivos de datos son compatibles, pero las direcciones del ejecutable no.
- **Los datos salen de los archivos del juego, nunca a mano.** En MW, de `attributes.bin` con un extractor; en GTA SA
  saldrán de `handling.cfg`, `.ide`, `.ipl`, `.dat`, `timecyc.dat`, etc. En un mount esto es natural: el mount los
  lee al montar.
- **Validar lectores contra herramientas de la comunidad** (en MW se comparó el VLT con VaultLib): misma cantidad de
  registros y los mismos valores. Ahorra semanas de errores sutiles.

---

## 4. Operar el editor de s&box por consola

- CLI: `"C:/Program Files (x86)/Steam/steamapps/common/sbox/bin/managed/sbox-cli.exe"` (instrucciones del motor:
  `sbox-cli --skill sbox-cli`). Se ejecuta desde la carpeta del proyecto abierto. `--list` dice qué editores hay
  abiertos y con qué proyecto.
- Llamadas que más se usaron: `editor_status`, `play_start` / `play_stop`, `read_console '{"minimumLevel":"Warn"}'`,
  `camera_screenshot`, `run_csharp '{"path":"archivo.cs"}'`. `run_csharp` es el cuerpo de un método async en C#
  normal (puede usar `await Task.Delay`) y en Play corre en el contexto del juego.
- **Editor propio por MCP:** `sbox-cli --project <dir>` habla MCP por stdin/stdout (una línea JSON-RPC por mensaje).
  La clase `Mcp` de `nfsmw2s&box/tools/sbox/publish_cars.py` es reutilizable: abre el editor, espera a que compile
  (`wait_compiled`), entra en Play, corre scripts, saca capturas y cierra.
  **Ojo:** si ya hay un editor abierto con ese proyecto, `--project` **se conecta a ese** en vez de abrir otro. Antes
  de `play_start`/`play_stop`, mirar `editor_status`: el editor se comparte entre chats y con el usuario.
- **Prueba de humo tras cada update de s&box** (`tools/sbox/smoke_test.py`): abre el editor, entra en Play, aparece
  el auto, lo maneja 40 s y muestra los avisos. El 2026-12-08 una update de s&box hizo crashear el juego al aparecer
  cualquier auto; con la prueba se encontró y arregló en horas. Hacer una equivalente para el mount (montar, cargar un
  modelo, un vehículo, un ped y una zona del mapa).
- **Crash del proceso entero:** el log de s&box no lo muestra. El motivo y la pila están en el Visor de eventos de
  Windows (Aplicación, origen ".NET Runtime"); los volcados, en `%LOCALAPPDATA%\CrashDumps`.
- **Hot-reload:** con cambios grandes (renombrar clases o cambiar firmas en muchos archivos) se atasca con tipos
  viejos: cerrar y reabrir el editor. Si la consola dice *"The edit would invalidate the structural dependencies"*,
  **el cambio no se aplicó** y sigue corriendo el código viejo sin otro aviso.
- `Components.Get<T>()` no encuentra componentes apagados (usar `FindMode.EverythingInSelf`). Los componentes de
  script no se llaman por reflexión, pero sí se leen y escriben sus campos y propiedades.
- Para capturar desde otra cámara: crear un `CameraComponent` con `IsMainCamera = false` y pasar el id de su
  `GameObject` a `camera_screenshot`. Una cámara con `Priority` alta **no** le gana a la del jugador de Sandbox.
- Leer el código de s&box: repo `sbox-public` (clonado en `C:\Users\wilia\proyectos\sbox-public`). Con sparse
  checkout, `git show HEAD:<ruta>` lee archivos que no están en disco. Mirar el diff del último commit cuando una
  update rompe algo.

---

## 5. Render (Borealis) y modelos armados por código

- s&box ya renderiza con **Borealis** (Vulkan). No hay que "migrar": hay que adaptarse cuando cambia algo.
- **Shader `complex`**, medido en Play (tarea 17):
  - `TextureRoughness` se compila con `processor=Inverse` (el shader ve `1 - valor`).
  - `g_flRoughnessScaleFactor` (rango 0–2) escala la **suavidad**: rugosidad = `1 - textura × factor`. Más factor
    da más espejo.
  - `g_vColorTint` se interpreta como **sRGB**.
  - `TextureTranslucency` toma un solo canal (el rojo): la máscara de alfa va en una imagen aparte, en gris.
  - En un material creado por código, asignar siempre todas las texturas (si no, quedan las de cuadros por defecto).
- **Mallas de `Model.Builder`:**
  - `Model.Bounds` puede salir ±infinito: calcular y poner los límites a mano (afecta recorte y sombras).
  - Cuidar normales, tangentes y el orden de los triángulos al cambiar de ejes: un cambio de mano invierte las caras.
  - `Mesh.CreateVertexBuffer`/`CreateIndexBuffer` solo aceptan `List`.
- **`ModelRenderer.SetMaterial( mat, índice )` ignora el índice** (pone `MaterialOverride` a todo el modelo). Para
  cambiar un material de un modelo con varios: un `ModelRenderer` por grupo de material.
- `ModelRenderer.RenderType = Off` **no oculta** el modelo (solo apaga la sombra). Para ocultar algo en una cámara:
  etiqueta en el `GameObject` + `CameraComponent.RenderExcludeTags`.
- **Sprites y flares** (faros, luces): `ParticleEffect` + `ParticleSpriteRenderer` (`Additive`, `Lighting = false`,
  `DepthFeather = 0`) con `Emit`/`Terminate` cada cuadro sirve de "quad que mira a la cámara".
- **Texturas dinámicas:** `Texture.Create( w, h, ImageFormat.RGBA8888 ).WithDynamicUsage().WithMips().Finish()` +
  `Update( Bitmap )` (los mips se generan solos). Así se compusieron los vinilos en MW.
- **Sombras:** tras la update del 8 de diciembre, las sombras de los modelos armados por código se veían mal en los
  clientes y bien en el editor, mientras el buggy compilado de s&box se veía bien. Comparar siempre contra un modelo
  compilado del motor para saber si el problema es nuestro.

---

## 6. Ejes y unidades

- MW: X derecha, Y arriba, Z adelante, metros. s&box: **X adelante, Y izquierda, Z arriba, pulgadas**.
- **Un solo archivo de conversión** (`MWSpace`: `ToSbox`, `ToMW`, `DirToSbox`, `DirToMW`, `MetersToInches`), y la
  simulación corre en los ejes del juego original. Convertir solo en la frontera con el motor.
- El compilador **no avisa** si se mezcla un vector del juego con uno de s&box (los dos son `Vector3`). Nombrar las
  variables con el espacio (`posMW`, `posSbox`).
- GTA SA usa Z arriba y metros (verificar la mano y el sentido de Y contra el motor). La conversión será más simple
  que en MW, pero conviene centralizarla igual desde el primer día.

---

## 7. Física y gameplay dentro de Sandbox

- **Simulación propia, motor solo como soporte:** el manejo de MW corre con su propio integrador. De s&box se usa
  `Rigidbody` para mover el cuerpo con las velocidades que calcula la simulación, más trazas contra el mundo:
  - `Scene.Trace.Ray`, `Sweep( rigidbody, desde, hasta )`, `Box( BBox, … ).Rotated( rot )` y `Sphere`;
  - `IgnoreDynamic()`/`IgnoreKeyframed()`;
  - `StartedSolid`, `Fraction` y `HitPosition`.

  Si GTA SA va a sentirse como GTA SA, el manejo (`handling.cfg` + la lógica de `CAutomobile`) se porta, no se
  reemplaza por los vehículos de s&box. Decidirlo temprano.
- **Choques mezclados** (tarea 14): las colisiones de s&box interferían con las nuestras. Se resolvió usando la forma
  de colisión del juego para los choques, sin que el motor empuje por su cuenta. Prever lo mismo para autos, peds y
  props.
- **Integración con Sandbox:**
  - entrar y salir del vehículo con `BaseChair`;
  - entrada con `IPlayerControllable` / `ClientInput`;
  - cámara propia con `Local.IPlayerEvents.OnCameraPostSetup( CameraComponent )` (`ICameraModifier` no está
    disponible).

  `BaseChair.AskToLeave`/`EnterChair` son `[Rpc.Host]` y validan `Rpc.Caller`: se llaman desde el cliente del
  jugador, no desde el host.
- **Edición con la tecla C de Sandbox:** propiedades `[Property, ClientEditable, Sync( SyncFlags.FromHost )]` en un
  componente de la **raíz** del objeto de red. Sandbox pone el valor en el host y se sincroniza a todos. Así se hizo
  el tuneo (pintura, vinilos, piezas, mejoras). Útil para colores de autos (`carcols.dat`) y variantes.
- **Probar por script:** desactivar el componente que lee los controles reales y poner controles falsos
  (`OverrideControls`). Buscar objetos por componente, no por nombre.

---

## 8. Multijugador

- **Simula solo quien tiene la autoridad:** `if ( IsProxy ) return;`. Lo visual y el sonido, locales.
- **Objetos creados en ejecución** (piezas, efectos, mallas): `go.Flags |= GameObjectFlags.NotNetworked;
  go.NetworkMode = NetworkMode.Never;`. Si no, viajan en el snapshot a los demás, y un refresco de red **borra** los
  hijos `Snapshot` del cliente que no vengan en él. Una malla de `Model.Builder` no viaja.
- Un `GameObject` destruido no es `null`: usar `IsValid()`.
- Nada que afecte a todos (cámara lenta global, pausar el tiempo).
- **Mount:** cada cliente arma sus propios modelos desde **su** instalación. Lo que se sincroniza tiene que ser
  chico e independiente de la PC (nombre del modelo, colores, estado), nunca la malla ni rutas locales.

---

## 9. Rendimiento

- **Medir antes de optimizar:** en MW, `tools/sbox/test_fps_events.cs` registra el tiempo de cada cuadro con eventos
  repetidos (nitro, choques). Así se encontró una caída de 7 a 28 ms por cuadro.
- **Nada de cargar recursos por evento:** `SoundFile.Load` cada vez que sonaba una voz causaba tirones. Cachear y
  precargar en `OnStart`. En un mount, con más razón: cachear modelos, texturas y sonidos ya armados (un `Dictionary`
  por ruta) y armar en segundo plano lo pesado (zonas del mapa, peds).
- **Repartir el trabajo pesado entre cuadros** (en MW, la composición de vinilos se hace por filas).
- Picos de ~130 ms por recolección de basura cada 1–2 minutos: reducir asignaciones por cuadro (reutilizar listas y
  arreglos).
- El mapa de GTA SA es enorme: **streaming por zonas desde el principio** (IPL + LOD + distancia de dibujo), no
  cargar todo y después optimizar.

---

## 10. Sonido

- s&box solo reproduce: `Sound.PlayFile( SoundFile, … )` / `SoundHandle`. En addons no hay `SoundStream`; en un
  mount, preguntar al chat de NFSC qué se puede (generar o decodificar audio en el cargador).
- La lógica de mezcla es del juego (en MW, AEMS/GINSU portados). s&box solo hace sonar. Lo mismo para GTA SA: bancos
  SFX, streams y la lógica de `CAudioEngine` se portan.
- Un sonido que "no se oye" puede no estar cargándose (en MW, el turbo nunca se rehacía al cambiar la mejora). Loguear
  qué banco se eligió y por qué.

---

## 11. Publicación y tamaño (aunque el mount no publique datos)

- El editor publica **todo `Assets/`** si `PublishUsedAssetsOnly` es `false`. Dos prefabs de prueba en `Assets/test/`
  arrastraron el buggy de s&box y materiales de construcción: el paquete pasó de 12 a 56 MB sin que nadie lo notara.
  **Las cosas de prueba van fuera de `Assets/`**, o se excluyen explícitamente.
- Lo que un asset usa de otro paquete se **copia** dentro al publicar (no queda como dependencia).
- `FromProject` (publicar por script) **no aplica** las reglas `Resources` del `.sbproj`: solo las usa el asistente
  del editor.
- **Prueba en seco siempre** antes de publicar, que liste archivos y tamaños por carpeta. Revisar las notas de cambio
  **antes** de correr un publicador con `Publicar = true`: un Ctrl+C no alcanza a frenar la subida.
- Publicar lo hace solo el usuario.

---

## 12. Lista para el día 1

1. `CLAUDE.md` + `tareas/00_COMUN.md` (reglas), `BITACORA.md`, `PLAN.md` y `tareas/README.md`. Reglas fijas:
   español, no modificar la instalación de GTA SA, no versionar archivos del juego, no publicar ni instalar sin
   preguntar.
2. Pedirle al chat de NFSC su documento de mounts y copiar su esqueleto de proyecto (`.sbproj` tipo `mount`,
   enlace en `mounts/`, clase del mount).
3. Ejecutable decompilado en disco (Ghidra, una función por archivo + índice) y referencias comunitarias clonadas en
   `references/` (sin versionar).
4. Biblioteca de formatos con un lector por formato y su herramienta de volcado. Orden sugerido:
   1. IMG (archivo contenedor);
   2. TXD (texturas);
   3. DFF (modelos);
   4. COL (colisiones);
   5. IDE e IPL (definición y ubicación de objetos);
   6. `handling.cfg`, `vehicles.ide` y `carcols.dat`;
   7. IFP (animaciones), para los peds;
   8. audio.

   Validar cada uno contra una herramienta de la comunidad.
5. Archivo único de conversión de ejes y unidades.
6. Prueba de humo por script desde la primera semana: montar, cargar un vehículo, un ped, un arma y una zona, y
   capturar.
7. Primera entidad de punta a punta (un vehículo aparecible en Sandbox con su manejo portado) antes de abrir frentes
   en paralelo. En MW, el BMW completo primero y después la base sirvió para descubrir todos los problemas del motor
   con un solo caso.
