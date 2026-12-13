"""Capturas de la tarea 02i (coronas y luces 2DFX) en el editor de s&box, en Play.

Igual que mapa_capturas.py (cambia a la escena del mount como la pantalla de mapas y espera la carga), pero la cámara va a
coordenadas absolutas del juego (metros: x este, y norte, z arriba) sobre el agua. Después de mover la cámara espera a que el
streamer cargue lo de alrededor. Imágenes en extracted/capturas/02h/ (no se versionan).

Uso:  python -I _scripts/sbox/agua_capturas.py [--solo nombre1,nombre2] [--hora H] [--clima N]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "02i")
TMP = os.path.join(OUT, "_tmp")

# (nombre, posición del juego en metros (x, y, z), pitch (positivo = abajo), yaw (0 = este, 90 = norte, -90 = sur))
CASOS = [
    ("01_grove_calle", (2495, -1670, 16), 8, -90),
    ("02_grove_cerca", (2487, -1690, 14), 3, 180),
    ("03_downtown_ls", (1480, -1700, 20), 5, 90),
    ("04_strip_lv", (2040, 1280, 14), 5, 90),
    ("05_strip_neon", (2035, 1100, 12), 5, 90),
    ("06_aerea_ls", (1500, -1600, 120), 25, 90),
]

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")
hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else 23
clima = int(sys.argv[sys.argv.index("--clima") + 1]) if "--clima" in sys.argv else 0

brillo = sys.argv[sys.argv.index("--brillo") + 1] if "--brillo" in sys.argv else "1"
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "luces_capturas.log"), "w", encoding="utf-8")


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
if ( tod != null ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; tod.Weather = (GtaSa.Mount.GtaWeatherChoice)CLIMA; }
var co = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaCoronas>().FirstOrDefault();
return $"cambio de escena {ok} en {t1} ms; coronas {(co == null ? "NO ESTÁ" : "listas")}";
""".replace("HORA", str(hora)).replace("CLIMA", str(clima))

CAMARA = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
// El jugador de Sandbox cae al agua (no hay volumen todavía) y mueve su cámara: se lo congela y se usa una cámara propia.
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null )
{
	player.UseCameraControls = false;
	foreach ( var r in player.GameObject.GetComponentsInChildren<SkinnedModelRenderer>( true ) ) r.Enabled = false;
}
var cam = scene.Camera;
var pos = new Vector3( PX, PY, PZ ) * M;
var rot = Rotation.From( PITCH, YAW, 0 );
var world = scene.GetAllComponents<GtaSa.Mount.GtaWorldStreamer>().FirstOrDefault();
// Se vuelve a poner la cámara (y el jugador, para que no caiga ni la mueva) en cada pausa corta.
for ( var i = 0; i < 80; i++ )
{
	if ( player != null )
	{
		player.WorldPosition = pos;
		var rb = player.GameObject.GetComponent<Rigidbody>();
		if ( rb != null ) rb.Velocity = Vector3.Zero;
	}
	cam.WorldPosition = pos;
	cam.WorldRotation = rot;
	await Task.Delay( 250 );
	if ( i > 8 && world != null && world.Pending == 0 ) break;
}
var co = scene.GetAllComponents<GtaSa.Mount.GtaCoronas>().FirstOrDefault();
if ( co != null ) co.Brightness = BRIGHTf;
return $"cámara en {scene.Camera.WorldPosition / M} m; mundo {world?.Objects} objetos, {world?.Pending} pedidos; coronas: {co?.Entities} entidades con luz, {co?.Evaluated} luces, {co?.LightsOn} prendidas, {co?.Registered} registradas, {co?.Drawn} dibujadas, {co?.Dropped} sin hueco, {co?.Milliseconds:0.00} ms";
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
    for nombre, (px, py, pz), pitch, yaw in CASOS:
        if solo and nombre not in solo:
            continue
        code = (CAMARA.replace("PX", f"{px}f").replace("PY", f"{py}f").replace("PZ", f"{pz}f")
                .replace("BRIGHT", brillo).replace("PITCH", f"{pitch}f").replace("YAW", f"{yaw}f"))
        r = run_cs(mcp, code, "camara")
        try:
            text, imgs = call_images(mcp, "camera_screenshot", {})
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] {r} | captura: ERROR {e}")
            continue
        for k, data in enumerate(imgs):
            with open(os.path.join(OUT, f"{nombre}{'' if k == 0 else '_' + str(k)}.png"), "wb") as f:
                f.write(data)
        out(f"[{nombre}] {r} | {len(imgs)} imagen(es)")

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GtaSa", "Exception", "rror", "corona"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
