"""Capturas de la tarea 03f, PR 6 (agua) en el fork (rama renderware de Facepunch/sbox-mounts, Renderware.WaterSurface),
con las mismas cámaras que agua_capturas.py (02h), en el editor de s&box, en Play.

Igual que mapa_capturas.py (cambia a la escena del mount como la pantalla de mapas y espera la carga), pero la cámara va a
coordenadas absolutas del juego (metros: x este, y norte, z arriba) sobre el agua. Después de mover la cámara espera a que el
streamer cargue lo de alrededor. Imágenes en extracted/capturas/03i_agua_diag/ (no se versionan).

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
OUT = os.path.join(ROOT, "extracted", "capturas", "03i_agua_diag")
TMP = os.path.join(OUT, "_tmp")

# (nombre, posición del juego en metros (x, y, z), pitch (positivo = abajo), yaw (0 = este, 90 = norte, -90 = sur))
hora, clima = 12, 0
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_agua_diag.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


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


DIAG = r"""
var scene = Game.ActiveScene;
var sb = new System.Text.StringBuilder();
sb.AppendLine( $"WaterSurface: {scene.GetAllComponents<Renderware.WaterSurface>().Count()}" );
foreach ( var go in scene.GetAllObjects( false ).Where( g => g.Name.Contains( "ater", StringComparison.OrdinalIgnoreCase ) ) )
	sb.AppendLine( $"GO '{go.Name}' enabled={go.Enabled} comps={string.Join( ",", go.Components.GetAll().Select( c => c.GetType().Name ) )}" );
var n = 0;
foreach ( var r in scene.GetAllComponents<ModelRenderer>() )
{
	var m = r.Model;
	var name = m?.Name ?? "";
	var mats = m == null ? "" : string.Join( ";", m.Materials.Select( x => x?.Name ) );
	if ( name.Contains( "water", StringComparison.OrdinalIgnoreCase ) || mats.Contains( "water", StringComparison.OrdinalIgnoreCase ) )
		sb.AppendLine( $"MR '{r.GameObject.Name}' model={name} mats={mats}" );
	n++;
}
sb.AppendLine( $"ModelRenderers total {n}" );
foreach ( var r in scene.GetAllComponents<Component>().Where( c => c.GetType().Name.Contains( "Mesh" ) || c.GetType().Name.Contains( "Dynamic" ) ) )
{ if ( r.GameObject.Name.Contains( "ater" ) ) sb.AppendLine( $"{r.GetType().Name} on '{r.GameObject.Name}' parent '{r.GameObject.Parent?.Name}'" ); }
return sb.ToString();
"""

mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start")); time.sleep(15)
    for _ in range(120):
        try: r = run_cs(mcp, LISTO, "listo")
        except Exception as e: r = f"error {e}"
        if r.startswith("listo"): break
        time.sleep(5)
    out("[Sandbox] " + r)
    out("[carga] " + run_cs(mcp, CARGA, "carga"))
    out(run_cs(mcp, DIAG, "diag"))
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    for l in [l for l in w.splitlines() if any(k in l.lower() for k in ("water","agua","shader","rror"))][-40:]: out("  "+l)
    if not estaba: out(mcp.tool("play_stop"))
finally:
    mcp.close()
