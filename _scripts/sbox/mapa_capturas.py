"""Capturas de la tarea 02e (San Andreas como mapa de Sandbox) en el editor de s&box, en Play.

Se conecta al editor de sbox/sbox_project_base (o abre uno), entra en Play (Sandbox es el juego padre), cambia a la
escena del mount como lo hace la pantalla de mapas (Game.ChangeSceneAsync con mount://gtasa/maps/sanandreas.scene),
espera a que Sandbox haga aparecer al jugador y a que el streamer del mundo termine la carga, y comprueba que el
jugador sigue sobre el suelo de Grove Street pasados unos segundos (no cayó). Después deja de mover la cámara del jugador desde el
controlador (UseCameraControls) y la pone a mano para las capturas desde varios puntos. Las imágenes van a extracted/capturas/02e/ (no se versionan).

Uso:  python -I _scripts/sbox/mapa_capturas.py [--solo nombre1,nombre2] [--hora H]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "02e")
TMP = os.path.join(OUT, "_tmp")

# (nombre, desplazamiento desde el spawn en metros (x este, y norte, z arriba), pitch (positivo = abajo), yaw (0 = este, 90 = norte))
CASOS = [
    ("01_spawn_calle_norte", (0, 0, 1.6), 5, 90),
    ("02_casa_cj_sur", (0, 6, 1.8), 0, -90),
    ("03_grove_oeste", (0, 0, 1.6), 3, 180),
    ("04_grove_este", (0, 0, 1.6), 3, 0),
    ("05_aerea_grove", (0, -40, 60), 45, 90),
    ("06_aerea_lejos_noroeste", (60, -120, 140), 30, 115),
]

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")
hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else 12

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "mapa_capturas.log"), "w", encoding="utf-8")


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
	// Listo: LoadScene hecho y sin pedidos durante 2 s.
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<GtaSa.Mount.GtaTimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; }
return $"cambio de escena {ok} en {t1} ms; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados ({world.LodsDrawn} LOD), {world.ModelsLoaded} modelos, {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms";
""".replace("HORA", str(hora))

JUGADOR = r"""
const float M = 39.3701f;
var spawn = Game.ActiveScene.GetAllComponents<SpawnPoint>().FirstOrDefault();
// El jugador de Sandbox: el GameObject en red con un controlador de jugador (sin referenciar tipos de Sandbox).
var player = Game.ActiveScene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player == null ) return $"sin jugador (spawn en {spawn?.WorldPosition / M} m)";
var p0 = player.WorldPosition;
await Task.Delay( 4000 );
var p1 = player.WorldPosition;
var tr = Game.ActiveScene.Trace.Ray( p1 + Vector3.Up * 20, p1 + Vector3.Down * 400 ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
var hit = tr.Hit ? GtaSa.Mount.CollisionSurfaces.FromTrace( tr ) : null;
return $"spawn {spawn?.WorldPosition / M} m; jugador {p0 / M} → {p1 / M} m en 4 s (cayó {(p0.z - p1.z) / M:0.00} m); suelo bajo él {(tr.Hit ? $"{tr.HitPosition.z / M:0.00} m, {tr.GameObject?.Name}, {hit?.Name}" : "NINGUNO")}; en el suelo {player.IsOnGround}";
"""

CAMARA = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var spawn = scene.GetAllComponents<SpawnPoint>().First();
// camera_screenshot captura la cámara principal del jugador: se deja de moverla desde el controlador y se pone a mano.
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null ) player.UseCameraControls = false;
var cam = scene.Camera;
cam.WorldPosition = spawn.WorldPosition + new Vector3( DX, DY, DZ ) * M;
cam.WorldRotation = Rotation.From( PITCH, YAW, 0 );
await Task.Delay( 1500 );
return $"cámara {cam.GameObject.Name} en {cam.WorldPosition / M} m";
"""


mcp = sm.Mcp(["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)

    tools = mcp.request("tools/list", {}).get("tools", [])
    schema = next((t.get("inputSchema") for t in tools if t.get("name") == "camera_screenshot"), None)
    props = list((schema or {}).get("properties", {}).keys())
    id_arg = next((p for p in props if "id" in p.lower()), None)

    out("[carga] " + run_cs(mcp, CARGA, "carga"))
    out("[jugador] " + run_cs(mcp, JUGADOR, "jugador"))
    try:
        text, imgs = call_images(mcp, "camera_screenshot", {})
        if imgs:
            with open(os.path.join(OUT, "00_vista_jugador.png"), "wb") as f:
                f.write(imgs[0])
        out(f"[00_vista_jugador] {len(imgs)} imagen(es)")
    except Exception as e:  # noqa: BLE001
        out(f"[00_vista_jugador] ERROR {e}")

    for nombre, (dx, dy, dz), pitch, yaw in CASOS:
        if solo and nombre not in solo:
            continue
        code = (CAMARA.replace("DX", f"{dx}f").replace("DY", f"{dy}f").replace("DZ", f"{dz}f")
                .replace("PITCH", f"{pitch}f").replace("YAW", f"{yaw}f"))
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
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GtaSa", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-50:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
