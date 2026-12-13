"""Recorrido de la tarea 02e (paso 2: streaming y LOD) en el editor de s&box, en Play.

Entra en Play (Sandbox es el juego padre), cambia a mount://gtasa/maps/sanandreas.scene como la pantalla de mapas, espera
a que el streamer termine el LoadScene y quede sin pedidos, y lleva al jugador de Grove Street al centro de Los Santos
(Downtown, info.zon LDT) en línea recta: cada cuadro lo pone sobre lo que haya debajo (traza contra la etiqueta world) y
la cámara del jugador lo sigue. Mide por tramo: tiempo de cuadro (CPU y GPU), llamadas de dibujo, objetos del mundo,
dibujados y LOD, pedidos, memoria del juego, huecos (WorldScanner.CountHoles) y puntos sin suelo. Captura la vista al final
de cada tramo en extracted/capturas/02e_recorrido/ (no se versiona).

Uso:  python -I _scripts/sbox/mundo_recorrido.py [--vel m/s] [--tramo m]"""
import base64
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
PROJ = os.path.join(ROOT, "sbox", "sbox_project_base")
OUT = os.path.join(ROOT, "extracted", "capturas", "02e_recorrido")
TMP = os.path.join(OUT, "_tmp")
DESDE = (2495.33, -1687.25)   # spawn de Grove Street (enex CARLS)
HASTA = (1594.0, -1290.0)     # Downtown Los Santos (info.zon LDT4/LDT5); el mismo que GtaSaTool world-stream

vel = float(sys.argv[sys.argv.index("--vel") + 1]) if "--vel" in sys.argv else 7.0
tramo = float(sys.argv[sys.argv.index("--tramo") + 1]) if "--tramo" in sys.argv else 200.0

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "mundo_recorrido.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
var t1 = sw.ElapsedMilliseconds;
GtaSa.Mount.GtaWorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaTimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
return $"cambio de escena {ok} en {t1} ms; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados ({world.LodsDrawn} LOD), {world.ModelsLoaded} modelos ({world.MemoryMegabytes:0.0} MB), {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms";
"""

TRAMO = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var world = scene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().First();
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var from = new Vector3( FX, FY, 0 );
var to = new Vector3( TX, TY, 0 );
var dir = to - from;
var len = dir.Length;
dir /= len;
float d0 = D0, d1 = MathF.Min( D1, len ), speed = SPEED;
var frame = new List<float>(); var gpu = new List<float>(); var scan = new List<float>(); var apply = new List<float>();
int samples = 0, noGround = 0, holesMax = 0, holesSum = 0, missingMax = 0, pendingMax = 0, drawCallsMax = 0, objectsMax = 0;
var gc0 = (Sandbox.Diagnostics.PerformanceStats.Gen0Collections, Sandbox.Diagnostics.PerformanceStats.Gen1Collections, Sandbox.Diagnostics.PerformanceStats.Gen2Collections);
var spikes = new List<string>();
var sw = System.Diagnostics.Stopwatch.StartNew();
var d = d0;
while ( true )
{
	d = MathF.Min( d1, d0 + speed * (float)sw.Elapsed.TotalSeconds );
	var p = from + dir * d;
	var tr = scene.Trace.Ray( new Vector3( p.x, p.y, 300f ) * M, new Vector3( p.x, p.y, -60f ) * M ).WithTag( "world" ).Run();
	if ( tr.Hit && player != null ) player.WorldPosition = tr.HitPosition + Vector3.Up * 4;
	else if ( !tr.Hit ) noGround++;
	await Task.Delay( 1 );
	var ft = (float)(Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000.0);
	frame.Add( ft );
	if ( ft > 30f && spikes.Count < 8 ) spikes.Add( $"{ft:0}ms@{d:0}m(gc2={Sandbox.Diagnostics.PerformanceStats.Gen2Collections},gc0={Sandbox.Diagnostics.PerformanceStats.Gen0Collections},modelos={world.ModelsLoaded},obj={world.Objects})" );
	gpu.Add( (float)Sandbox.Diagnostics.PerformanceStats.GpuFrametime );
	scan.Add( world.ScanMilliseconds ); apply.Add( world.ApplyMilliseconds );
	pendingMax = Math.Max( pendingMax, world.Pending );
	objectsMax = Math.Max( objectsMax, world.Objects );
	var fs = Sandbox.Diagnostics.FrameStats.Current;
	drawCallsMax = Math.Max( drawCallsMax, (int)fs.DrawCalls );
	if ( ++samples % 10 == 0 && world.Scanner != null )
	{
		var (h, m) = world.Scanner.CountHoles();
		holesMax = Math.Max( holesMax, h ); holesSum += h; missingMax = Math.Max( missingMax, m );
	}
	if ( d >= d1 ) break;
}
frame.Sort(); gpu.Sort();
float P( List<float> l, float q ) => l.Count == 0 ? 0 : l[Math.Min( l.Count - 1, (int)(l.Count * q) )];
var cam = scene.Camera;
var fsEnd = Sandbox.Diagnostics.FrameStats.Current;
return $"{d0:0}-{d:0} m en {sw.Elapsed.TotalSeconds:0.0} s, {samples} cuadros | cuadro ms: mediana {P( frame, 0.5f ):0.0}, p95 {P( frame, 0.95f ):0.0}, máx {frame.LastOrDefault():0.0}; GPU mediana {P( gpu, 0.5f ):0.0}, máx {gpu.LastOrDefault():0.0} | " +
	$"escaneo media {scan.Average():0.00} máx {scan.Max():0.00} ms, aplicar media {apply.Average():0.00} máx {apply.Max():0.00} ms | " +
	$"objetos {world.Objects} (máx {objectsMax}), dibujados {world.Drawn} ({world.LodsDrawn} LOD), draw calls {fsEnd.DrawCalls} (máx {drawCallsMax}), objetos render {fsEnd.ObjectsRendered}, triángulos {fsEnd.TrianglesRendered} | " +
	$"modelos {world.ModelsLoaded} ({world.MemoryMegabytes:0.0} MB), pedidos ahora {world.Pending} (máx {pendingMax}) | huecos máx {holesMax} (suma {holesSum}), faltan<100m máx {missingMax}, sin suelo {noGround} | " +
	$"jugador en {(player?.WorldPosition / M)} m, en el suelo {player?.IsOnGround} | " +
	$"GC gen0/1/2 {Sandbox.Diagnostics.PerformanceStats.Gen0Collections - gc0.Item1}/{Sandbox.Diagnostics.PerformanceStats.Gen1Collections - gc0.Item2}/{Sandbox.Diagnostics.PerformanceStats.Gen2Collections - gc0.Item3}, " +
	$"modelo más lento {world.SlowestModel} {world.SlowestModelMilliseconds:0} ms | picos: {string.Join( " ", spikes )}";
"""


mcp = sm.Mcp(["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    out("[carga] " + run_cs(mcp, CARGA, "carga"))
    largo = ((HASTA[0] - DESDE[0]) ** 2 + (HASTA[1] - DESDE[1]) ** 2) ** 0.5
    d = 0.0
    k = 0
    while d < largo - 0.5:
        d1 = min(largo, d + tramo)
        code = (TRAMO.replace("FX", f"{DESDE[0]}f").replace("FY", f"{DESDE[1]}f").replace("TX", f"{HASTA[0]}f")
                .replace("TY", f"{HASTA[1]}f").replace("D0", f"{d}f").replace("D1", f"{d1}f").replace("SPEED", f"{vel}f"))
        out(f"[tramo {k}] " + run_cs(mcp, code, "tramo"))
        try:
            res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {}})
            imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
            if imgs:
                with open(os.path.join(OUT, f"{int(vel)}ms_{k:02d}_{int(d1)}m.png"), "wb") as f:
                    f.write(imgs[0])
        except Exception as e:  # noqa: BLE001
            out(f"  captura: ERROR {e}")
        d = d1
        k += 1
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(x in l for x in ("gtasa", "GtaSa", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-40:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
