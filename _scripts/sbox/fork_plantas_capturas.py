"""Capturas de la tarea 03f, PR 9 (vegetación procedural) en el fork (rama renderware de Facepunch/sbox-mounts, Renderware.Plants) en el editor de s&box, en Play.

Igual que mapa_capturas.py (cambia a la escena del mount como la pantalla de mapas y espera la carga), pero la cámara va a
coordenadas absolutas del juego (metros: x este, y norte, z arriba) sobre el agua. Después de mover la cámara espera a que el
streamer cargue lo de alrededor. Imágenes en extracted/capturas/03f_plantas_fork/ (no se versionan). La cámara va 1,8 m sobre el suelo (traza al mundo).

Uso:  python -I _scripts/sbox/plantas_capturas.py [--solo nombre1,nombre2] [--hora H] [--clima N]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_plantas_fork")
TMP = os.path.join(OUT, "_tmp")

# (nombre, posición del juego en metros (x, y, z), pitch (positivo = abajo), yaw (0 = este, 90 = norte, -90 = sur))
CASOS = [
    ("01_grove_cesped", (2500, -1655), 25, 90),
    ("02_flint_hierba", (-1038, -1371), 12, 0),
    ("03_desierto", (-147, 2290), 10, 0),
    ("04_desierto_lejos", (-100, 2250), 4, 0),
    ("05_flint_pradera", (-1040, -1380), 4, 90),
]

# Caso "cerca": con la cámara ya en su sitio, se pone a 1,5 m de la planta más cercana mirándola desde arriba.
CERCA = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var pl = scene.GetAllComponents<Renderware.Plants>().FirstOrDefault();
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
pl.AlphaScale = ALFA;
await Task.Delay( 1500 );
var target = pl.NearestPlant;
if ( target == Vector3.Zero ) return "sin plantas cerca";
var pos = target + new Vector3( -1.2f, 0f, 1.0f ) * M;
var rot = Rotation.LookAt( target + Vector3.Up * 0.2f * M - pos );
for ( var i = 0; i < 12; i++ )
{
	if ( player != null ) { player.WorldPosition = pos; var rb = player.GameObject.GetComponent<Rigidbody>(); if ( rb != null ) rb.Velocity = Vector3.Zero; }
	scene.Camera.WorldPosition = pos;
	scene.Camera.WorldRotation = rot;
	await Task.Delay( 250 );
}
return $"planta más cercana en {target / M} m; plantas {pl.PlantCount}";
"""

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")
hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else 12
alfa = sys.argv[sys.argv.index("--alfa") + 1] if "--alfa" in sys.argv else "1"
clima = int(sys.argv[sys.argv.index("--clima") + 1]) if "--clima" in sys.argv else 0

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_plantas_capturas.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def call_images(mcp, name, args):
    res = mcp.request("tools/call", {"name": name, "arguments": args})
    text = "\n".join(c.get("text", "") for c in (res or {}).get("content", []) if c.get("type") == "text")
    imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
    if (res or {}).get("isError"):
        raise RuntimeError(f"{name}: {text}")
    return text, imgs


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


LISTO = r"""
var scene = Game.ActiveScene;
if ( scene == null ) return "sin escena";
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
return player != null ? $"listo: {scene.Name}" : $"esperando ({scene.Name})";
"""

CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
var t1 = sw.ElapsedMilliseconds;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; tod.Weather = (Renderware.WeatherChoice)CLIMA; }
var pl = Game.ActiveScene.GetAllComponents<Renderware.Plants>().FirstOrDefault();
return $"cambio de escena {ok} en {t1} ms; plantas {(pl == null ? "NO ESTÁ" : "listas")}";
""".replace("HORA", str(hora)).replace("CLIMA", str(clima))

CAMARA = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
// El jugador de Sandbox cae al agua (no hay volumen todavía) y mueve su cámara: se lo congela y se usa una cámara propia.
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null )
{
	player.UseCameraControls = false;
	foreach ( var r in player.GameObject.GetComponentsInChildren<SkinnedModelRenderer>( true ) ) r.Enabled = false;
}
var cam = scene.Camera;
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var pl = scene.GetAllComponents<Renderware.Plants>().FirstOrDefault();
var pos = new Vector3( PX, PY, 300f ) * M;
var rot = Rotation.From( PITCH, YAW, 0 );
var ground = false;
var first = true;
// Se vuelve a poner la cámara (y el jugador) en cada pausa corta; el suelo se busca con una traza cuando el mundo ya cargó.
for ( var i = 0; i < 120; i++ )
{
	var tr = scene.Trace.Ray( new Vector3( PX, PY, 400f ) * M, new Vector3( PX, PY, -50f ) * M ).WithTag( "world" ).Run();
	if ( tr.Hit ) { pos = tr.HitPosition + Vector3.Up * 1.8f * M; ground = true; }
	if ( player != null )
	{
		player.WorldPosition = pos;
		var rb = player.GameObject.GetComponent<Rigidbody>();
		if ( rb != null ) rb.Velocity = Vector3.Zero;
	}
	cam.WorldPosition = pos;
	cam.WorldRotation = rot;
	if ( first ) { first = false; }
	await Task.Delay( 250 );
	if ( i > 12 && ground && world != null && world.Pending == 0 && pl != null && pl.Builds > 1 && pl.PendingObjects == 0 ) break;
}
return $"cámara en {scene.Camera.WorldPosition / M} m (suelo {ground}); mundo {world?.Objects} objetos, {world?.Pending} pedidos; plantas: {pl?.PlantCount} en {pl?.TriangleCount} triángulos de {pl?.SourceCount} entidades, {pl?.Builds} armados ({pl?.BuildMilliseconds:0.0} ms hilo, {pl?.ApplyMilliseconds:0.0} ms subida), objetos {pl?.ObjectCount} (+{pl?.PendingObjects} pendientes), viento {pl?.WindBending:0.0000}";
"""


mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)

    r = ""
    for _ in range(120):
        try:
            r = run_cs(mcp, LISTO, "listo")
        except Exception as e:  # noqa: BLE001
            r = f"error {e}"
        if r.startswith("listo"):
            break
        time.sleep(5)
    out("[Sandbox] " + r)
    out("[carga] " + run_cs(mcp, CARGA, "carga"))
    for nombre, (px, py), pitch, yaw in CASOS:
        if solo and nombre not in solo:
            continue
        code = (CAMARA.replace("PX", f"{px}f").replace("PY", f"{py}f")
                .replace("PITCH", f"{pitch}f").replace("YAW", f"{yaw}f"))
        r = run_cs(mcp, code, "camara")
        try:
            text, imgs = call_images(mcp, "camera_screenshot", {})
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] {r} | captura: ERROR {e}")
            continue
        if nombre.startswith("01") or nombre.startswith("05"):
            r2 = run_cs(mcp, CERCA.replace("ALFA", alfa + "f"), "cerca")
            try:
                _, imgs2 = call_images(mcp, "camera_screenshot", {})
                for k, data in enumerate(imgs2):
                    with open(os.path.join(OUT, f"{nombre}_cerca{'' if k == 0 else '_' + str(k)}.png"), "wb") as f:
                        f.write(data)
                out(f"[{nombre}_cerca] {r2}")
            except Exception as e:  # noqa: BLE001
                out(f"[{nombre}_cerca] ERROR {e}")
        for k, data in enumerate(imgs):
            with open(os.path.join(OUT, f"{nombre}{'' if k == 0 else '_' + str(k)}.png"), "wb") as f:
                f.write(data)
        out(f"[{nombre}] {r} | {len(imgs)} imagen(es)")

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GTA SA", "Exception", "rror", "plants", "renderware"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
