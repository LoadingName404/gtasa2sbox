"""Carga el mapa como lo hace el usuario (comando de consola `map mount://gtasa/maps/sanandreas.scene`, que reinicia la partida)
en vez de Game.ChangeSceneAsync, y captura Grove Street para ver si salen las hojas. Salida en extracted/capturas/03f_mapcmd/.

Uso:  python -I _scripts/sbox/fork_mapcmd_capturas.py [--cambio]   (--cambio usa Game.ChangeSceneAsync, para comparar)"""
import base64, json, os, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
PROJ = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare", ".sbproj")
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_mapcmd")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_mapcmd_capturas.log"), "w", encoding="utf-8")
cambio = "--cambio" in sys.argv


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def shot(mcp, nombre):
    res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {}})
    imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
    if imgs:
        with open(os.path.join(OUT, nombre + ".png"), "wb") as f:
            f.write(imgs[0])
    return len(imgs)


LISTO = r"""
var active = Game.ActiveScene;
if ( active == null ) return "sin escena";
return active.GetAllComponents<PlayerController>().Any() ? $"listo: {active.Name}" : $"esperando ({active.Name})";
"""

CARGA_CAMBIO = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
return "cambio de escena pedido";
"""

CARGA_MAP = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
ConsoleSystem.Run( "map mount://gtasa/maps/sanandreas.scene" );
return "comando map enviado";
"""

ESTADO = r"""
var scene = Game.ActiveScene;
var world = scene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var player = scene?.GetAllComponents<PlayerController>().FirstOrDefault();
return $"escena {scene?.Name}; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados, pedidos {world.Pending}, cargado {world.SceneLoaded}")}; jugador {(player == null ? "no" : (player.WorldPosition / 40f).ToString())}; cámara {(scene?.Camera == null ? "no" : (scene.Camera.WorldPosition / 40f).ToString())}";
"""

MIRAR = r"""
const float M = 40f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null )
{
	var pos = new Vector3( 2495.33f, -1687.25f, 14f ) * M;
	player.WorldPosition = pos;
	player.EyeAngles = new Angles( -25, 90, 0 );
}
await Task.Delay( 3000 );
return "mirando a las palmeras";
"""

mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    for _ in range(120):
        try:
            r = run_cs(mcp, LISTO, "listo")
        except Exception as e:  # noqa: BLE001
            r = f"error {e}"
        if r.startswith("listo"):
            break
        time.sleep(5)
    out("[Sandbox] " + r)
    out("[carga] " + run_cs(mcp, CARGA_CAMBIO if cambio else CARGA_MAP, "carga"))
    # el comando map reinicia la partida: se espera a que vuelva el jugador en el mapa nuevo
    for i in range(80):
        time.sleep(5)
        try:
            r = run_cs(mcp, ESTADO, "estado")
        except Exception as e:  # noqa: BLE001
            r = f"error {e}"
        out(f"[estado {i}] " + r[:300])
        if "cargado True" in r and "jugador no" not in r and "pedidos 0" in r:
            break
    time.sleep(10)
    out("[mirar] " + run_cs(mcp, MIRAR, "mirar"))
    out(f"captura: {shot(mcp, 'cambio' if cambio else 'map')} imagen(es)")
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("renderware", "hader", "Exception", "rror", "Warn"))]
    out(f"consola ({len(av)}):")
    for l in av[-50:]:
        out("  " + l[:300])
finally:
    mcp.close()
