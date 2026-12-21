"""Capturas de la tarea 03f, PR 7 (luces 2DFX y coronas) en el fork (rama renderware de Facepunch/sbox-mounts, Renderware.Coronas),
con las mismas cámaras que luces_capturas.py (02i), en el editor de s&box, en Play.

Cambia a la escena del mount, congela la hora (de noche por defecto) y pone la cámara en coordenadas absolutas del juego (metros: x
este, y norte, z arriba). Después de mover la cámara espera a que el streamer cargue lo de alrededor. Imágenes en
extracted/capturas/03f_luces_fork/ (no se versionan).

Uso:  python -I _scripts/sbox/fork_luces_capturas.py [--solo nombre1,nombre2] [--hora H] [--clima N] [--brillo B] [--puntuales]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_luces_fork")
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
puntuales = "true" if "--puntuales" in sys.argv else "false"

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_luces_capturas.log"), "w", encoding="utf-8")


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
var co = Game.ActiveScene.GetAllComponents<Renderware.Coronas>().FirstOrDefault();
return $"cambio de escena {ok} en {t1} ms; coronas {(co == null ? "NO ESTÁN" : "listas")}";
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
var pos = new Vector3( PX, PY, PZ ) * M;
var rot = Rotation.From( PITCH, YAW, 0 );
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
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
var co = scene.GetAllComponents<Renderware.Coronas>().FirstOrDefault();
if ( co != null ) { co.Brightness = BRIGHTf; co.PointLights = PUNTUALES; }
await Task.Delay( 600 );
return $"cámara en {scene.Camera.WorldPosition / M} m; mundo {world?.Objects} objetos, {world?.Pending} pedidos; coronas: {co?.Entities} entidades con luz, {co?.Evaluated} luces, {co?.LightsOn} prendidas, {co?.Registered} registradas, {co?.Drawn} dibujadas, {co?.Dropped} sin hueco, {co?.Milliseconds:0.00} ms";
"""


RENDIMIENTO = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var co = scene.GetAllComponents<Renderware.Coronas>().First();
var pos = new Vector3( 2040, 1280, 14 ) * M;
var cam = scene.Camera;
async Task<string> Medir( string nombre )
{
	var n = 0; var sum = 0f; var max = 0f;
	var fin = RealTime.Now + 4f;
	while ( RealTime.Now < fin )
	{
		if ( player != null ) { player.WorldPosition = pos; var rb = player.GameObject.GetComponent<Rigidbody>(); if ( rb != null ) rb.Velocity = Vector3.Zero; }
		cam.WorldPosition = pos; cam.WorldRotation = Rotation.From( 5, 90, 0 );
		await GameTask.DelayRealtime( 1 );
		n++; sum += Time.Delta; max = MathF.Max( max, Time.Delta );
	}
	return $"{nombre}: {n / MathF.Max( sum, 0.0001f ):0} FPS de media ({sum / n * 1000f:0.0} ms, peor {max * 1000f:0.0} ms); {co.Milliseconds:0.00} ms del componente, {co.Drawn} dibujadas";
}
await Task.Delay( 1000 );
var con = await Medir( "con coronas" );
co.Enabled = false;
await Task.Delay( 500 );
var sin = await Medir( "sin coronas" );
co.Enabled = true;
return con + " | " + sin;
"""

mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    # Sandbox puede tardar en cargar: esperar a que haya jugador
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
    for nombre, (px, py, pz), pitch, yaw in CASOS:
        if solo and nombre not in solo:
            continue
        code = (CAMARA.replace("PX", f"{px}f").replace("PY", f"{py}f").replace("PZ", f"{pz}f")
                .replace("BRIGHT", brillo).replace("PUNTUALES", puntuales).replace("PITCH", f"{pitch}f").replace("YAW", f"{yaw}f"))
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

    if solo is None or "rendimiento" in solo:
        r = run_cs(mcp, RENDIMIENTO, "rendimiento")
        out("[rendimiento] " + r)

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GtaSa", "Exception", "rror", "corona", "Corona"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
