"""03h: transparencias y niebla del fork en el CLIENTE (sbox-cli --game facepunch.sandbox), el mapa abierto como desde la
pantalla de mapas (MenuUtility.OpenGameAsync). En cada punto saca dos imágenes de la misma vista:
  - <punto>_camara.png: camera_screenshot (render aparte de la cámara de la escena);
  - <punto>_pantalla.png: el comando `screenshot` del motor (lo que ve el jugador, como F12), copiado de sbox/screenshots.
Además vuelca los materiales con alfa cercanos (nombre, shader, si es válido) y el estado de la niebla.
Salida en extracted/capturas/03h_<nombre>/.

Uso:  python -I _scripts/sbox/fork_transparencias.py [--nombre x] [--editor] [--rt]
  --editor  en el editor abierto con RenderWare/.sbproj (Play + Game.ChangeSceneAsync), no en el cliente
  --niebla  prueba de la niebla: apaga TimeOfDay, pone una niebla roja de 5 a 60 m y un cubo con complex.shader de s&box
            delante, y captura (¿la niebla no llega a nadie o solo a renderware.shader?)
  --seguidas N  además N capturas de pantalla seguidas en grove_arboles y grove_palmeras (parpadeo; compararlas con
            _scripts/sbox/png_diff.py)
  --rt      además compila en ejecución el shader incrustado en renderware.shader_c (Shader.CompileAsync) y se lo pone a los
            materiales de edificio cercanos, para ver si cambia (prueba de la causa)"""
import base64, glob, json, os, shutil, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
FORK = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare")
SBOX = os.environ.get("FACEPUNCH_ENGINE", r"C:\Program Files (x86)\Steam\steamapps\common\sbox")
SHOTS = os.path.join(SBOX, "screenshots")


def arg(nombre, defecto):
    return sys.argv[sys.argv.index(nombre) + 1] if nombre in sys.argv else defecto


editor = "--editor" in sys.argv
rt = "--rt" in sys.argv
niebla = "--niebla" in sys.argv
SEGUIDAS = int(arg("--seguidas", "0"))
NOMBRE = arg("--nombre", "editor" if editor else "cliente")
OUT = os.path.join(ROOT, "extracted", "capturas", "03h_" + NOMBRE)
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"fork_transparencias_{NOMBRE}.log"), "w", encoding="utf-8")

# (nombre, posición GTA en m, ángulos de vista: pitch, yaw)
PUNTOS = [
    ("grove_palmeras", (2495.33, -1687.25, 14.0), (-25, 90)),
    ("grove_arboles", (2470.0, -1670.0, 16.0), (-5, 180)),
    ("grove_calle", (2420.0, -1660.0, 14.0), (-2, 0)),
    ("chiliad", (-2340.0, -1620.0, 484.0), (-8, 60)),
]


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def camara(mcp, nombre):
    res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {"width": 1280, "height": 720, "includeUi": False}})
    imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
    if imgs:
        with open(os.path.join(OUT, nombre + "_camara.png"), "wb") as f:
            f.write(imgs[0])
        return "1 imagen"
    return "sin imagen: " + " ".join(c.get("text", "") for c in (res or {}).get("content", []))[:300]


def pantalla(mcp, nombre):
    antes = set(glob.glob(os.path.join(SHOTS, "*.png")))
    r = run_cs(mcp, 'ConsoleSystem.Run( "screenshot" ); await Task.Delay( 1500 ); return "screenshot pedido";', "shot")
    for _ in range(20):
        nuevos = sorted(set(glob.glob(os.path.join(SHOTS, "*.png"))) - antes)
        if nuevos:
            time.sleep(1)
            shutil.copy(nuevos[-1], os.path.join(OUT, nombre + "_pantalla.png"))
            return f"{r}: {os.path.basename(nuevos[-1])}"
        time.sleep(0.5)
    return f"{r}: sin archivo nuevo"


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = ABRIR;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
return $"abierto {ok}; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados, {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms";
"""

IR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var pos = new Vector3( PX, PY, PZ ) * M;
if ( player != null )
{
	player.WorldPosition = pos;
	player.EyeAngles = new Angles( PITCH, YAW, 0 );
	if ( player.Body.IsValid() ) player.Body.Velocity = 0;
}
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
for ( var i = 0; i < 40; i++ )
{
	await Task.Delay( 250 );
	if ( player != null ) { player.WorldPosition = pos; player.EyeAngles = new Angles( PITCH, YAW, 0 ); }
	if ( i > 12 && world != null && world.Pending == 0 ) break;
}
await Task.Delay( 1500 );
var cam = scene.Camera;
return $"cámara {(cam == null ? "no" : $"'{cam.GameObject.Name}' en {cam.WorldPosition / M} m, ángulos {cam.WorldRotation.Angles()}")}; mundo pedidos {world?.Pending}";
"""

# materiales con alfa a menos de 80 m de la cámara, y cómo está la niebla
VOLCAR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var cam = scene.Camera;
var sb = new System.Text.StringBuilder();
var vistos = new HashSet<string>();
int renderers = 0;
foreach ( var r in scene.GetAllComponents<ModelRenderer>() )
{
	if ( !r.Model.IsValid() || r.WorldPosition.Distance( cam.WorldPosition ) > 80 * M ) continue;
	renderers++;
	foreach ( var m in r.Model.Materials )
	{
		if ( m == null || !m.Name.Contains( "_blend" ) || !vistos.Add( m.Name ) ) continue;
		if ( vistos.Count > 14 ) continue;
		var sh = m.Shader;
		sb.AppendLine( $"  {r.GameObject.Name}: {m.Name} | shader {(sh == null ? "null" : $"{sh.ResourcePath} válido {sh.IsValid()}")}" );
	}
}
var fog = scene.GetAllComponents<Fog>().Where( f => f.Enabled ).ToList();
foreach ( var f in fog )
	sb.AppendLine( $"  niebla '{f.GameObject.Name}': color {f.Color}, rango {f.DistanceRange / M} m, modo {f.Mode}, activa {f.Active}" );
sb.AppendLine( $"  cámara '{cam.GameObject.Name}' fondo {cam.BackgroundColor} zfar {cam.ZFar / M} m; renderers cerca {renderers}; materiales _blend {vistos.Count}" );
return sb.ToString();
"""

# compila la fuente incrustada en renderware.shader_c con otro nombre y se la pone a los materiales de edificio cercanos
RT = r"""
const float M = 39.3701f;
var src = @"SRC";
var sw = System.Diagnostics.Stopwatch.StartNew();
var shader = await Shader.CompileAsync( "gtasa_rt/renderware_rt.shader", src, default );
var t = sw.ElapsedMilliseconds;
var scene = Game.ActiveScene;
var cam = scene.Camera;
int n = 0;
foreach ( var r in scene.GetAllComponents<ModelRenderer>() )
{
	if ( !r.Model.IsValid() || r.WorldPosition.Distance( cam.WorldPosition ) > 300 * M ) continue;
	bool cambia = false;
	foreach ( var m in r.Model.Materials )
		if ( m != null && m.Name.Contains( "_gta_" ) && m.Shader != shader ) { m.Shader = shader; n++; cambia = true; }
	if ( cambia ) { r.Enabled = false; r.Enabled = true; }
}
await Task.Delay( 3000 );
return $"compilado en {t} ms, válido {shader.IsValid()}; {n} materiales cambiados";
"""

NIEBLA = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
foreach ( var t in scene.GetAllComponents<Renderware.TimeOfDay>().ToList() ) t.Enabled = false;
await Task.Delay( 200 );
var cam = scene.Camera;
var fwd = cam.WorldRotation.Forward.WithZ( 0 ).Normal;
foreach ( var d in new[] { 4f, 12f, 30f } )
{
	var box = new GameObject( true, $"03h: cubo a {d} m" );
	box.WorldPosition = cam.WorldPosition + fwd * d * M + cam.WorldRotation.Right * ( d - 12 ) * 0.3f * M;
	box.WorldScale = d / 6f;
	box.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
}
var go = new GameObject( true, "03h: niebla roja" );
var fog = go.AddComponent<Fog>();
fog.FogEnabled = true; fog.DistanceEnabled = true; fog.HeightEnabled = false; fog.Mode = Sandbox.Rendering.FogMode.Distance;
fog.DistanceMetric = Sandbox.Rendering.FogDistanceMetric.ViewDepth; fog.FalloffExponent = 1f; fog.MaximumOpacity = 1f;
fog.ColorSource = FogColorSource.Constant; fog.SkyAffect = 0f; fog.SunLightingEnabled = false;
fog.Color = Color.Red; fog.DistanceRange = new Vector2( 2, 40 ) * M;
MODO
await Task.Delay( 2000 );
var owners = scene.GetAllComponents<Fog>().Select( f => $"{f.GameObject.Name} (activa {f.Active}, padre {f.GameObject.Parent?.Name})" );
return $"modo MODO_NOMBRE; nieblas: {string.Join( ", ", owners )}; cámara '{cam.GameObject.Name}' postproceso {cam.EnablePostProcessing}; volúmenes {scene.GetAllComponents<PostProcessVolume>().Count()}";
"""

MODOS = {
    "global": "",
    "global_fogenabled": "int nm = 0; foreach ( var r in scene.GetAllComponents<ModelRenderer>() ) { if ( !r.Model.IsValid() ) continue; bool c = false; "
                         "foreach ( var m in r.Model.Materials ) if ( m != null && m.Name.Contains( \"_gta_\" ) ) { m.Set( \"g_bFogEnabled\", true ); c = true; nm++; } "
                         "if ( c ) { r.Enabled = false; r.Enabled = true; } }",
}


mcp = sm.Mcp(["--project", os.path.join(FORK, ".sbproj")] if editor else ["--game", "facepunch.sandbox"], log)
try:
    if editor:
        st = sm.wait_compiled(mcp, log)
        out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "IsPlaying")}))
        if not st.get("IsPlaying"):
            out(mcp.tool("play_start"))
            time.sleep(20)
        abrir = 'true; await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default )'
    else:
        time.sleep(25)
        abrir = 'true; await MenuUtility.OpenGameAsync( "facepunch.sandbox", "mount://gtasa/maps/sanandreas.scene", new(), true, default )'
    out("[carga] " + run_cs(mcp, CARGA.replace("ABRIR", abrir), "carga"))
    time.sleep(5)
    if niebla:
        nombre, (x, y, z), (p, yaw) = PUNTOS[1]
        out(f"[{nombre}] " + run_cs(mcp, IR.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f").replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f"), "ir"))
        for modo, codigo in MODOS.items():
            out("[niebla] " + run_cs(mcp, NIEBLA.replace("MODO_NOMBRE", modo).replace("MODO", codigo), "niebla"))
            out(f"  pantalla: {pantalla(mcp, 'niebla_' + modo)}")
            out(run_cs(mcp, 'foreach ( var g in Game.ActiveScene.Children.Where( c => c.Name.StartsWith( "03h" ) ).ToList() ) g.Destroy(); '
                       'foreach ( var f in Game.ActiveScene.GetAllComponents<Fog>().Where( f => f.GameObject.Name.StartsWith( "03h" ) ).ToList() ) f.GameObject.Destroy(); '
                       'await Task.Delay( 500 ); return "limpio";', "limpiar"))
    for fase in ([] if niebla else ["", "_rt"] if rt else [""]):
        if fase:
            src = os.path.join(TMP, "renderware_rt.slang")
            d = open(os.path.join(FORK, "Assets", "shaders", "renderware.shader_c"), "rb").read()
            i = d.find(b"// renderware:")
            open(src, "w", encoding="utf-8").write(d[i:d.find(b"\x00", i)].decode("utf-8"))
            texto = open(src, encoding="utf-8").read().replace('"', '""')
            out("[rt] " + run_cs(mcp, RT.replace("SRC", texto), "rt"))
        for nombre, (x, y, z), (p, yaw) in PUNTOS:
            code = (IR.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f")
                    .replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f"))
            out(f"[{nombre}{fase}] " + run_cs(mcp, code, "ir"))
            out(f"  cámara: {camara(mcp, nombre + fase)} imagen(es)")
            out(f"  pantalla: {pantalla(mcp, nombre + fase)}")
            if nombre.startswith("grove"):
                out(run_cs(mcp, VOLCAR, "volcar"))
            if SEGUIDAS and nombre in ("grove_arboles", "grove_palmeras"):
                for k in range(SEGUIDAS):
                    out(f"  seguida {k}: {pantalla(mcp, f'{nombre}{fase}_seguida{k}')}")
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("renderware", "hader", "Exception", "rror", "Warn"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l[:300])
finally:
    mcp.close()
