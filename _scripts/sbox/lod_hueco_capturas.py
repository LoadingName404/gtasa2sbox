"""Tarea 02k: capturas del cruce LOD -> detalle antes y después de la regla "un LOD sigue prendido hasta que existe el objeto
de su detalle" (GtaWorldStreamer.LodWaitsForObject), en el editor de s&box, en Play.

Para ver el hueco sin depender de que un modelo tarde en cargar, la creación de objetos se congela durante el recorrido
(CreateBudgetMs = 0): es el caso extremo de lo que pasa cuando se juntan muchos objetos por crear (el modelo está cargado y
su objeto todavía no existe). Recorre Grove Street -> Downtown a 30 m/s y cuenta cada cuadro los huecos que de verdad se ven
(WorldScanner.CountHoles con GtaWorldStreamer.IsInstanceVisible).

1. "antes" (LodWaitsForObject = false, HideDelayFrames = 0): en el primer cuadro con 15 huecos o más se detiene, sube la
   cámara 30 m (sigue "cerca del suelo" para el streaming), mira al hueco más grande a menos de 300 m y captura; después
   deja crear y vuelve a capturar.
2. "después" (las reglas de la 02k): vuelve a cargar la escena, recorre hasta el mismo punto, congela igual, apunta al mismo
   detalle y captura.

Capturas en extracted/capturas/02k_hueco/ (no se versiona). Uso:  python -I _scripts/sbox/lod_hueco_capturas.py"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "02k_hueco")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "lod_hueco_capturas.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def captura(mcp, nombre):
    res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {}})
    imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
    if imgs:
        with open(os.path.join(OUT, nombre + ".png"), "wb") as f:
            f.write(imgs[0])
        out(f"  captura {nombre}.png")


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
GtaSa.Mount.GtaWorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().FirstOrDefault();
	if ( world != null ) { world.LodWaitsForObject = !ANTES; world.HideDelayFrames = ANTES ? 0 : 2; }
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaTimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
return $"escena {ok}; LOD espera al objeto {world.LodWaitsForObject}, retardo {world.HideDelayFrames}, menú {world.MenuDrawDistance}";
"""

# Recorre hasta el primer hueco (STOPD < 0) o hasta STOPD metros; congela la creación y apunta al detalle TARGET (o al
# primer hueco).
RECORRE = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var world = scene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().First();
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var from = new Vector3( 2495.33f, -1687.25f, 0 );
var to = new Vector3( 1594f, -1290f, 0 );
var dir = ( to - from ).Normal;
float stopD = STOPDf, speed = 30f;
int target = TARGET;
world.CreateBudgetMs = 0f;
var holesList = new List<int>();
int frames = 0, holeFrames = 0, holesSum = 0;
var sw = System.Diagnostics.Stopwatch.StartNew();
float d = 0;
while ( true )
{
	d = speed * (float)sw.Elapsed.TotalSeconds;
	if ( stopD >= 0 && d >= stopD ) d = stopD;
	var p = from + dir * d;
	var tr = scene.Trace.Ray( new Vector3( p.x, p.y, 300f ) * M, new Vector3( p.x, p.y, -60f ) * M ).WithTag( "world" ).Run();
	if ( tr.Hit && player != null ) player.WorldPosition = tr.HitPosition + Vector3.Up * 4;
	await Task.Delay( 1 );
	frames++;
	holesList.Clear();
	var (h, _) = world.Scanner.CountHoles( world.IsInstanceVisible, holesList );
	if ( h > 0 ) { holeFrames++; holesSum += h; }
	if ( stopD < 0 && h >= 15 && player != null )
	{
		// El hueco más grande (radio del COL) a menos de 300 m: se lo mira desde 30 m de altura.
		var best = 0f;
		foreach ( var c in holesList )
		{
			var cp = GtaSa.Mount.GtaMap.InstanceTransform( world.Map.Instances[c] ).Position;
			if ( ( cp - player.WorldPosition ).Length / M > 300f ) continue;
			if ( world.Layout.BoundRadius[c] > best ) { best = world.Layout.BoundRadius[c]; target = c; }
		}
		if ( target >= 0 ) break;
	}
	if ( stopD >= 0 && d >= stopD ) break;
	if ( d > 985f ) break;
}
world.CreateBudgetMs = 0f; // congela la creación: lo que falta sigue faltando mientras se captura
var mi = world.Map.Instances[target];
var posSbox = GtaSa.Mount.GtaMap.InstanceTransform( mi ).Position;
var up = player.WorldPosition + Vector3.Up * ( 30f * M );
for ( var k = 0; k < 20; k++ )
{
	player.WorldPosition = up;
	var eye = up + Vector3.Up * 64f;
	player.EyeAngles = Rotation.LookAt( posSbox - eye ).Angles();
	await Task.Delay( 15 );
}
var (h2, _) = world.Scanner.CountHoles( world.IsInstanceVisible );
var lod = world.Layout.Lod[target];
return $"{{\"d\":{d.ToString( System.Globalization.CultureInfo.InvariantCulture )},\"target\":{target},\"modelo\":\"{mi.Def.Model}\",\"lod\":\"{(lod >= 0 ? world.Map.Instances[lod].Def.Model : "-")}\"," +
	$"\"dist\":{((posSbox - player.WorldPosition).Length / M).ToString( "0", System.Globalization.CultureInfo.InvariantCulture )},\"cuadros\":{frames},\"cuadros_con_hueco\":{holeFrames},\"huecos_suma\":{holesSum}," +
	$"\"huecos_al_capturar\":{h2},\"visible\":{world.IsInstanceVisible( target ).ToString().ToLower()},\"lod_visible\":{(lod >= 0 && world.IsInstanceVisible( lod )).ToString().ToLower()}," +
	$"\"esperando\":{world.CreateBacklog}}}";
"""

SUELTA = r"""
var world = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().First();
world.CreateBudgetMs = 3f;
await Task.Delay( 1500 );
var (h, _) = world.Scanner.CountHoles( world.IsInstanceVisible );
return $"huecos tras crear: {h}, esperando {world.CreateBacklog}";
"""

mcp = sm.Mcp(["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    if not st.get("IsPlaying"):
        out(mcp.tool("play_start"))
        time.sleep(15)

    out("[antes] " + run_cs(mcp, CARGA.replace("ANTES", "true"), "carga"))
    r = json.loads(run_cs(mcp, RECORRE.replace("STOPD", "-1").replace("TARGET", "-1"), "recorre"))
    out("[antes] " + json.dumps(r, ensure_ascii=False))
    captura(mcp, "1_antes_hueco")
    out("[antes] " + run_cs(mcp, SUELTA, "suelta"))
    captura(mcp, "2_antes_tras_crear")

    out("[después] " + run_cs(mcp, CARGA.replace("ANTES", "false"), "carga"))
    r2 = json.loads(run_cs(mcp, RECORRE.replace("STOPD", f"{r['d']}").replace("TARGET", str(r["target"])), "recorre"))
    out("[después] " + json.dumps(r2, ensure_ascii=False))
    captura(mcp, "3_despues_mismo_punto")
    out("[después] " + run_cs(mcp, SUELTA, "suelta"))
    captura(mcp, "4_despues_tras_crear")
    out(mcp.tool("play_stop"))
finally:
    mcp.close()
