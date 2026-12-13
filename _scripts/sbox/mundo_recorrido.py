"""Recorrido de la tarea 02e (paso 2: streaming y LOD) en el editor de s&box, en Play.

Entra en Play (Sandbox es el juego padre), cambia a mount://gtasa/maps/sanandreas.scene como la pantalla de mapas, espera
a que el streamer termine el LoadScene y quede sin pedidos, y lleva al jugador de Grove Street al centro de Los Santos
(Downtown, info.zon LDT) en línea recta: cada cuadro lo pone sobre lo que haya debajo (traza contra la etiqueta world) y
la cámara del jugador lo sigue. Mide por tramo: tiempo de cuadro (CPU y GPU), llamadas de dibujo, objetos del mundo,
dibujados y LOD, pedidos, memoria del juego, huecos (WorldScanner.CountHoles) y puntos sin suelo. Captura la vista al final
de cada tramo en extracted/capturas/02e_recorrido/ (no se versiona).

Tarea 02k: --menu d pone la distancia de dibujo del menú (0,925 a 1,8; el mundo trae 1,8) y --antes apaga las reglas de la
02k (LOD que espera al objeto del detalle y retardo al apagar) para comparar. Los huecos se cuentan cada cuadro con lo que
de verdad se ve (objeto creado y renderer prendido: GtaWorldStreamer.IsInstanceVisible). --nombre cambia la carpeta de
capturas y el log.

--hasta x,y cambia el destino (desde el spawn). --sin-dinamicos crea los objetos de object.dat como
estáticos (02o, para comparar). --crear-ms x pone el presupuesto de creación de objetos (con 0.01 los
objetos se crean con atraso: así se ve el hueco LOD → detalle de antes de la 02k). --cliente lo corre en el cliente
(sbox-cli --game facepunch.sandbox, el mapa abierto con MenuUtility.OpenGameAsync como la pantalla de mapas).

Uso:  python -I _scripts/sbox/mundo_recorrido.py [--vel m/s] [--tramo m] [--menu d] [--antes] [--nombre x] [--hasta x,y] [--crear-ms x] [--cliente] [--sin-dinamicos]"""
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
menu = float(sys.argv[sys.argv.index("--menu") + 1]) if "--menu" in sys.argv else 1.8
antes = "--antes" in sys.argv
cliente = "--cliente" in sys.argv  # 02k: en el cliente (sbox-cli --game facepunch.sandbox), abierto como desde la pantalla de mapas
sin_dinamicos = "--sin-dinamicos" in sys.argv
crear_ms = float(sys.argv[sys.argv.index("--crear-ms") + 1]) if "--crear-ms" in sys.argv else 3.0
nombre = sys.argv[sys.argv.index("--nombre") + 1] if "--nombre" in sys.argv else "02e_recorrido"
if "--hasta" in sys.argv:  # otra ruta desde el spawn (02k: modelos que s&box todavía no tiene en caché)
    HASTA = tuple(float(x) for x in sys.argv[sys.argv.index("--hasta") + 1].split(","))
OUT = os.path.join(ROOT, "extracted", "capturas", nombre)
TMP = os.path.join(OUT, "_tmp")

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"mundo_recorrido_{nombre}.log"), "w", encoding="utf-8")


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
var ok = ABRIR;
var t1 = sw.ElapsedMilliseconds;
GtaSa.Mount.GtaWorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().FirstOrDefault();
	if ( world != null ) { world.MenuDrawDistance = MENUf; world.LodWaitsForObject = !ANTES; world.HideDelayFrames = ANTES ? 0 : 2; world.CreateBudgetMs = CREARf; world.DynamicObjects = DINAMICOS; }
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaTimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
return $"menú {world?.MenuDrawDistance}, LOD espera al objeto {world?.LodWaitsForObject}, retardo {world?.HideDelayFrames}; cambio de escena {ok} en {t1} ms; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados ({world.LodsDrawn} LOD), {world.ModelsLoaded} modelos ({world.MemoryMegabytes:0.0} MB), {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms";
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
int samples = 0, noGround = 0, holesMax = 0, holesSum = 0, holeFrames = 0, missingMax = 0, pendingMax = 0, drawCallsMax = 0, objectsMax = 0, backlogMax = 0, createdMax = 0, over34 = 0;
GtaSa.Mount.DffModelLoader.ResetStats();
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
	if ( ft > 34f ) over34++;
	if ( ft > 30f && spikes.Count < 8 ) spikes.Add( $"{ft:0}ms@{d:0}m(gc2={Sandbox.Diagnostics.PerformanceStats.Gen2Collections},gc0={Sandbox.Diagnostics.PerformanceStats.Gen0Collections},modelos={world.ModelsLoaded},obj={world.Objects})" );
	gpu.Add( (float)Sandbox.Diagnostics.PerformanceStats.GpuFrametime );
	scan.Add( world.ScanMilliseconds ); apply.Add( world.ApplyMilliseconds );
	pendingMax = Math.Max( pendingMax, world.Pending );
	objectsMax = Math.Max( objectsMax, world.Objects );
	var fs = Sandbox.Diagnostics.FrameStats.Current;
	drawCallsMax = Math.Max( drawCallsMax, (int)fs.DrawCalls );
	backlogMax = Math.Max( backlogMax, world.CreateBacklog );
	createdMax = Math.Max( createdMax, world.CreatedLastFrame );
	samples++;
	if ( world.Scanner != null )
	{
		var (h, m) = world.Scanner.CountHoles( world.IsInstanceVisible );
		holesMax = Math.Max( holesMax, h ); holesSum += h; missingMax = Math.Max( missingMax, m );
		if ( h > 0 ) holeFrames++;
	}
	if ( d >= d1 ) break;
}
frame.Sort(); gpu.Sort();
float P( List<float> l, float q ) => l.Count == 0 ? 0 : l[Math.Min( l.Count - 1, (int)(l.Count * q) )];
var cam = scene.Camera;
var fsEnd = Sandbox.Diagnostics.FrameStats.Current;
return $"{d0:0}-{d:0} m en {sw.Elapsed.TotalSeconds:0.0} s, {samples} cuadros | cuadro ms: mediana {P( frame, 0.5f ):0.0}, p95 {P( frame, 0.95f ):0.0}, p99 {P( frame, 0.99f ):0.0}, máx {frame.LastOrDefault():0.0}, >34 ms {over34}; GPU mediana {P( gpu, 0.5f ):0.0}, máx {gpu.LastOrDefault():0.0} | " +
	$"escaneo media {scan.Average():0.00} máx {scan.Max():0.00} ms, aplicar media {apply.Average():0.00} máx {apply.Max():0.00} ms | " +
	$"objetos {world.Objects} (máx {objectsMax}), dibujados {world.Drawn} ({world.LodsDrawn} LOD), draw calls {fsEnd.DrawCalls} (máx {drawCallsMax}), objetos render {fsEnd.ObjectsRendered}, triángulos {fsEnd.TrianglesRendered} | " +
	$"modelos {world.ModelsLoaded} ({world.MemoryMegabytes:0.0} MB), pedidos ahora {world.Pending} (máx {pendingMax}) | huecos máx {holesMax} (suma {holesSum}, cuadros con hueco {holeFrames}), creados/cuadro máx {createdMax}, esperando máx {backlogMax}, faltan<100m máx {missingMax}, sin suelo {noGround} | " +
	$"jugador en {(player?.WorldPosition / M)} m, en el suelo {player?.IsOnGround} | " +
	$"GC gen0/1/2 {Sandbox.Diagnostics.PerformanceStats.Gen0Collections - gc0.Item1}/{Sandbox.Diagnostics.PerformanceStats.Gen1Collections - gc0.Item2}/{Sandbox.Diagnostics.PerformanceStats.Gen2Collections - gc0.Item3}, " +
	$"modelo más lento {world.SlowestModel} {world.SlowestModelMilliseconds:0} ms; armados {GtaSa.Mount.DffModelLoader.BuiltCount}, hilo principal máx {GtaSa.Mount.DffModelLoader.MainThreadMsMax:0.0} ms ({GtaSa.Mount.DffModelLoader.MainThreadMsMaxModel}), >8 ms {GtaSa.Mount.DffModelLoader.MainThreadOver8Ms} | picos: {string.Join( " ", spikes )}";
"""


mcp = sm.Mcp(["--game", "facepunch.sandbox"] if cliente else ["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
try:
    if cliente:
        estaba = True  # la instancia es del script: se cierra al soltar sbox-cli
        time.sleep(20)
    else:
        st = sm.wait_compiled(mcp, log)
        out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
        estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    abrir = ('true; await MenuUtility.OpenGameAsync( "facepunch.sandbox", "mount://gtasa/maps/sanandreas.scene", new(), true, default )'
             if cliente else 'await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default )')
    carga = CARGA.replace("ABRIR", abrir).replace("MENU", f"{menu}").replace("ANTES", "true" if antes else "false").replace("CREAR", f"{crear_ms}").replace("DINAMICOS", "false" if sin_dinamicos else "true")
    out(f"[carga] menú {menu}, antes de la 02k: {antes}, {vel} m/s")
    out("[carga] " + run_cs(mcp, carga, "carga"))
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
