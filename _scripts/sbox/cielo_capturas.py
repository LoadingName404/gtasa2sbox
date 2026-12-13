"""Capturas de la tarea 02g (hora, clima y cielo) en el editor de s&box, en Play.

Se conecta al editor de sbox/sbox_project_base (o abre uno), entra en Play si hace falta, arma la escena de prueba
(cielo/escena.cs: cámara alta, GtaTimeOfDay y edificios a 100–900 m) y saca una captura por caso (hora, clima, hacia
dónde mira la cámara). OJO: `camera_screenshot` no expuso cómo elegir cámara (2026-12-12): las capturas salen de la
vista del jugador de Sandbox; la cámara de prueba solo hace de TheCamera del juego (región, cajas tcyc, sol). Las imágenes van a extracted/capturas/02g/ (no se versionan). No sale de Play al terminar si el
editor ya estaba en Play.

Uso:  python -I _scripts/sbox/cielo_capturas.py [--solo nombre1,nombre2]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "02g")
TMP = os.path.join(ROOT, "extracted", "capturas", "02g", "_tmp")

# (nombre, hora, minuto, clima (-1 = automático), yaw en grados (0 = +X este, -90 = −Y sur), pitch (negativo = arriba))
CASOS = [
    ("01_mediodia_este", 12, 0, 0, 0, -8),
    ("02_mediodia_sur_sol", 12, 0, 0, -60, -35),
    ("03_amanecer_este", 6, 30, 0, -20, -5),
    ("04_atardecer_oeste", 19, 0, 0, -110, -5),
    ("05_noche_luna_sur", 3, 40, 0, -90, -12),
    ("06_noche_estrellas_este", 23, 0, 0, -30, -25),
    ("07_lluvia_sf", 14, 0, 8, 0, -8),
    ("08_niebla_sf", 10, 0, 9, 0, -8),
    ("09_tormenta_arena", 12, 0, 19, 0, -8),
    ("10_nublado_la", 16, 0, 4, 0, -8),
    ("11_nubes_bajas_atardecer", 18, 0, 3, -120, -15),
]

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")

os.makedirs(TMP, exist_ok=True)
log = open(os.path.join(HERE, "logs", "cielo_capturas.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def call_images(mcp, name, args):
    """Llama una herramienta y guarda sus imágenes; devuelve (texto, [bytes])."""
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


mcp = sm.Mcp(["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)

    # Esquema de camera_screenshot (para no adivinar el nombre del argumento).
    tools = mcp.request("tools/list", {}).get("tools", [])
    schema = next((t.get("inputSchema") for t in tools if t.get("name") == "camera_screenshot"), None)
    out("camera_screenshot: " + json.dumps(schema))
    props = list((schema or {}).get("properties", {}).keys())
    id_arg = next((p for p in props if "id" in p.lower()), None)

    cam_id = mcp.tool("run_csharp", {"path": os.path.join(HERE, "cielo", "escena.cs").replace("\\", "/")}).strip().strip('"')
    out("cámara: " + cam_id)

    for nombre, h, m, clima, yaw, pitch in CASOS:
        if solo and nombre not in solo:
            continue
        code = f"""
var root = Game.ActiveScene.GetAllObjects( true ).First( g => g.Name == "Prueba 02g" );
var tod = root.Components.Get<GtaSa.Mount.GtaTimeOfDay>();
tod.Weather = (GtaSa.Mount.GtaWeatherChoice)({clima});
tod.Hour = {h};
tod.Minute = {m};
var cam = root.Children.First( g => g.Name == "Cámara 02g" );
cam.WorldRotation = Rotation.From( {pitch}, {yaw}, 0 );
// Unos segundos para que se desvanezcan las coronas del sol (1,5 por paso de 20 ms: 3,4 s) y se asiente el clima.
await Task.Delay( 4500 );
var w = tod.GameWeather;
var c = tod.TimeCycle.CurrentColours;
var s = tod.Sky;
return $"{{tod.Clock.Hours:00}}:{{tod.Clock.Minutes:00}} {{w.OldWeatherType}}→{{w.NewWeatherType}} cieloArriba {{s.SkyTopR}},{{s.SkyTopG}},{{s.SkyTopB}} horizonte {{s.SkyBottomR}},{{s.SkyBottomG}},{{s.SkyBottomB}} lejos {{c.FarClip:0}} niebla {{c.FogStart:0}} LightsMult {{s.LightsMult:0.00}} sol {{s.SunCoreR}},{{s.SunCoronaR}}";
"""
        r = run_cs(mcp, code, "caso")
        args = {id_arg: cam_id} if id_arg else {}
        try:
            text, imgs = call_images(mcp, "camera_screenshot", args)
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] {r} | captura: ERROR {e}")
            continue
        for k, data in enumerate(imgs):
            p = os.path.join(OUT, f"{nombre}{'' if k == 0 else '_' + str(k)}.png")
            with open(p, "wb") as f:
                f.write(data)
        out(f"[{nombre}] {r} | {len(imgs)} imagen(es) {text[:120]}")

    w = mcp.tool("read_console", {"minimumLevel": "Warn"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GtaSa", "Exception", "rror"))]
    out(f"avisos ({len(av)}):")
    for l in av[-40:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
