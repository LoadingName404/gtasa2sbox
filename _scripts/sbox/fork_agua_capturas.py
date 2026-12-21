"""Capturas de la tarea 03f, PR 6 (agua) en el fork (rama renderware de Facepunch/sbox-mounts, Renderware.WaterSurface),
con las mismas cámaras que agua_capturas.py (02h), en el editor de s&box, en Play.

Igual que mapa_capturas.py (cambia a la escena del mount como la pantalla de mapas y espera la carga), pero la cámara va a
coordenadas absolutas del juego (metros: x este, y norte, z arriba) sobre el agua. Después de mover la cámara espera a que el
streamer cargue lo de alrededor. Imágenes en extracted/capturas/03f_agua_fork/ (no se versionan).

Uso:  python -I _scripts/sbox/fork_agua_capturas.py [--solo nombre1,nombre2] [--hora H] [--clima N]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_agua_fork")
TMP = os.path.join(OUT, "_tmp")

# (nombre, posición del juego en metros (x, y, z), pitch (positivo = abajo), yaw (0 = este, 90 = norte, -90 = sur))
CASOS = [
    ("01_costa_santa_maria", (400, -1840, 10), 5, -90),
    ("02_olas_cerca", (400, -1900, 4), 25, -90),
    ("03_aerea_costa", (400, -1800, 120), 40, -90),
    ("04_mar_lejos", (400, -2300, 60), 10, 0),
    ("05_embalse_vinewood", (330, 380, 45), 30, 90),
    ("06_fuera_del_mundo", (0, -3050, 30), 10, -90),
    ("07_cenital_costa", (400, -1800, 900), 89, 90),
    ("08_cenital_embalse", (330, 380, 400), 89, 90),
    ("09_horizonte_mar", (400, -2200, 6), 0, -90),
]

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")
hora = int(sys.argv[sys.argv.index("--hora") + 1]) if "--hora" in sys.argv else 12
clima = int(sys.argv[sys.argv.index("--clima") + 1]) if "--clima" in sys.argv else 0

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_agua_capturas.log"), "w", encoding="utf-8")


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
var water = Game.ActiveScene.GetAllComponents<Renderware.WaterSurface>().FirstOrDefault();
return $"cambio de escena {ok} en {t1} ms; agua {(water == null ? "NO ESTÁ" : $"lista {water.Ready}")}";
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
var water = scene.GetAllComponents<Renderware.WaterSurface>().FirstOrDefault();
var lvl = Renderware.WaterSurface.TryGetWaterLevel( new Vector3( PX, PY, 0 ) * M, out var sz, out var n );
return $"cámara en {scene.Camera.WorldPosition / M} m rot {scene.Camera.WorldRotation.Angles()}; mundo {world?.Objects} objetos, {world?.Pending} pedidos; agua plana {water?.FlatTriangles} / olas {water?.DetailTriangles} triángulos; nivel bajo la cámara {(lvl ? $"{sz / M:0.00} m" : "sin agua")}";
"""


NADAR = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player == null ) return "sin jugador";
foreach ( var r in player.GameObject.GetComponentsInChildren<SkinnedModelRenderer>( true ) ) r.Enabled = true;
player.UseCameraControls = true;
// El jugador cae sobre el mar de Santa María desde 8 m.
player.WorldPosition = new Vector3( 400, -2300, 8 ) * M;
var rb = player.GameObject.GetComponent<Rigidbody>();
if ( rb != null ) rb.Velocity = Vector3.Zero;
var vol = scene.GetAllComponents<WaterVolume>().Count();
var log = new System.Text.StringBuilder( $"{vol} WaterVolume; " );
for ( var i = 0; i < 12; i++ )
{
	await Task.Delay( 500 );
	var lvl = Renderware.WaterSurface.TryGetWaterLevel( player.WorldPosition, out var sz, out _ );
	log.Append( $"[{i * 0.5f + 0.5f:0.0}s z {player.WorldPosition.z / M:0.00} nivel {(lvl ? (sz / M).ToString( "0.00" ) : "-")} nada {player.IsSwimming} suelo {player.IsOnGround}] " );
}
var tr = scene.Trace.Ray( player.WorldPosition + Vector3.Up * 20, player.WorldPosition + Vector3.Down * 400 * M ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
log.Append( $"| suelo bajo el jugador: {(tr.Hit ? $"{tr.HitPosition.z / M:0.00} m ({tr.GameObject?.Name})" : "ninguno")} " );
var swim = player.GetComponentInChildren<Sandbox.Movement.MoveModeSwim>( true );
log.Append( $"| modo {player.Mode?.GetType().Name}; swim.WaterLevel {swim?.WaterLevel:0.00}; SwimLevel {swim?.SwimLevel:0.00}; altura {player.BodyHeight / M:0.00} m; ojos {player.EyeTransform.Position.z / M:0.00}" );
return log.ToString();
"""

RENDIMIENTO = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var water = scene.GetAllComponents<Renderware.WaterSurface>().First();
var pos = new Vector3( 400, -2200, 6 ) * M;
var cam = scene.Camera;
async Task<string> Medir( string nombre )
{
	var n = 0; var sum = 0f; var max = 0f;
	var fin = RealTime.Now + 4f;
	while ( RealTime.Now < fin )
	{
		if ( player != null ) { player.WorldPosition = pos; var rb = player.GameObject.GetComponent<Rigidbody>(); if ( rb != null ) rb.Velocity = Vector3.Zero; }
		cam.WorldPosition = pos; cam.WorldRotation = Rotation.From( 10, -90, 0 );
		await GameTask.DelayRealtime( 1 );
		n++; sum += Time.Delta; max = MathF.Max( max, Time.Delta );
	}
	return $"{nombre}: {n / MathF.Max( sum, 0.0001f ):0} FPS de media ({sum / n * 1000f:0.0} ms, peor {max * 1000f:0.0} ms)";
}
await Task.Delay( 1000 );
var con = await Medir( "con agua" );
water.GameObject.Enabled = false;
await Task.Delay( 500 );
var sin = await Medir( "sin agua" );
water.GameObject.Enabled = true;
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

    if solo is None or "nadar" in solo:
        out("[nadar] " + run_cs(mcp, NADAR, "nadar"))
    if solo is None or "rendimiento" in solo:
        r = run_cs(mcp, RENDIMIENTO, "rendimiento")
        out("[rendimiento] " + r)

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("gtasa", "GtaSa", "Exception", "rror", "agua", "water"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
