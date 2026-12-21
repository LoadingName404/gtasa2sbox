"""Tareas 03b/03d: el mismo recorrido de la 02e/02k (Grove Street -> Downtown, 985 m) con el mundo del fork (rama renderware
de Facepunch/sbox-mounts), para compararlo con nuestro streamer. Sirve para los dos mundos del fork: el horneado de su
WorldLoader (el mapa entero de una vez, agrupado por celdas; 03b) y el streaming de la 03d (Renderware.WorldStreamer). Si la
escena tiene un WorldStreamer, espera a que termine LoadScene y a que no queden pedidos, y por cuadro mide además huecos
(WorldScanner.CountHoles con IsInstanceVisible), dibujados y LOD, objetos, pedidos, memoria del juego y tiempos del streamer.

Se conecta al editor que tenga abierto RenderWare/.sbproj del clon del fork (C:/Users/wilia/proyectos/sbox-mounts), entra en
Play (Sandbox es el juego padre), cambia a mount://gtasa/maps/sanandreas.scene y mide: tiempo de carga de la escena, memoria
del proceso y de .NET antes y después, objetos y renderers de la escena; y por tramo, tiempo de cuadro (CPU y GPU), llamadas
de dibujo, objetos dibujados y triángulos. Capturas en extracted/capturas/03b_fork/ (no se versiona).

Uso:  python -I _scripts/sbox/fork_recorrido.py [--vel m/s] [--tramo m] [--menu 1.8] [--nombre 03d_fork]
                                                [--escena mount://gtasa/maps/sanandreas.scene] [--sin-fundido]
04a: --sin-fundido apaga el fundido del juego (WorldStreamer.FadeModels, el cambio instantáneo de antes) para comparar el costo;
por tramo se informa cuántas instancias se dibujan con alfa < 255 (media y máximo).
04f: --hora H fija la hora (TimeOfDay.Hour, reloj congelado) para medir de día y de noche; --sin-04f apaga lo de la 04f
(luz de entidades por la colisión, luces puntuales de las farolas y luces dinámicas sobre el mapa) para comparar el costo; --sombras prende las sombras del sol (TimeOfDay.SunShadows, apagadas por defecto)."""
import base64
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
PROJ = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare", ".sbproj")
NOMBRE = sys.argv[sys.argv.index("--nombre") + 1] if "--nombre" in sys.argv else "03b_fork"
OUT = os.path.join(ROOT, "extracted", "capturas", NOMBRE)
TMP = os.path.join(OUT, "_tmp")
DESDE = (2495.33, -1687.25)   # spawn de Grove Street de nuestro mount (enex CARLS), el de mundo_recorrido.py
HASTA = (1594.0, -1290.0)     # Downtown Los Santos

vel = float(sys.argv[sys.argv.index("--vel") + 1]) if "--vel" in sys.argv else 7.0
tramo = float(sys.argv[sys.argv.index("--tramo") + 1]) if "--tramo" in sys.argv else 200.0
menu = float(sys.argv[sys.argv.index("--menu") + 1]) if "--menu" in sys.argv else 1.8
escena = sys.argv[sys.argv.index("--escena") + 1] if "--escena" in sys.argv else "mount://gtasa/maps/sanandreas.scene"
fundido = "--sin-fundido" not in sys.argv
hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else -1
con04f = "--sin-04f" not in sys.argv
sombras = "--sombras" in sys.argv

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_recorrido.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


MEMORIA = r"""
var p = System.Diagnostics.Process.GetCurrentProcess();
p.Refresh();
return $"proceso: working set {p.WorkingSet64 / 1048576} MB, privada {p.PrivateMemorySize64 / 1048576} MB; .NET {System.GC.GetTotalMemory( false ) / 1048576} MB";
"""

CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
System.GC.Collect();
var p = System.Diagnostics.Process.GetCurrentProcess();
p.Refresh();
long ws0 = p.WorkingSet64, pr0 = p.PrivateMemorySize64, gc0 = System.GC.GetTotalMemory( true );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = await Game.ChangeSceneAsync( "ESCENA", default );
var t1 = sw.ElapsedMilliseconds;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	foreach ( var tod in Game.ActiveScene.GetAllComponents<Renderware.TimeOfDay>() )
	{
		if ( HORA >= 0 ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; }
		tod.LightFromCollision = CON04F; tod.DynamicLightsOnMap = CON04F; tod.SunShadows = SOMBRAS;
	}
	foreach ( var cor in Game.ActiveScene.GetAllComponents<Renderware.Coronas>() ) cor.PointLights = CON04F;
	if ( world == null && i >= 6 ) break; // mundo horneado: ya está todo
	if ( world != null ) { world.MenuDrawDistance = MENUf; world.FadeModels = FUNDIDO; }
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var t2 = sw.ElapsedMilliseconds;
System.GC.Collect();
p.Refresh();
var scene = Game.ActiveScene;
var all = scene.GetAllObjects( true ).ToList();
var renderers = scene.GetAllComponents<ModelRenderer>().ToList();
int cells = all.Count( o => o.Name.StartsWith( "cell " ) );
int props = scene.Children.FirstOrDefault( c => c.Name == "props" )?.Children.Count ?? -1;
int lights = scene.GetAllComponents<PointLight>().Count();
int colliders = scene.GetAllComponents<ModelCollider>().Count();
long tris = 0;
foreach ( var r in renderers ) { try { tris += r.Model?.GetIndexCount( 0 ) / 3 ?? 0; } catch { } }
return $"escena {ok} en {t1} ms" + (world == null ? " (sin WorldStreamer)" : $", streamer quieto a los {t2} ms: {world.Objects} objetos, {world.Drawn} dibujados ({world.LodsDrawn} LOD), {world.ModelsLoaded} modelos ({world.MemoryMegabytes:0.0} MB), menú {world.MenuDrawDistance}, fundido {world.FadeModels}") + $" | hora HORA, 04f CON04F, sombras SOMBRAS | memoria: working set {ws0 / 1048576} -> {p.WorkingSet64 / 1048576} MB, privada {pr0 / 1048576} -> {p.PrivateMemorySize64 / 1048576} MB, .NET {gc0 / 1048576} -> {System.GC.GetTotalMemory( true ) / 1048576} MB | " +
	$"{all.Count} GameObjects, {renderers.Count} ModelRenderer ({cells} celdas, {props} props), {colliders} ModelCollider, {lights} PointLight";
"""

# 04f: hora y opciones de luz, otra vez tras la carga (los componentes pueden aparecer después de LoadScene)
CONFIG = r"""
var scene = Game.ActiveScene;
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
var cor = scene.GetAllComponents<Renderware.Coronas>().FirstOrDefault();
if ( tod == null ) return "sin TimeOfDay";
if ( HORA >= 0 ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; }
tod.LightFromCollision = CON04F; tod.DynamicLightsOnMap = CON04F; tod.SunShadows = SOMBRAS;
if ( cor != null ) cor.PointLights = CON04F;
await Task.Delay( 3000 );
return $"hora {tod.Hour}:{tod.Minute:00} (congelada {tod.FreezeTime}), luz de colisión {tod.LightFromCollision}, luces dinámicas en el mapa {tod.DynamicLightsOnMap}, sombras del sol {tod.SunShadows}, multiplicador {tod.EntityLighting:0.###}; coronas: luces puntuales {cor?.PointLights} ({cor?.PointLightsOn} prendidas), {cor?.LightsOn} 2dfx, {cor?.Milliseconds:0.00} ms";
"""

TRAMO = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var from = new Vector3( FX, FY, 0 );
var to = new Vector3( TX, TY, 0 );
var dir = to - from;
var len = dir.Length;
dir /= len;
float d0 = D0, d1 = MathF.Min( D1, len ), speed = SPEED;
var frame = new List<float>(); var gpu = new List<float>();
int samples = 0, noGround = 0, drawCallsMax = 0, over34 = 0;
int holesMax = 0, holesSum = 0, holeFrames = 0, missingMax = 0, pendingMax = 0, objectsMax = 0, backlogMax = 0, createdMax = 0;
var scan = new List<float>(); var apply = new List<float>();
int fadingMax = 0; long fadingSum = 0;
long objsMax = 0, trisMax = 0;
var gc0 = (Sandbox.Diagnostics.PerformanceStats.Gen0Collections, Sandbox.Diagnostics.PerformanceStats.Gen1Collections, Sandbox.Diagnostics.PerformanceStats.Gen2Collections);
var spikes = new List<string>();
var sw = System.Diagnostics.Stopwatch.StartNew();
var d = d0;
while ( true )
{
	d = MathF.Min( d1, d0 + speed * (float)sw.Elapsed.TotalSeconds );
	var p = from + dir * d;
	var tq = scene.Trace.Ray( new Vector3( p.x, p.y, 300f ) * M, new Vector3( p.x, p.y, -60f ) * M ).WithoutTags( "player" );
	var tr = (world != null ? tq.WithTag( "world" ) : tq).Run();
	if ( tr.Hit && player != null ) player.WorldPosition = tr.HitPosition + Vector3.Up * 4;
	else if ( !tr.Hit ) noGround++;
	await Task.Delay( 1 );
	var ft = (float)(Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000.0);
	frame.Add( ft );
	if ( ft > 34f ) over34++;
	if ( ft > 30f && spikes.Count < 8 ) spikes.Add( $"{ft:0}ms@{d:0}m(gc0={Sandbox.Diagnostics.PerformanceStats.Gen0Collections},gc2={Sandbox.Diagnostics.PerformanceStats.Gen2Collections})" );
	gpu.Add( (float)Sandbox.Diagnostics.PerformanceStats.GpuFrametime );
	var fs = Sandbox.Diagnostics.FrameStats.Current;
	drawCallsMax = Math.Max( drawCallsMax, (int)fs.DrawCalls );
	objsMax = Math.Max( objsMax, (long)fs.ObjectsRendered );
	trisMax = Math.Max( trisMax, (long)fs.TrianglesRendered );
	samples++;
	if ( world != null )
	{
		scan.Add( world.ScanMilliseconds ); apply.Add( world.ApplyMilliseconds );
		pendingMax = Math.Max( pendingMax, world.Pending );
		objectsMax = Math.Max( objectsMax, world.Objects );
		backlogMax = Math.Max( backlogMax, world.CreateBacklog );
		createdMax = Math.Max( createdMax, world.CreatedLastFrame );
		fadingMax = Math.Max( fadingMax, world.Fading ); fadingSum += world.Fading;
		if ( world.Scanner != null )
		{
			var (h, m) = world.Scanner.CountHoles( world.IsInstanceVisible );
			holesMax = Math.Max( holesMax, h ); holesSum += h; missingMax = Math.Max( missingMax, m );
			if ( h > 0 ) holeFrames++;
		}
	}
	if ( d >= d1 ) break;
}
frame.Sort(); gpu.Sort();
float P( List<float> l, float q ) => l.Count == 0 ? 0 : l[Math.Min( l.Count - 1, (int)(l.Count * q) )];
var fsEnd = Sandbox.Diagnostics.FrameStats.Current;
var streamer = world == null ? "" : $"streamer: escaneo media {scan.Average():0.00} máx {scan.Max():0.00} ms, aplicar media {apply.Average():0.00} máx {apply.Max():0.00} ms, " +
	$"objetos {world.Objects} (máx {objectsMax}), dibujados {world.Drawn} ({world.LodsDrawn} LOD), modelos {world.ModelsLoaded} ({world.MemoryMegabytes:0.0} MB), pedidos ahora {world.Pending} (máx {pendingMax}), " +
	$"huecos máx {holesMax} (suma {holesSum}, cuadros con hueco {holeFrames}), faltan<100m máx {missingMax}, creados/cuadro máx {createdMax}, esperando máx {backlogMax}, fundiéndose media {fadingSum / (float)Math.Max( samples, 1 ):0} máx {fadingMax}, modelo más lento {world.SlowestModel} {world.SlowestModelMilliseconds:0} ms | ";
return streamer + $"{d0:0}-{d:0} m en {sw.Elapsed.TotalSeconds:0.0} s, {samples} cuadros | cuadro ms: mediana {P( frame, 0.5f ):0.0}, p95 {P( frame, 0.95f ):0.0}, p99 {P( frame, 0.99f ):0.0}, máx {frame.LastOrDefault():0.0}, >34 ms {over34}; GPU mediana {P( gpu, 0.5f ):0.0}, p95 {P( gpu, 0.95f ):0.0}, máx {gpu.LastOrDefault():0.0} | " +
	$"draw calls {fsEnd.DrawCalls} (máx {drawCallsMax}), objetos render {fsEnd.ObjectsRendered} (máx {objsMax}), triángulos {fsEnd.TrianglesRendered} (máx {trisMax}) | sin suelo {noGround} | " +
	$"jugador en {(player?.WorldPosition / M)} m | GC gen0/1/2 {Sandbox.Diagnostics.PerformanceStats.Gen0Collections - gc0.Item1}/{Sandbox.Diagnostics.PerformanceStats.Gen1Collections - gc0.Item2}/{Sandbox.Diagnostics.PerformanceStats.Gen2Collections - gc0.Item3} | picos: {string.Join( " ", spikes )}";
"""


mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    out("[antes de Play] " + run_cs(mcp, MEMORIA, "memoria"))
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    out("[Play, antes de cargar] " + run_cs(mcp, MEMORIA, "memoria"))
    out("[carga] " + run_cs(mcp, CARGA.replace("ESCENA", escena).replace("MENU", f"{menu}").replace("FUNDIDO", "true" if fundido else "false").replace("HORA", str(hora)).replace("CON04F", "true" if con04f else "false").replace("SOMBRAS", "true" if sombras else "false"), "carga"))
    out("[luz] " + run_cs(mcp, CONFIG.replace("HORA", str(hora)).replace("CON04F", "true" if con04f else "false").replace("SOMBRAS", "true" if sombras else "false"), "config"))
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
    out("[al final] " + run_cs(mcp, MEMORIA, "memoria"))
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(x in l for x in ("World", "LOD", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-30:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
