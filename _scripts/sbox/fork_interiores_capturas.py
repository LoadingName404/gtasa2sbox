"""Capturas de la tarea 03f, PR 8 (interiores y entradas) en el fork (rama renderware de Facepunch/sbox-mounts, Renderware.Interiors) en el editor de s&box, en Play.

Cambia a la escena del mount como la pantalla de mapas, espera la carga y recorre varias entradas con el jugador de Sandbox
(Interiors.Enter: entrar, comprobar área/posición/suelo, captura y salir; y una entrada por pisarla). Imágenes en extracted/capturas/03f_interiores_fork/ (no se versionan).

Uso:  python -I _scripts/sbox/fork_interiores_capturas.py [--solo nombre1,nombre2] [--hora H]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_interiores_fork")
TMP = os.path.join(OUT, "_tmp")

hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else 12
clima = 0
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_interiores_capturas.log"), "w", encoding="utf-8")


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
var gi = Game.ActiveScene.GetAllComponents<Renderware.Interiors>().FirstOrDefault();
var pl = Game.ActiveScene.GetAllComponents<PlayerController>().FirstOrDefault();
return $"cambio de escena {ok} en {t1} ms; interiores {(gi == null ? "NO ESTÁ" : "listos, " + gi.Table?.All.Count + " enex")}; jugador {(pl == null ? "NO" : (pl.WorldPosition / 40f).ToString())}";
""".replace("HORA", str(hora)).replace("CLIMA", str(clima))


# Entradas a probar: (nombre de la prueba, nombre del enex)
CASOS = [
    ("01_casa_cj", "CARLS"),
    ("02_ammunation", "AMMUN1"),
    ("03_burger", "FDBURG"),
    ("04_policia", "POLICE1"),
    ("05_bar", "BAR1"),
]
solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")

ENTRAR = r"""
const float M = 40f;
var scene = Game.ActiveScene;
var gi = scene.GetAllComponents<Renderware.Interiors>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var pl = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var antes = pl.WorldPosition / M;
var areaAntes = world.Area;
Renderware.Interiors.EnterByName( "NOMBRE" );
var sw = System.Diagnostics.Stopwatch.StartNew();
await Task.Delay( 300 );
while ( gi.Busy && sw.ElapsedMilliseconds < 30000 ) await Task.Delay( 100 );
var ms = sw.ElapsedMilliseconds;
for ( var i = 0; i < 40; i++ ) { await Task.Delay( 250 ); if ( i > 6 && world.Pending == 0 ) break; }
var p = pl.WorldPosition / M;
var tr = scene.Trace.Ray( pl.WorldPosition + Vector3.Up * 40, pl.WorldPosition + Vector3.Down * 200 ).WithTag( "world" ).Run();
return $"área {areaAntes} → {world.Area} en {ms} ms; jugador {antes} → {p} m, suelo {(tr.Hit ? ((tr.HitPosition.z / M).ToString( "0.00" ) + " " + tr.GameObject?.Name) : "NINGUNO")}, en el suelo {pl.IsOnGround}; mundo {world.Objects} objetos, {world.Drawn} dibujados, {world.Pending} pedidos; entrada {gi.LastName}, cruces {gi.Transitions}, marcadores {gi.MarkersShown}; agua del mundo {(scene.GetAllComponents<Renderware.WaterSurface>().FirstOrDefault()?.Hidden == true ? "oculta" : "visible")}";
"""

PISAR = r"""
const float M = 40f;
var scene = Game.ActiveScene;
var gi = scene.GetAllComponents<Renderware.Interiors>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var pl = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var e = gi.Table.All.First( x => x.Name == "NOMBRE" && x.Area == 0 );
var c = e.Center;
// Los pies, a 1 m bajo el centro del cuerpo (z de entrada = z + 1).
pl.WorldPosition = new Vector3( c.x, c.y, c.z - 1f ) * M + Vector3.Up * 4f;
pl.Transform.ClearInterpolation();
var antes = gi.Transitions;
var sw = System.Diagnostics.Stopwatch.StartNew();
while ( sw.ElapsedMilliseconds < 20000 && ( gi.Transitions == antes || gi.Busy ) ) await Task.Delay( 100 );
return $"pisó {e.Name} en {c}: cruces {antes} → {gi.Transitions}, área {world.Area}, jugador {pl.WorldPosition / M} m";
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
    for nombre, enex in CASOS:
        if solo and nombre not in solo:
            continue
        r = run_cs(mcp, ENTRAR.replace("NOMBRE", enex), "entrar")
        out(f"[{nombre}] entrar: {r}")
        try:
            text, imgs = call_images(mcp, "camera_screenshot", {})
            for k, data in enumerate(imgs):
                with open(os.path.join(OUT, f"{nombre}{'' if k == 0 else '_' + str(k)}.png"), "wb") as f:
                    f.write(data)
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] captura: ERROR {e}")
        r = run_cs(mcp, ENTRAR.replace("NOMBRE", enex), "salir")
        out(f"[{nombre}] salir: {r}")

    if not solo or "pisar" in solo:
        r = run_cs(mcp, PISAR.replace("NOMBRE", "CARLS"), "pisar")
        out(f"[pisar] {r}")
        r = run_cs(mcp, ENTRAR.replace("NOMBRE", "CARLS"), "salir")
        out(f"[pisar] salir: {r}")

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GTA SA", "Exception", "rror", "nterior"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
