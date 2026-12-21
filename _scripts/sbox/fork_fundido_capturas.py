"""04a: el fundido LOD <-> detalle de San Andreas en el fork, en el CLIENTE (sbox-cli --game facepunch.sandbox, el mapa
abierto como desde la pantalla de mapas) o en el editor (--editor, con RenderWare/.sbproj).

1. medida: lleva al jugador a una zona sin cargar (Market) y durante unos segundos, cuadro a cuadro, mide cuánto tarda cada
   instancia con LOD en pasar de alfa 0-16 a 255 (en segundos del juego: Time.Now), cuántas se dibujan fundiéndose, huecos
   (WorldScanner.CountHoles), "semihuecos" (un detalle a medio fundir con su LOD apagado) y el tiempo de cuadro.
2. capturas: lleva al jugador frente al centro de LS (los LOD ya están, los detalles no) con Scene.TimeScale bajo (el fundido usa
   Time.Delta: a 0,05 dura 10,6 s en vez de 0,53) y saca capturas de cámara seguidas del cruce LOD -> detalle.
Con --sin-fundido, lo mismo con WorldStreamer.FadeModels apagado (el cambio instantáneo de antes).
Con --recorrido [--vel 30], en vez de 1 y 2: el recorrido de la 02k (Grove Street -> Downtown, 985 m) cuadro a cuadro, en tramos de
200 m: tiempo de cuadro, GPU, huecos, semihuecos e instancias fundiéndose (para comparar el costo con y sin fundido).

Salida en extracted/capturas/04a_<nombre>/; registro en _scripts/sbox/logs/fork_fundido_<nombre>.log.

Uso:  python -I _scripts/sbox/fork_fundido_capturas.py [--nombre x] [--editor] [--sin-fundido] [--escala 0.02] [--capturas 24]
                                                       [--recorrido] [--vel 30]"""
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
fundido = "--sin-fundido" not in sys.argv
recorrido = "--recorrido" in sys.argv
VEL = float(arg("--vel", "30"))
NOMBRE = arg("--nombre", ("editor" if editor else "cliente") + ("_recorrido" if recorrido else "") + ("" if fundido else "_sin_fundido"))
ESCALA = float(arg("--escala", "0.02"))
CAPTURAS = int(arg("--capturas", "24"))
OUT = os.path.join(ROOT, "extracted", "capturas", "04a_" + NOMBRE)
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"fork_fundido_{NOMBRE}.log"), "w", encoding="utf-8")

# (posición GTA en m, pitch (negativo = arriba), yaw (0 = +X este, 90 = norte))
MEDIDA = ((1000.0, -1330.0, 14.5), (-5, 90), 8.0)          # Market, mirando al norte; segundos de medida
CRUCE = ((1720.0, -1400.0, 14.5), (-12, 139))               # frente a los rascacielos del centro (1594, -1290)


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
        with open(os.path.join(OUT, nombre + ".png"), "wb") as f:
            f.write(imgs[0])
        return "ok"
    return "sin imagen: " + " ".join(c.get("text", "") for c in (res or {}).get("content", []))[:200]


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = ABRIR;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	if ( world != null ) world.FadeModels = FUNDIDO;
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
return $"abierto {ok}; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados, {world.Pending} pedidos, fundido {world.FadeModels}")} a los {sw.ElapsedMilliseconds} ms";
"""

# cuadro a cuadro durante SECS segundos reales, el jugador quieto en la zona nueva
MEDIR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var pos = new Vector3( PX, PY, PZ ) * M;
var ang = new Angles( PITCH, YAW, 0 );
var since = new Dictionary<int, float>();
var durations = new List<float>();
var frames = new List<float>();
int fadingMax = 0, holesMax = 0, holeFrames = 0, semi = 0, lodUnder = 0, samples = 0;
long fadingSum = 0;
var sw = System.Diagnostics.Stopwatch.StartNew();
while ( sw.Elapsed.TotalSeconds < SECS )
{
	if ( player != null ) { player.WorldPosition = pos; player.EyeAngles = ang; if ( player.Body.IsValid() ) player.Body.Velocity = 0; }
	await Task.Delay( 1 );
	samples++;
	frames.Add( (float)(Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000.0) );
	var sc = world.Scanner;
	fadingMax = Math.Max( fadingMax, world.Fading ); fadingSum += world.Fading;
	var (h, _) = sc.CountHoles( world.IsInstanceVisible );
	holesMax = Math.Max( holesMax, h ); if ( h > 0 ) holeFrames++;
	float t = Time.Now;
	foreach ( var i in sc.Render )
	{
		int lod = sc.Layout.Lod[i];
		if ( lod < 0 || !world.IsInstanceVisible( i ) ) continue;
		int a = sc.DrawAlpha( i );
		if ( a < 255 ) { if ( !world.IsInstanceVisible( lod ) ) semi++; else if ( sc.DrawAlpha( lod ) < 255 ) lodUnder++; }
		int ma = sc.Alphas.Get( world.Map.Definitions[i].Id );
		if ( since.TryGetValue( i, out var t0 ) ) { if ( ma >= 255 && t0 >= 0 ) { durations.Add( t - t0 ); since[i] = -1; } }
		else if ( ma <= 16 ) since[i] = t;
	}
}
frames.Sort(); durations.Sort();
float P( List<float> l, float q ) => l.Count == 0 ? float.NaN : l[Math.Min( l.Count - 1, (int)(l.Count * q) )];
return $"{samples} cuadros en {sw.Elapsed.TotalSeconds:0.0} s, fundido {world.FadeModels} | entradas medidas {durations.Count}: hasta 255 en mín {P( durations, 0 ):0.000} / mediana {P( durations, 0.5f ):0.000} / máx {durations.LastOrDefault():0.000} s del juego (SA: 16 pasos a 30 cuadros/s = 0,533) | " +
	$"fundiéndose media {fadingSum / (float)Math.Max( samples, 1 ):0} máx {fadingMax} | huecos máx {holesMax} (cuadros con hueco {holeFrames}), semihuecos {semi}, LOD no opaco bajo un detalle que se funde {lodUnder} | " +
	$"cuadro ms mediana {P( frames, 0.5f ):0.0} p95 {P( frames, 0.95f ):0.0} máx {frames.LastOrDefault():0.0} | GPU {Sandbox.Diagnostics.PerformanceStats.GpuFrametime:0.0} ms | objetos {world.Objects}, dibujados {world.Drawn}, pedidos {world.Pending}";
"""

# teletransporta y deja una tarea que sostiene al jugador mientras dura la cámara lenta; vuelve solo a TimeScale 1
LENTO = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var pos = new Vector3( PX, PY, PZ ) * M;
var ang = new Angles( PITCH, YAW, 0 );
scene.TimeScale = ESCALA;
async Task Hold()
{
	var end = RealTime.Now + SECS;
	while ( RealTime.Now < end && scene.IsValid() )
	{
		if ( player != null ) { player.WorldPosition = pos; player.EyeAngles = ang; if ( player.Body.IsValid() ) player.Body.Velocity = 0; }
		await Task.Delay( 1 );
	}
	scene.TimeScale = 1;
}
_ = Hold();
await Task.Delay( 50 );
return $"cámara lenta x{scene.TimeScale}; mundo {world.Objects} objetos, {world.Drawn} dibujados, {world.Fading} fundiéndose, {world.Pending} pedidos";
"""

# capturas de pantalla (comando screenshot, como F12) en ráfaga, con el estado del mundo en cada una
RAFAGA = r"""
var world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var sb = new System.Text.StringBuilder();
var real = System.Diagnostics.Stopwatch.StartNew();
for ( var k = 0; k < NCAPTURAS; k++ )
{
	ConsoleSystem.Run( "screenshot" );
	sb.AppendLine( $"  captura {k:00} a {real.Elapsed.TotalSeconds:0.00} s reales, t={Time.Now:0.0000} (escala {Game.ActiveScene.TimeScale}): dibujados {world.Drawn}, fundiéndose {world.Fading}, pedidos {world.Pending}" );
	await Task.Delay( PAUSA );
}
return sb.ToString();
"""

# un tramo del recorrido de la 02k, cuadro a cuadro (el jugador sobre el suelo del mundo)
TRAMO = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var from = new Vector3( 2495.33f, -1687.25f, 0 );
var to = new Vector3( 1594f, -1290f, 0 );
var dir = to - from; var len = dir.Length; dir /= len;
float d0 = D0, d1 = MathF.Min( D1, len ), speed = SPEED;
var frames = new List<float>(); var gpu = new List<float>();
int holesMax = 0, holeFrames = 0, semi = 0, fadingMax = 0, over34 = 0, samples = 0;
long fadingSum = 0;
var sw = System.Diagnostics.Stopwatch.StartNew();
var d = d0;
while ( true )
{
	d = MathF.Min( d1, d0 + speed * (float)sw.Elapsed.TotalSeconds );
	var p = from + dir * d;
	var tr = scene.Trace.Ray( new Vector3( p.x, p.y, 300f ) * M, new Vector3( p.x, p.y, -60f ) * M ).WithoutTags( "player" ).WithTag( "world" ).Run();
	if ( tr.Hit && player != null ) { player.WorldPosition = tr.HitPosition + Vector3.Up * 4; player.EyeAngles = new Angles( 0, MathF.Atan2( dir.y, dir.x ) * 180f / MathF.PI, 0 ); }
	await Task.Delay( 1 );
	samples++;
	var ft = (float)(Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000.0);
	frames.Add( ft ); if ( ft > 34f ) over34++;
	gpu.Add( (float)Sandbox.Diagnostics.PerformanceStats.GpuFrametime );
	var sc = world.Scanner;
	fadingMax = Math.Max( fadingMax, world.Fading ); fadingSum += world.Fading;
	var (h, _) = sc.CountHoles( world.IsInstanceVisible );
	holesMax = Math.Max( holesMax, h ); if ( h > 0 ) holeFrames++;
	foreach ( var i in sc.Render )
	{
		int lod = sc.Layout.Lod[i];
		if ( lod >= 0 && sc.DrawAlpha( i ) < 255 && world.IsInstanceVisible( i ) && !world.IsInstanceVisible( lod ) ) semi++;
	}
	if ( d >= d1 ) break;
}
frames.Sort(); gpu.Sort();
float P( List<float> l, float q ) => l.Count == 0 ? 0 : l[Math.Min( l.Count - 1, (int)(l.Count * q) )];
return $"{d0:0}-{d:0} m, {samples} cuadros, fundido {world.FadeModels} | cuadro ms mediana {P( frames, 0.5f ):0.0} p95 {P( frames, 0.95f ):0.0} p99 {P( frames, 0.99f ):0.0} máx {frames.LastOrDefault():0.0}, >34 ms {over34} | GPU mediana {P( gpu, 0.5f ):0.00} p95 {P( gpu, 0.95f ):0.00} | " +
	$"huecos máx {holesMax} (cuadros {holeFrames}), semihuecos {semi} | fundiéndose media {fadingSum / (float)Math.Max( samples, 1 ):0} máx {fadingMax} | objetos {world.Objects}, dibujados {world.Drawn}, escaneo {world.ScanMilliseconds:0.00} ms, aplicar {world.ApplyMilliseconds:0.00} ms";
"""

ESTADO = r"""
var world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
return $"t={Time.Now:0.000} escala {Game.ActiveScene.TimeScale} dibujados {world.Drawn} fundiéndose {world.Fading} pedidos {world.Pending}";
"""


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
    out("[carga] " + run_cs(mcp, CARGA.replace("ABRIR", abrir).replace("FUNDIDO", "true" if fundido else "false"), "carga"))
    time.sleep(3)

    if recorrido:
        largo = ((1594.0 - 2495.33) ** 2 + (-1290.0 + 1687.25) ** 2) ** 0.5
        d = 0.0
        while d < largo - 0.5:
            d1 = min(largo, d + 200.0)
            out("[tramo] " + run_cs(mcp, TRAMO.replace("D0", f"{d}f").replace("D1", f"{d1}f").replace("SPEED", f"{VEL}f"), "tramo"))
            d = d1
        raise SystemExit(0)

    (x, y, z), (p, yaw), secs = MEDIDA
    out("[medida] " + run_cs(mcp, MEDIR.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f")
                             .replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f").replace("SECS", f"{secs}"), "medir"))
    out("  camera_screenshot: " + camara(mcp, "medida_final"))

    (x, y, z), (p, yaw) = CRUCE
    lento = 0.533 / ESCALA + 6.0  # el fundido en cámara lenta más lo que tardan en cargar
    out("[cruce] " + run_cs(mcp, LENTO.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f")
                            .replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f").replace("ESCALA", f"{ESCALA}f")
                            .replace("SECS", f"{lento}f"), "lento"))
    antes = set(glob.glob(os.path.join(SHOTS, "*.png")))
    pausa = int(max(250, (lento - 2.0) / CAPTURAS * 1000))
    out(run_cs(mcp, RAFAGA.replace("PAUSA", str(pausa)).replace("NCAPTURAS", str(CAPTURAS)), "rafaga"))
    time.sleep(3)
    nuevos = sorted(set(glob.glob(os.path.join(SHOTS, "*.png"))) - antes, key=os.path.getmtime)
    for k, f in enumerate(nuevos):
        shutil.copy(f, os.path.join(OUT, f"cruce_{k:02d}.png"))
    out(f"  {len(nuevos)} capturas copiadas a {OUT}")
    out("[después] " + run_cs(mcp, ESTADO, "estado"))
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("World", "renderware", "hader", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-40:]:
        out("  " + l[:300])
finally:
    mcp.close()
