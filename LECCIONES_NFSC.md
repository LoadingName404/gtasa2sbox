# Lecciones del mount de NFS Carbon para s&box, para arrancar el mount de GTA SA

Escrito el 2026-12-10 desde `C:\Users\wilia\proyectos\nfsc2sbox`, el mount de Need for Speed: Carbon (PC 1.4). Lee en
tiempo real la instalación del jugador y, en el editor, registra 95 autos manejables, 757 secciones de Palmont con
colisión, escenas de noche y de día, cielo, niebla, emisores y sonido del motor.

Complementa a `LECCIONES_NFSMW.md` y no repite lo que ese documento ya dice (organización, ingeniería inversa,
`sbox-cli`, `Model.Builder`, `complex.shader`, red y rendimiento en general). Este cubre **cómo se hace un mount**.

Marcas:

- **Verificado:** probado en el editor de s&box en este proyecto, entre el 2026-11-26 y el 2026-12-03.
- **(verificar):** leído en el código de s&box o de los mounts oficiales, o deducido, pero no probado aquí.
- **Todo lo específico de GTA SA** (formatos, versiones, AppID) sale de conocimiento general y no se probó: va
  marcado (verificar) aunque parezca obvio.

Rutas de s&box que se citan:

| Qué | Dónde |
|---|---|
| Instalación | `C:\Program Files (x86)\Steam\steamapps\common\sbox` |
| Código del motor | `references/sbox/sbox-public` en nfsc2sbox (clon parcial del 2026-11-26: `engine/Sandbox.Mounting`, `engine/Sandbox.Engine/Game/Mount`) |
| Mounts oficiales de Facepunch | `references/sbox/sbox-mounts`: Doom, GoldSrc, Quake, SourceEngine… La mejor referencia que hay. |

---

## 1. Esqueleto de un mount

### 1.1 Carpetas y enlace

```
gtasa2sbox/
  sbox/gtasa_mount/          ← proyecto de tipo mount
    gtasa_mount.sbproj
    Code/                    ← el código del mount; todo lo que hay aquí se compila, junctions incluidas
      Assembly.cs            ← global usings
      GtaSaMount.cs
      Formats/  → junction a src/GtaSaFormats/Formats   (ver sección 7)
    Assets/                  ← solo lo ve el editor (ver 3.3)
  sbox/gtasa/                ← proyecto de juego (si lo hay)
  src/GtaSaFormats/          ← biblioteca de formatos
```

s&box carga los mounts desde **`<sbox>\mounts\`**. No es `game/mounts/`, que no existe. Busca ahí, recursivamente,
`.sbproj` de tipo `mount` (el editor los compila al arrancar) y también DLL ya compiladas, que es como vienen los
oficiales (`mounts/Doom/package.local.doom.dll`). Para desarrollar sin copiar nada, crea una junction desde `mounts\`
hacia la carpeta del proyecto. En nfsc2sbox la creó el usuario, así:

```
mklink /J "C:\Program Files (x86)\Steam\steamapps\common\sbox\mounts\gtasa" "C:\Users\wilia\proyectos\gtasa2sbox\sbox\gtasa_mount"
```

El editor genera miniaturas en `sbox/<mount>/Mounts/`. Son derivadas del juego, así que van en `.gitignore`.

### 1.2 `.sbproj` de tipo `mount` (verificado)

Desde la actualización de s&box del 2026-11-30 (sbox-public `aad80153`), `Directory.LoadAddons` **salta** todo
`.sbproj` de `mounts/` que no sea `"Type": "mount"`. Lo dice en el log: *"Mount X is not a mount project,
skipping."*. El de Carbon, recortado:

```json
{
  "Title": "gtasa_mount",
  "Type": "mount",
  "Org": "local",
  "Ident": "gtasa_mount",
  "Schema": 1,
  "HasAssets": true,
  "AssetsPath": "",
  "HasCode": true,
  "CodePath": "/code/",
  "PackageReferences": []
}
```

Lo que trajo ese cambio:

- Un proyecto `mount` compila código y puede tener proyecto de editor y librerías.
- **No se puede publicar ni exportar.** Va "con el juego".
- Su código no referencia al juego padre.
- Los addons pasaron a ser solo contenido, sin código. Por eso todo el código que Sandbox tenga que ejecutar va en el
  mount (ver 5.3).

El `ident` del proyecto (`gtasa_mount`) no es el `Ident` de la clase del mount (`gtasa`, el que va en
`mount://gtasa/...`).

### 1.3 La clase del mount (verificado)

`Code/Assembly.cs`:

```csharp
global using Sandbox;
global using Sandbox.Mounting;
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading.Tasks;
```

Esqueleto mínimo que funcionó: lo esencial de `sbox/nfsc_mount/Code/NfscMount.cs`.

```csharp
public sealed class NfscMount : BaseGameMount
{
    const long HostAppId = 228980;            // juego de Steam anfitrión (ver sección 2)
    public const string Root = "nfsc";        // carpeta de la junction dentro del anfitrión

    public override string Ident => "nfsc";   // → mount://nfsc/...
    public override string Title => "Need for Speed Carbon";
    public override long? SteamAppId => null; // null: no mostrar el arte del anfitrión

    internal BaseFileSystem FileSystem { get; private set; }
    public static NfscMount Current { get; private set; }   // para los componentes del mount

    protected override void Initialize( InitializeContext context )
    {
        if ( !context.IsAppInstalled( HostAppId ) ) return;
        FileSystem = context.GetFileSystem( HostAppId );
        IsInstalled = FileSystem?.FileExists( $"{Root}/NFSC.exe" ) ?? false;
    }

    protected override Task Mount( MountContext context )
    {
        // Solo índices: leer lo mínimo y registrar. Los recursos se arman al pedirlos.
        foreach ( var tex in LeerIndiceDeTexturas() )
            context.Add( ResourceType.Texture, $"global/hud/{tex.Name.ToLowerInvariant()}", new TpkTextureLoader( tex ) );
        context.Add( ResourceType.Model, "cars/350z/350z", new CarModelLoader( "350Z" ) );
        // context.AddError( "..." ) registra un error sin abortar el montaje

        Current = this;
        IsMounted = true;
        return Task.CompletedTask;
    }
}
```

Un cargador es un `ResourceLoader<TuMount>`. `Load()` se llama **al pedir la URL**, no al montar. `Host` es el mount
y `Path` la ruta registrada.

```csharp
public sealed class CarModelLoader( string car ) : ResourceLoader<NfscMount>
{
    protected override object Load() => Build( Host.Data, car, Path );   // devuelve un Model
}
```

### 1.4 Rutas `mount://` (verificado)

- `context.Add( ResourceType.Model, "cars/240sx/240sx", ... )` se pide como
  `Model.Load( "mount://nfsc/cars/240sx/240sx.vmdl" )`. Lo comprobó el editor: 49 mallas.
- La extensión la pone el tipo: `.vmdl` (Model), `.vtex` (Texture), `.prefab` (PrefabFile), `.scene` (Scene). Para
  `.vsnd` (Sound), `.skel` (AnimationSkeleton) y `.anim` (AnimationClip): (verificar).
- Convención de Carbon: todo en minúsculas, `<archivo sin extensión>/<recurso>`. Por ejemplo,
  `global/hudtexrace/icon_wrongway.vtex`.
- Tipos que existen (`ResourceType`, clon del 2026-11-26): `Text, Binary, Model, Scene, Texture, Sound, Material,
  PrefabFile, GameResource, AnimationGraph, AnimationSkeleton, AnimationClip`.

### 1.5 Montaje perezoso (verificado)

El mount no se monta solo. Hasta que alguien lo monta, `Model.Load("mount://…")` o `Texture.Load` responden
*"Couldn't find file"*, aunque en el editor se vean los modelos. Hay que montarlo en dos lugares:

- En un script de prueba (`run_csharp`), antes de cargar nada:
  `await Sandbox.Mounting.Directory.Mount( "nfsc" );`
- En el juego, una vez antes del primer `Model.Load`. En Carbon, `GameData.EnsureMounted()` lo llama desde
  `NfscVehicle.OnLoad`:

  ```csharp
  try { await Sandbox.Mounting.Directory.Mount( "nfsc" ); } catch ( Exception ) { }
  ```

Además, **cada vez que el mount se recompila queda sin montar**, y hay que volver a llamar a `Directory.Mount`.

El proyecto de juego declara el mount en su `.sbproj` con `"Mounts": [ "nfsc" ]`. Si eso basta fuera del editor está
sin verificar (ver 2.3).

### 1.6 Recompilar o reiniciar (verificado)

- Antes del tipo `mount`, cambiar el código exigía reiniciar el editor. Ahora **el mount hace hotload**: al regenerar
  un `.cs`, el log volvió a decir "95 autos registrados".
- Aun así, tras el hotload el `NfscMount` y sus cargadores **siguen siendo los del ensamblado viejo**: los modelos ya
  registrados no cambian hasta reiniciar el editor. Para probar sin reiniciar, llama al método `Build` del ensamblado
  nuevo por reflexión, o deja `Build` público y estático.
- Las escenas que registra el mount (`SceneLoader`) también necesitan reiniciar el editor para regenerarse.
- Trampas del hotload: sección 6.

---

## 2. La condición de Steam

### 2.1 Qué exige el motor (verificado en el código y en uso)

`InitializeContext` (`engine/Sandbox.Mounting/MountedGame/InitializeContext.cs`) ofrece:

- `IsAppInstalled( appid )` → `SteamApps().BIsAppInstalled( appid )`.
- `GetFileSystem( appid )` → `SteamApps().GetAppInstallDir( appid )`, envuelto en un `LocalFileSystem` **de solo
  lectura** con raíz en esa carpeta. Es un Zio `PhysicalFileSystem`: por debajo es `System.IO` y **sigue junctions y
  symlinks sin revisar**.
- El `"Path"` de `config/mounts.json` (`{ "ident": { "Enabled": true, "Path": "..." } }`) **solo se usa en servidores
  dedicados** (`IsDedicatedServer`). En el cliente se ignora.
- El código del mount no puede abrir rutas reales (lista blanca, sección 5). Solo ve lo que da `GetFileSystem`:
  `FileExists`, `DirectoryExists`, `ReadAllBytes`, `OpenRead`. Con `OpenRead` se lee por offset sin cargar el archivo
  entero: así se leen las secciones de `STREAML5RA.BUN`.

### 2.2 El truco de la junction (verificado en esta PC)

Carbon no está en Steam. Por eso se crea una junction dentro de un juego de Steam **instalado** que hace de
anfitrión: Steamworks Common Redistributables (AppID 228980), que todos tienen y nadie desinstala.

```
mklink /J "C:\Program Files (x86)\Steam\steamapps\common\Steamworks Shared\nfsc" "E:\Program Files (x86)\EA GAMES\Need for Speed Carbon"
```

El mount comprueba `nfsc/NFSC.exe` dentro del anfitrión.

Riesgos:

- Si se desinstala el anfitrión, algunos borrados recursivos siguen la junction. Antes, quítala con `rmdir` (borra
  solo el enlace).
- Solo sirve en la PC que tiene la junction.

Plan B, que no se hizo: compilar s&box desde fuente y que el cliente también acepte el `"Path"` de `mounts.json`.
Son unas dos líneas en `InitializeContext`.

### 2.3 Fuera del editor y con otros jugadores

- **Probado solo en el editor**, incluido Play con Sandbox como juego padre. Cómo encuentra el mount un cliente de
  s&box fuera del editor (el juego normal, un servidor) está sin probar: es una duda abierta en la BITACORA de
  nfsc2sbox (verificar).
- **El cliente no carga la carpeta `Assets/` del mount**, solo su código (comprobado con los shaders, ver 3.3).
- Con otros jugadores, cada cliente necesita el juego instalado y arma sus propios modelos desde **su** instalación.
  Solo se sincroniza lo chico (ver `LECCIONES_NFSMW.md` §8).
- **Publicar o distribuir hoy:** un proyecto `mount` no se puede publicar en el Workshop. Los mounts oficiales vienen
  con s&box como DLL en `mounts/`. Hoy no hay una vía conocida para repartir un mount de terceros; habría que
  copiar la DLL a mano en `mounts/` (verificar, y preguntar a Facepunch). `sbox-mounts/BuildMounts.bat` necesita el
  motor compilado desde fuente (`%FACEPUNCH_ENGINE%`).

### 2.4 GTA SA en Steam (verificar)

- GTA San Andreas en Steam tiene el **AppID 12120** y se instala en
  `steamapps\common\Grand Theft Auto San Andreas` (verificar las dos cosas). Si el jugador tiene esa versión, **no hace
  falta la junction**:

  ```csharp
  const long GtaSaAppId = 12120;
  protected override void Initialize( InitializeContext ctx )
  {
      if ( !ctx.IsAppInstalled( GtaSaAppId ) ) return;
      FileSystem = ctx.GetFileSystem( GtaSaAppId );
      IsInstalled = FileSystem?.FileExists( "models/gta3.img" ) ?? false;
  }
  public override long? SteamAppId => 12120;   // así s&box puede mostrar el arte del juego (verificar)
  ```

- **Copias que no son de Steam** (CD 1.0, Rockstar Launcher): conserva el truco del anfitrión como alternativa. Prueba
  primero el AppID 12120 y, si no está, una junction `Steamworks Shared\gtasa`. Si el usuario solo tiene la de Steam,
  basta con la primera opción.
- **Versión de Steam frente a la 1.0 US** (verificar todo):
  - El ejecutable de Steam no es el 1.0 US. Las direcciones de gta-reversed y de casi todos los mods son de 1.0 US.
    Para Ghidra sirve un `gta_sa.exe` 1.0 US. Lo que el mount lee son los archivos de datos, no el ejecutable.
  - La versión de Steam quitó canciones con licencia de las radios. Hubo cambios en `audio/` y quizá en algunos
    `.dat` y en `gta3.img`.
  - Al menos una actualización de Steam cambió archivos. Lee las versiones de los datos (cabeceras RW de DFF y TXD,
    versión del IMG) y **no supongas** una sola versión.
  - La Definitive Edition es otro juego, con otro motor y otros formatos: no sirve.
- Haz que el mount detecte la versión, por tamaño o hash de algunos archivos clave, y lo escriba en el log al
  montar.

---

## 3. Cargadores

### 3.1 Texturas (verificado)

```csharp
return Texture.Create( w, h, ImageFormat.DXT1 )      // DXT1/3/5, BGRA8888, RGBA8888…
    .WithName( name )
    .WithData( SmallestMipFirst( data ) )
    .WithMips( mips )
    .WithStaticUsage()
    .Finish();
```

- **Con `WithMips(n > 1)`, los datos van del mip más chico al más grande**, al revés que en DDS, TPK y (verificar)
  TXD. En el orden de DDS la textura sale revuelta. Pasó con todas las texturas globales de Carbon: llantas, rotores.
  Reordena siempre; código en `TpkTextureLoader.SmallestMipFirst` (`sbox/nfsc_mount/Code/TextureLoader.cs`).
- **Paletizados y formatos raros:** la biblioteca los convierte a BGRA8888 (`ToBgra8()`) y se suben con
  `ImageFormat.BGRA8888`. Carbon tenía P8, L8, A8L8, A8 y X8R8G8B8. GTA SA tiene en los TXD PAL8 y PAL4 con paleta,
  1555, 565, 4444 y 888 (verificar): misma receta. Para formatos con mips, convierte cada mip.
- Si el archivo ya es un DDS, sirve `Sandbox.Mounting.TextureLoader.FromDds( bytes )` (verificar si sirve para mips
  de TXD reempaquetados).
- **No te fíes de `Texture.GetBitmap` para revisar**: con DXT3 devuelve alfa 0 aunque se dibuje bien, y
  `GetPixels`/`GetBitmap` fallan con texturas DXT creadas en código desde Borealis. Revisa en la herramienta de
  consola, volcando a PNG.
- Las texturas se crean en el hilo principal: ver 4.1.

### 3.2 Modelos: render y colisión (verificado)

- Vértice propio con atributos, `List`/arreglo, y `Mesh.CreateVertexBuffer`/`CreateIndexBuffer`:

  ```csharp
  [StructLayout( LayoutKind.Sequential )]
  struct WorldVertex
  {
      [Sandbox.VertexLayout.Position] public Vector3 Position;
      [Sandbox.VertexLayout.Normal] public Vector3 Normal;
      [Sandbox.VertexLayout.Tangent] public Vector4 Tangent;
      [Sandbox.VertexLayout.TexCoord] public Vector2 TexCoord;
      [Sandbox.VertexLayout.Color] public Color32 Color;           // luz horneada (prelight en GTA)
      [Sandbox.VertexLayout.TexCoord( 4 )] public Vector4 Extra;  // streams extra para tu shader
  }
  ```

- Huesos y skinning rígido (los autos de Carbon): `builder.AddBone( "wheel_fl", pos, Rotation.Identity, "body" )` y
  `[VertexLayout.BlendIndices] Color32` + `[VertexLayout.BlendWeight] Color32`. Se dibuja con
  `SkinnedModelRenderer { CreateBoneObjects = true }` y las ruedas se mueven moviendo los `GameObject` de los huesos.
  Attachments: `builder.AddAttachment( "headlight_l", pos, rot, "body" )`.
  - Ojo: Borealis cambió el esqueleto y el skinning de los modelos armados en código (sbox-public `8345de37`,
    `a0bb1243`). Lo de arriba se verificó antes del 2026-12-03 y, después de Borealis, solo a medias (verificar).
- **Colisión en el mismo modelo**:

  ```csharp
  foreach ( var e in surfaces.Palette ) builder.AddSurface( SboxSurfaceFor( e ) );   // índice = orden de AddSurface
  builder.AddCollisionMesh( colVerts, colIdx, materialPorTriangulo );
  ```

  - `AddCollisionMesh` **choca de un solo lado**: el sentido de los triángulos importa.
  - Al convertir ejes, un cambio de mano invierte las caras. En Carbon, sin corregirlo, el suelo miraba abajo y todo
    lo atravesaba.
  - `SceneTraceResult.Triangle` no sigue el orden de `AddCollisionMesh` sino el de `PhysicsShape.Triangulate`. Para
    saber qué triángulo del juego tocó una traza, búscalo por el centro del triángulo (`CollisionSurfaces.FromTrace`).
- **Precisión:** cada sección de Carbon se arma centrada en su centro y el `GameObject` va en esa posición. El mundo
  llega a unas 515 000 pulgadas del origen. Con GTA SA (unos 6 km × 6 km, unas 236 000 pulgadas) haz lo mismo por
  bloque o por objeto.

### 3.3 Materiales y shaders propios (Borealis, Slang) (verificado)

- `Material.Create( nombre, shader )` + `SetFeature( "F_X", 1 )` + `Set( "g_tColor", tex )`.
  `Material.Create` deja texturas de cuadros en `g_tNormal` y `g_tAmbientOcclusion`: asígnalas siempre.
- **El shader viaja como fuente y se compila en el cliente** con `Shader.CompileAsync( "gtasa/world.shader", fuente )`.
  - El cliente no monta `Assets/` del mount: `FileSystem.Mounted.ReadAllText( "shaders/x.shader" )` funciona en el
    editor y falla fuera.
  - Solución: `_scripts/embed_mount_shaders.py` escribe la fuente como constante en `Code/.../ShaderSources.cs`. El
    mount intenta primero `FileSystem.Mounted` y, si no está, la constante.
  - Córrelo tras cada cambio de `.shader`. Al regenerar el `.cs` el mount hace hotload.
- **Borealis** (s&box 26.12.03): los shaders son Slang. La guía completa está en `nfsc2sbox/docs/borealis.md`; cópiala
  al proyecto nuevo. Lo esencial:
  - Escribe en **módulo autónomo**, como Facepunch en sbox-mounts (`485751a0` Source 1, `6f12309a` GoldSrc):
    `// HEADER:`, `#include "sbox/pass.slangh"`, `Mode( Forward ); Mode( Depth, S_MODE_DEPTH );`, includes
    `sbox/*.slangh` y `[shader("vertex")]`/`[shader("pixel")]`. La API vieja de iluminación sigue
    (`ComputeDirectLighting`, `Fog::Apply`, `DoPostProcessing`).
  - **Compilar es lento**: 7–9 min por shader en el editor, con el hilo principal trabado (`run_csharp` da timeout).
    Podando variantes bajó a 4 min 45 s en el editor y a 141 s en frío en el cliente. Técnicas:
    - declarar cada `StaticCombo` dentro de su función de entrada (`MainVs`/`MainPs`);
    - `StaticComboRule( Allow1( S_A, S_B ) );` en su propia línea (los `FeatureRule` no podan).
  - Ten **pocos combos desde el principio**.
  - `StaticCombo` no acepta `F_A || F_B`.
  - Nombres de parámetro con prefijo propio: `g_vWindDirection` choca con uno del motor. En Carbon se usó
    `g_*Nfsc*`; en GTA SA, por ejemplo, `g_*Gta*`.
  - Si una variante no se compiló, Borealis la compila al dibujar: cuesta un tirón, no rompe.
  - Cambiar el shader de un material ya dibujado (`Shader.CompileAsync` con el mismo nombre, o `Material.Shader =
    otro`) no llega a los `ModelRenderer` ya registrados. Hay que apagarlos y prenderlos (`Enabled = false/true`).
    Para depurar en vivo, compila con un nombre nuevo.
  - Un vértice que lee `$Globals` no tiene forma GPU-driven: se dibuja CPU-driven. Funciona, pero es más lento
    (tarea 14e en nfsc2sbox).
  - `complex.shader` ya solo existe como `complex.shader_c`. Que `Material.Create( n, "shaders/complex.shader" )` y sus
    `g_*` sigan igual tras Borealis está sin comprobar (tarea 14b de nfsc2sbox, verificar). Además, **ignora el color de
    vértice** (verificado antes de Borealis): para la luz horneada de GTA hace falta un shader propio.
- Los surfaces de Slang (`import sbox.surface.v1`, `ISurface`, `Evaluate` + hooks) son el formato nuevo, pero no dan
  acceso por luz ni reflejos a la vez. Carbon siguió en módulo autónomo. Mira el apartado de surfaces en
  `docs/borealis.md` antes de elegir.

### 3.4 Escenas (verificado)

```csharp
public sealed class TrackSceneLoader( string track, TimeOfDay time ) : SceneLoader<NfscMount>
{
    public override string Title => $"NFS Carbon: {track} ({time.Title})";
    protected override void BuildScene()
    {
        var root = new GameObject( true, track );
        root.AddComponent<TrackStreamer>();   // componentes del propio mount
        // luces, cielo, niebla, SpawnPoint…
    }
}
// en Mount(): context.Add( ResourceType.Scene, "tracks/l5ra", new TrackSceneLoader( "L5RA", Night ) );
```

- Con un `SpawnPoint` en la escena, Sandbox la usa como mapa.
- La cámara del jugador de Sandbox trae Tonemapping con auto exposición 1–3, que aclara la noche hasta parecer
  atardecer. Una escena con un **Tonemapping global** (volumen infinito, sin auto exposición) hace que Sandbox apague
  el suyo.

### 3.5 Prefabs como entidades del menú de Sandbox (verificado)

```csharp
var entity = new CarPrefabLoader( type );
context.Add( ResourceType.PrefabFile, $"entities/{name}", entity );
entity.Tags.Add( "item" );   // sin esto Sandbox no lo lista
```

Sandbox los lista en **Entities → Juegos → <Title del mount>**
(`addons/sandbox/Code/Spawner/MountedPrefabs.cs` de la instalación) y al aparecerlos hace `Clone` + `NetworkSpawn`.
El prefab se arma con `PrefabBuilder`:

```csharp
var builder = new PrefabBuilder().WithName( Path )
    .WithMetadata( "Title", "Nissan 350Z" ).WithMetadata( "Description", "..." );
using ( builder.Scope() )
{
    var root = new GameObject( true, "350z" );
    var mgo = new GameObject( root, true, "Model" );
    mgo.Components.Create<SkinnedModelRenderer>().Model = Model.Load( "mount://nfsc/cars/350z/350z.vmdl" );
    root.Components.Create<MiVehiculo>();      // componente del mount
    root.Components.Create<BaseChair>();       // asiento (tipo del motor)
}
return builder.Create();
```

El hijo con el modelo también le sirve al menú para la miniatura. Para GTA SA: vehículos (`vehicles.ide`), armas y
recogibles (pickups), peds y props, cada uno con su prefab `item`.

### 3.6 Sonidos

- **Lo que se hizo (verificado):** Carbon no registra `ResourceType.Sound`.
  - El mount decodifica (EA-XAS y EA-XA en la biblioteca) y entrega PCM.
  - El código de juego sintetiza y mezcla en `SoundStream` (`new SoundStream( 48000, 2 )`, 48 kHz).
  - El código de sonido copiado al mount compila con la lista blanca y suena en Play.
  - Respuesta a la pregunta de `LECCIONES_NFSMW.md` §10: **en el código del mount sí hay `SoundStream`**.
- **Sonido como recurso (verificar):** el mount de Doom registra
  `context.Add( ResourceType.Sound, path, new SoundLoader( s ) )` con
  `SoundFile.FromWav( Path, bytesWav, new SoundFile.LoadOptions { Loop = false } )`. También envuelve un
  `SoundEvent { Sounds = [ SoundFile.Load( ruta ) ] }` para que los componentes lo reproduzcan.
  - Para los SFX de GTA SA (bancos de `audio/SFX`, verificar formato) sirve la vía de Doom: armar un WAV en memoria.
  - Para las radios y los streams (`audio/streams`, verificar formato), `SoundStream`.
- Subtítulos: `SoundFile.Subtitles`/`SoundHandle.Subtitles` y `SubtitleTrack.FromText` (sbox-public `5a6a84bb`). Sirven
  para los diálogos (verificar).

### 3.7 Animación: AnimationSkeleton, AnimationClip, AnimationGraph (verificar todo)

**No se usó en Carbon.** Lo que sigue sale del mount GoldSrc de Facepunch (`sbox-mounts/GoldSrc/Code/Resource/Model.cs`
y `Mdl/StudioAnimationGraphs.cs`, clon del 2026-11-26), que anima los NPC de Half-Life. Es el modelo a seguir para
los peds de GTA, con skinning y animaciones IFP:

- **Esqueleto:** `new SkeletonBuilder()`, luego `AddBone( nombre, Transform bindLocal, padre )` y
  `.Create( $"{Path}/npc.skel" )`. Da un `Skeleton`.
- **Clip:** `new ClipBuilder { Skeleton = skeleton, FrameRate = fps }` con los `Transform` por hueso y cuadro. Da un
  `Clip`.
- **Grafo:** `new GraphBuilder().WithSkeleton( skeleton )` con:
  - `IdParameter( "state", nombres )`, `FloatParameter( "time_x", 0, 1 )`;
  - `StateMachine()`, `TimeControlledClip( clip, tiempo, new() { SampleRootMotion = false } )`;
  - `machine.AddTransition( a, b, builder.IdCompare( state, "x" ), new() { Duration = 0.2f } )`;
  - capas aditivas con `Layers(...)`;
  - y `builder.Create( salida, $"{modelPath}/npc_0.ag" )`, que da un `Graph`. GoldSrc cachea un grafo por combinación
    de secuencias.
- **Uso:** `renderer.Animation.Graph = graph;` y
  `renderer.Animation.Parameters.Set( "state", "walk" )` / `.TrySet( ... )`.
- **Recursos hijos:** el cargador del modelo sobrescribe `ResolveChild( name, out ResourceType type )` y devuelve
  cargadores para `npc.skel` (`ResourceType.AnimationSkeleton`) y `<secuencia>.anim` (`ResourceType.AnimationClip`).
  Así quedan como `mount://.../modelo.vmdl/npc.skel` (verificar la forma exacta de la URL). Dentro, `(ModelLoader)Parent`
  da el cargador padre.
- **Para GTA:** un esqueleto por modelo de ped (los huesos del DFF con su jerarquía de frames y skin plugin, verificar).
  - Los IFP son bibliotecas de clips por nombre de hueso (`ped.ifp`), compartidas entre peds: arma el `Clip` por
    esqueleto y cachéalo.
  - La máquina de estados no se inventa con el `GraphBuilder`: se porta la lógica de `CAnimManager`/`CTask` de
    gta-reversed y se usa el grafo solo para reproducir y mezclar.
  - Skinning de hasta 4 huesos por vértice: `BlendIndices`/`BlendWeight` como en 3.2 (verificar con Borealis).

---

## 4. El mundo

### 4.1 Streaming por secciones: `TrackStreamer` (verificado)

Archivos: `Code/World/TrackStreamer.cs`, `SectionModelLoader.cs`, `TrackData.cs`. Lo que hace:

- **Al montar solo se lee el índice** (la tabla de streaming, ~1 MB) y se registra un `.vmdl` por sección (757). Cada
  sección se arma al pedirla.
- Cargador asíncrono que reparte el trabajo:

  ```csharp
  protected override async Task<object> LoadAsync()
  {
      await GameTask.WorkerThread();     // parsear y armar vértices: fuera del hilo principal
      var built = Build( ... );
      await GameTask.MainThread();       // texturas, materiales, Mesh: en el hilo principal
      // con presupuesto: si pasa de MainThreadBudgetMs (6 ms), DelayRealtime(1) y seguir el próximo cuadro
      return Create( ... );
  }
  ```

  Sin el presupuesto, en frío había cuadros de 200–470 ms. Con él, el máximo medido fue 34 ms. Un `SemaphoreSlim`
  hace que solo una sección a la vez use el hilo principal.
- El componente sigue a un `Target` (el auto) o, sin él, a `Scene.Camera`. Calcula la zona actual y la predicha (port
  del juego, con la velocidad), apaga lo sobrante y descarga por LRU con el presupuesto de memoria del juego.
  - Al aparecer, carga en el acto la colisión de la zona para no caer al vacío.
- El mount expone `TrackStreamer` como componente que el juego (o Sandbox) agrega a su escena.

Para GTA SA (verificar los formatos):

| Carbon | GTA SA | Qué se reutiliza |
|---|---|---|
| Tabla de secciones + `VisibleSections` | IPL de texto (`data/maps/**.ipl`) + IPL binarios `*_stream*.ipl` dentro de `gta3.img`; IDE con `drawDist` | El patrón: índice al montar, armado perezoso, cargador con hilo de trabajo + presupuesto en el hilo principal, LRU |
| Sección = modelo de muchas instancias juntas | Objeto por instancia (`CStreaming` por distancia, cuadrícula de sectores) | Hay que decidir: un `ModelRenderer` por instancia (fiel al juego) o agrupar por celda (APROXIMACIÓN). Mide antes con Borealis |
| LOD = sección +40 | LOD por `lodIndex` en la IPL (objetos `LOD*`) | La idea de mostrar el LOD hasta que llega el detalle |
| Zona predicha (`GetPredictedZone`) | `CStreaming::AddModelsToRequestList` por posición y velocidad | Portar el del juego, no el de Carbon |

### 4.2 Colisión por sección y superficies (verificado)

- La colisión va en el mismo modelo que el render (`AddCollisionMesh`, 3.2), con un material de s&box por triángulo
  (`builder.AddSurface`), elegido por herencia de la superficie del juego. Eso es una APROXIMACIÓN que solo afecta los
  efectos propios de s&box.
- La superficie **del juego** de cada triángulo se guarda en una tabla propia (`CollisionSurfaces.Register( nombre,
  tabla )`). El juego la consulta desde una traza: `NfscDataBridge.CollisionSurface( SceneTraceResult )`. Probado: 881
  de 881 trazas dieron la superficie correcta.
- En GTA SA: los COL (dentro de `gta3.img`, COLL/COL2/COL3) traen esferas, cajas y malla con material de superficie
  por triángulo, y `surfinfo.dat` define cada superficie (verificar). Usa la misma receta. Las esferas y cajas,
  ¿como `AddCollisionSphere`/`AddCollisionBox` del builder? (verificar que existan).

### 4.3 Cielo, niebla, día y noche, luz horneada, emisores (verificado en Carbon)

- **Cielo propio:** shader compilado en el cliente (`CarbonSky`), con
  `Material.Create( "nfsc/sky/skydome", shader )` sobre la malla del cielo centrada en la cámara.
  - Borealis sigue con profundidad inversa y `GREATER_EQUAL`. El truco `z = w·1e-7` deja el cielo detrás de todo.
  - Si no hay cielo propio, `SkyBox2D` con `materials/skybox/skybox_day_01.vmat`. De noche, `SkyIndirectLighting`
    apagado: aplana todo.
- **Niebla:** el componente `Fog` de s&box con métrica de profundidad y la curva ajustada a la del juego.
- **Día y noche:** Carbon solo tiene noche de verdad, así que se hicieron dos escenas fijas (`l5ra.scene`,
  `l5ra_dia.scene`) con `DirectionalLight` (`LightColor`, `SkyColor`) desde los datos del juego. Las intensidades
  quedaron a ojo (APROXIMACIÓN).
  - GTA SA cambia de hora. `timecyc.dat` (24 h × climas, ambiente, sol, cielo, niebla, distancia de dibujo; verificar)
    se lee al montar y un componente interpola cada cuadro (port de `CTimeCycle`).
  - Reutilizable: el componente de cielo, el `Fog`, el Tonemapping global y el patrón "datos del juego → luces de
    s&box".
- **Luz horneada en el color de vértice:** en Carbon, textura × `pow(color, 2)·2` en el shader propio. Las luces de
  s&box se suman encima, sobre todo para los autos.
  - GTA SA tiene prelight de día y de noche en los DFF (el plugin de colores de vértice nocturnos, verificar) y mezcla
    según la hora. Lleva los dos colores en dos streams (`Color` + `TexCoord(n)`) y mezcla en el shader con un
    parámetro global.
- **Emisores:** `ParticleEffect` + `ParticleSpriteRenderer` (`WorldEmitters.cs`, port del sistema del juego). Para los
  2DFX de GTA (luces de farol con corona, partículas; verificar) sirve igual. Las coronas, como los flares de
  `LECCIONES_NFSMW.md` §5.
- **Luces de la ciudad:** un pool de `PointLight` (sombra solo en las más cercanas) y `EnvmapProbe` para reflejos.
  - Con luz horneada, las `PointLight` iluminan dos veces lo ya horneado. Decide con el usuario si van solo para
    autos y peds.
- **Zonas de GTA** (`info.zon`/`map.zon`, nombres de barrio, verificar): solo datos. Léelas en la biblioteca y
  exponlas como API (sección 5), igual que `TrackData.PathZones`.

---

## 5. Código de juego dentro del mount

### 5.1 Lista blanca y TypeLibrary (verificado)

- El mount compila con la **lista blanca** de s&box:
  - no hay `System.IO.File` con rutas reales;
  - `Array.Clone()` está prohibido;
  - `[Expose]` es interno de s&box y no se puede usar.

  Un `dotnet build` aparte (proyecto de prueba con las DLL de `bin/managed`) **no comprueba la lista blanca**: lo
  confirma el editor.
- **`TypeLibrary` solo indexa los componentes del mount.** Una clase estática del mount (`NfscData`) no aparece. Un
  `Component` sí (`TrackStreamer`, `NfscDataBridge`).
- `TypeDescription.GetMethod` no devuelve métodos estáticos: búscalos en `Methods`.

### 5.2 Exponer datos al juego: `NfscDataBridge` (verificado)

El proyecto de juego **no puede referenciar el ensamblado del mount al compilar**. Por eso:

```csharp
[Hide]
public sealed class NfscDataBridge : Component     // no hace falta ponerlo en ninguna escena
{
    public static string VltFields( string cls, string collection, string fields ) => NfscData.VltFields( cls, collection, fields );
    public static object[] SoundGin( string relative ) => Audio.NfscAudio.Gin( relative );
}
```

Desde el juego:

```csharp
var m = TypeLibrary.GetType( "Nfsc.Mount.NfscDataBridge" ).Methods.First( x => x.Name == "VltFields" && x.IsStatic );
string json = (string)m.Invoke( null, new object[] { "pvehicle", "350z", "MASS,chassis" } );
```

Solo cruzan **tipos del motor y primitivos**: `string` (JSON), `object[]`, `float[]`, `uint[]`, `SceneTraceResult`.
El juego convierte a sus propios tipos (`GinsuData.FromMount( object[] )`). La API es mínima y genérica: el juego decide
qué pide.

En GTA SA: `GtaDataBridge.Handling( "INFERNUS" )`, `.Ide( modelo )`, `.TimeCycle( hora, clima )`,
`.Surface( trace )`… todo en JSON o arreglos.

### 5.3 Autos manejables en Sandbox desde el mount (verificado en el editor por script)

- Sandbox **solo carga el mount**, no el proyecto de juego. Para que un vehículo se maneje en Sandbox, su código tiene
  que estar en el mount.
- Carbon mantiene una sola fuente en el juego (`sbox/nfsc/Code/Physics`, `Vehicles`, `Sound`, `Cameras`) y
  `python -I _scripts/sync_vehicle_mount.py` la copia a `sbox/nfsc_mount/Code/Vehicle/Generated/`:
  - cambia los namespaces (`Nfsc.Physics` → `Nfsc.Mount.Physics`…) para que los dos ensamblados convivan;
  - agrega " (mount)" al `[Title]` de los componentes;
  - escribe una cabecera "GENERADO, no editar".
- Lo que en el juego pasa por `TypeLibrary` (`GameData`, `GameSound`), en el mount tiene su versión propia que llama
  directo (`Code/Vehicle/GameData.cs`, `GameSound.cs`), y el script no la copia.
- `NfscSandboxCar` (solo APIs del motor; el mount no compila contra tipos de Sandbox):
  - en el host lee las teclas del ocupante de `BaseChair` (`Seat.GetOccupant()` → `Connection.Down( "Forward" )`…);
  - pone la cámara con **`ICameraModifier`** (`CameraOrder => 100`), que en el mount sí está disponible, a diferencia
    del addon de MW;
  - simula solo el host (`IsProxy`).
- En Sandbox de verdad, con jugadores, falta probar. Y **regresión abierta**: tras las builds de s&box 26.12.04–05
  ("Iteration 12", "Fix Scene.GetAll<Component>() returning empty", "Sync mounts"), el usuario reporta que el auto
  aparecido no se ve ni se maneja. No se investigó. Si al portar algo de aquí no anda, mira ese cambio primero.

### 5.4 Hotload (verificado)

- **El hotload conserva los campos `static readonly` viejos**: un arreglo o tabla `static readonly` sigue con los
  valores del ensamblado anterior. Usa propiedades (`static string[] Tracks => new[] { ... }`) o métodos.
- **Editar archivos dentro de una junction** (`Code/Formats` → `src/`) **no dispara la recompilación**. Toca después
  cualquier `.cs` propio del mount.
- Tras el hotload, el mount queda sin montar (`Directory.Mount` otra vez) y sus cargadores son del ensamblado viejo
  (ver 1.6).

---

## 6. Errores y trampas que costaron tiempo

| Síntoma | Causa | Solución |
|---|---|---|
| El mount no aparece tras actualizar s&box (2026-11-30) | `.sbproj` con `"Type": "addon"` | `"Type": "mount"`. Lee el log al arrancar |
| `Texture.Load`/`Model.Load` de `mount://` da "Couldn't find file", aunque el editor lo muestra | Mount perezoso o recién recompilado | `await Sandbox.Mounting.Directory.Mount( "ident" )` |
| Texturas con mips revueltas | `WithMips` espera del mip chico al grande | Reordenar (`SmallestMipFirst`) |
| DXT3 "sin alfa" al revisar | `GetBitmap` devuelve alfa 0 con DXT3 | Revisar fuera del motor (PNG desde la herramienta) |
| Suelo invisible desde arriba, todo lo atraviesa | Cambio de mano al convertir ejes; colisión de un solo lado | Invertir el orden de índices al cambiar de mano |
| Superficie equivocada en una traza | `tr.Triangle` sigue el orden de `PhysicsShape.Triangulate` | Buscar el triángulo por su centro |
| Cuadros de 200–470 ms al cargar el mundo | Texturas y materiales en el hilo principal, todo junto | `LoadAsync` + presupuesto de 6 ms por cuadro + una sección a la vez |
| Shader "no se encontró" fuera del editor | El cliente no monta `Assets/` del mount | Fuente incrustada (`embed_mount_shaders.py`) |
| Shaders rotos tras Borealis (2026-12-03): "include file not found" `common/*.hlsl` | Renderer nuevo, Slang | Módulo autónomo (`docs/borealis.md`) |
| El editor no responde 7–9 min | Compila todas las variantes del shader en el hilo principal | Podar combos; consultar `read_console` en vez de `run_csharp` mientras tanto |
| Aditivos y translúcidos salen opacos | `StaticCombo` no acepta `F_A \|\| F_B` | Un combo por modo |
| Parámetro del shader sin efecto | Nombre que choca con uno del motor (`g_vWindDirection`) | Prefijo propio |
| Cambio de shader sin efecto en lo ya dibujado | Borealis tiene los renderers residentes | `Enabled = false/true` en los `ModelRenderer` |
| Cuadros de prueba en materiales | `Material.Create` deja `g_tNormal`/`g_tAmbientOcclusion` de cuadros | Asignarlas siempre (normal plana 1×1 propia) |
| El mundo sale sin luz horneada | `complex.shader` ignora el color de vértice | Shader propio |
| La noche se ve como atardecer en Sandbox | Auto exposición de la cámara del jugador | Tonemapping global en la escena |
| Cambio en el código sin efecto | `static readonly` conservado por el hotload; cambio en la junction sin recompilar; cargadores viejos | Propiedades; tocar un `.cs` del mount; reiniciar el editor |
| El juego no encuentra la clase del mount | `TypeLibrary` no indexa clases estáticas; `GetMethod` no da estáticos | Método estático en un `Component` + buscar en `Methods` |
| Errores raros al compilar el mount | Un `obj/` de `dotnet build` quedó dentro de `Code/` | Compilar las pruebas con una copia del `.csproj` fuera de `Code/` |
| `Array.Clone()` o `[Expose]` no compilan | Lista blanca | `Array.Copy`/`new T[]`; método público normal |
| Leer al montar todos los archivos es lento | Descompresión de todo | Montar solo índices; leer por offset (`OpenRead`) y por demanda |
| Barreras de carrera y objetos "de evento" visibles | El juego los apaga según el modo | Aplicar las tablas de exclusión del juego. En GTA, horas `tobj` y objetos de misión (verificar) |
| Los aditivos no salen en `RenderToBitmap` | Limitación de esa captura | Usar `camera_screenshot` |

---

## 7. Organización que funcionó aquí y no estaba en MW

- **Biblioteca de formatos en `src/`**, en C# puro sin s&box: `src/NfscFormats/` (`net10.0`, fuentes en `Formats/`) y
  `src/NfscTool/`, una consola que usa la misma biblioteca. Solución en `src/NfscFormats.slnx`. Se compila con:

  ```
  dotnet build src/NfscTool -c Release
  ```

- **Unida al mount por una junction**, `sbox/nfsc_mount/Code/Formats` → `src/NfscFormats/Formats`, creada con
  `_scripts/link_formats.bat` (`mklink /J`). El mount compila todo lo que hay en `Code/`, junctions incluidas.
  - La junction va en `.gitignore`, porque git la sigue y duplicaría los archivos.
  - Por eso la biblioteca tiene que pasar la lista blanca: nada de `System.IO.File`, `Array.Clone()` ni `unsafe`.
  - Todo recibe `byte[]` o `Stream` y lanza `InvalidDataException` con datos malos. El mount atrapa
    `IOException or InvalidDataException or ArgumentException` y llama a `context.AddError`.
- **Un solo lector por formato**, usado por el mount, la consola y las pruebas (`_scripts/simtest`, `soundtest`,
  `camtest`, programas que corren la física, el sonido o la cámara sin editor y escriben CSV o WAV).
- **La consola valida en masa y exporta para mirar**: `track-export` (PNG de render y de colisión para ver que calzan),
  `snd-survey` (todo `SOUND/` decodifica). Se validó contra la herramienta de la comunidad bloque por bloque (76 791
  bloques iguales a `LZCompressLib.dll`). Recorrer **toda** la instalación sin errores antes de tocar el editor ahorró
  la mayoría de los viajes al editor.
- **Scripts generadores con cabecera "GENERADO, no editar"** para todo lo duplicado: `sync_vehicle_mount.py` (código
  del juego → mount) y `embed_mount_shaders.py` (`.shader` → `.cs`).
- La conversión de ejes y unidades vive en la frontera del mount: la biblioteca entrega en ejes y unidades del juego.

---

## 8. Primeros pasos para el mount de GTA SA, en orden

1. **Ver la instalación** sin modificarla: Steam o no, versión (sección 2.4). Anotar rutas y tamaños de `gta3.img`,
   `gta_int.img`, `data/`, `audio/`, `anim/` en la BITACORA.
2. **Esqueleto del mount** (sección 1): `sbox/gtasa_mount/` con `"Type": "mount"`, `Code/Assembly.cs`,
   `GtaSaMount.cs` con `Initialize` por AppID 12120 y como alternativa el anfitrión con junction. Junction
   `sbox\mounts\gtasa` → proyecto (la crea el usuario). Arrancar el editor y buscar en el log que monta.
3. **Biblioteca `src/GtaSaFormats` + consola `src/GtaSaTool`** y la junction `Code/Formats`. Primer lector: **IMG**
   (v2 de SA, verificar), que lista todo `gta3.img`, y validarlo contra una herramienta de la comunidad.
4. **TXD** → registrar las texturas de un TXD (por ejemplo, `vehicle.txd` o uno de HUD) con
   `ResourceType.Texture`. Comprobar en el editor con `run_csharp`:
   `await Sandbox.Mounting.Directory.Mount( "gtasa" ); Texture.Load( "mount://gtasa/..." )`. Probar mips y paletizados
   (3.1).
5. **DFF** de un objeto simple → `Model` con `Model.Builder` (3.2), con su TXD y materiales. Decidir el shader:
   `complex` provisional o uno propio desde ya (3.3).
6. **Conversión de ejes y unidades** en un solo archivo (metros → pulgadas; GTA ya es Z arriba, verificar la mano).
7. **COL** → colisión en el mismo modelo, con superficies (4.2). Probar trazas al suelo y una esfera física apoyada.
8. **Primer vehículo de punta a punta:** `vehicles.ide` + `handling.cfg` + `carcols.dat` → prefab `item` (3.5) con
   un componente que porte el manejo de `CAutomobile` (decisión 1:1 en `LECCIONES_NFSMW.md` §7). Aparecerlo desde
   Sandbox.
9. **Puente de datos** (`GtaDataBridge : Component`, 5.2) en cuanto el juego o Sandbox necesite datos. Si hay proyecto
   de juego, script de sincronización al mount (5.3) desde el primer componente compartido.
10. **IDE + IPL** → escena de una zona chica con streaming (4.1), luego LOD, luego `timecyc.dat` y cielo (4.3).
11. **Shader del mundo** en módulo autónomo con pocos combos, prelight de día y de noche, y la fuente incrustada para
    el cliente (3.3).
12. **Peds:** esqueleto + IFP según la receta de GoldSrc (3.7). Primero un ped quieto con una animación, después la
    lógica portada.
13. **Armas y recogibles** (`weapon.dat`, pickups de las IPL, verificar) como prefabs `item`.
14. **Prueba de humo por script** desde el paso 4 y creciendo: montar, una textura, un modelo, un vehículo, una zona,
    un ped. Tras cada update de s&box, correrla antes que nada: en estas dos semanas, tres updates rompieron el mount.
    - 2026-11-30: tipo `mount`.
    - 2026-12-03: Borealis.
    - 2026-12-04/05: autos que no aparecen.
