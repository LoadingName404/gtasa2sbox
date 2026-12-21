"""Tarea 03e: capturas de hora, clima y shader del mundo con las mismas cámaras en el fork (rama renderware de
Facepunch/sbox-mounts, Renderware.TimeOfDay) y en nuestro mount (GtaSa.Mount.GtaTimeOfDay), para compararlas entre sí y
con el juego.

Se conecta al editor que tenga abierto el proyecto (o abre uno), entra en Play (Sandbox es el juego padre), cambia a
mount://gtasa/maps/sanandreas.scene, espera al streamer y por caso: pone la cámara a mano (UseCameraControls = false), fija
hora, minuto y clima con el reloj detenido, espera a que el streamer termine y captura. Imprime además el estado del ciclo
(hora, clima, colores del cielo, distancia de dibujo) y, en el fork, cuántos materiales de edificios SA (F_GTA_BUILDING)
hay. Capturas en extracted/capturas/03e_<proyecto>/ (no se versiona).

Uso:  python -I _scripts/sbox/hora_clima_capturas.py --proyecto fork|nuestro [--solo nombre1,nombre2]"""
import base64
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
proyecto = sys.argv[sys.argv.index("--proyecto") + 1] if "--proyecto" in sys.argv else "fork"
if proyecto == "fork":
    PROJ = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare", ".sbproj")
    STREAMER, TOD, CLIMA_T = "Renderware.WorldStreamer", "Renderware.TimeOfDay", "Renderware.WeatherChoice"
else:
    PROJ = os.path.join(ROOT, "sbox", "sbox_project_base", "sbox_project_base.sbproj")
    STREAMER, TOD, CLIMA_T = "GtaSa.Mount.GtaWorldStreamer", "GtaSa.Mount.GtaTimeOfDay", "GtaSa.Mount.GtaWeatherChoice"
OUT = os.path.join(ROOT, "extracted", "capturas", "03e_" + proyecto)
TMP = os.path.join(OUT, "_tmp")

# Lugares: posición de la cámara en metros del juego, pitch (positivo = abajo), yaw (0 = este, 90 = norte), clima fijo.
LUGARES = {
    "grove": ((2495.0, -1740.0, 40.0), 18, 90, 0),        # Grove Street desde el sur, en alto (ExtraSunnyLA)
    "downtown": ((1330.0, -1520.0, 90.0), 8, 50, 0),      # Downtown Los Santos hacia el noreste, en alto
    "strip": ((2045.0, 880.0, 70.0), 8, 90, 11),          # The Strip (Las Venturas) hacia el norte (ExtraSunnyVegas)
}
HORAS = [("mediodia", 12, 0), ("atardecer", 19, 30), ("noche", 0, 0)]
CASOS = [(f"{l}_{h}", l, hh, mm) for l in LUGARES for (h, hh, mm) in HORAS]

solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")

os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"hora_clima_capturas_{proyecto}.log"), "w", encoding="utf-8")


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
STREAMER world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<STREAMER>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<TOD>().FirstOrDefault();
return $"escena {ok} en {t1} ms; streamer {(world == null ? "NO" : $"{world.Objects} objetos, {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms; hora y clima {(tod == null ? "NO" : $"{tod.Hour}:{tod.Minute:00} {tod.Weather}")}";
""".replace("STREAMER", STREAMER).replace("TOD", TOD)

CASO = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null ) player.UseCameraControls = false;
var cam = scene.Camera;
// sin el arma del jugador (viewmodel bajo la cámara) ni el HUD
foreach ( var r in cam.GameObject.GetComponentsInChildren<ModelRenderer>( true ) ) r.Enabled = false;
foreach ( var panel in scene.GetAllComponents<ScreenPanel>() ) panel.Enabled = false;
cam.WorldPosition = new Vector3( PX, PY, PZ ) * M;
cam.WorldRotation = Rotation.From( PITCH, YAW, 0 );
var tod = scene.GetAllComponents<TOD>().First();
tod.FreezeTime = true;
tod.Weather = (CLIMA_T)CLIMA;
tod.Hour = HORA;
tod.Minute = MINUTO;
var world = scene.GetAllComponents<STREAMER>().FirstOrDefault();
var quiet = 0;
for ( var i = 0; i < 240 && quiet < 4; i++ )
{
	await Task.Delay( 500 );
	quiet = world == null || world.Pending == 0 ? quiet + 1 : 0;
}
await Task.Delay( 1000 );
var s = tod.Sky;
var c = tod.TimeCycle.CurrentColours;
var w = tod.GameWeather;
return $"{tod.Clock.Hours:00}:{tod.Clock.Minutes:00} {w.OldWeatherType}->{w.NewWeatherType} cielo arriba {s.SkyTopR:0},{s.SkyTopG:0},{s.SkyTopB:0} horizonte {s.SkyBottomR:0},{s.SkyBottomG:0},{s.SkyBottomB:0} " +
	$"lejos {c.FarClip:0} niebla {c.FogStart:0} amb {c.AmbientRed:0.000},{c.AmbientGreen:0.000},{c.AmbientBlue:0.000} LightsMult {s.LightsMult:0.00} | streamer {(world == null ? "-" : $"{world.Objects} objetos, {world.Drawn} dibujados, {world.Pending} pedidos")} | cámara ZFar {cam.ZFar / M:0} m";
""".replace("STREAMER", STREAMER).replace("TOD", TOD).replace("CLIMA_T", CLIMA_T)

MATERIALES_FORK = r"""
var mount = Renderware.GTAMount.Find( "gtasa" );
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var materials = mount.GetType().GetProperty( "Materials", flags ).GetValue( mount );
var variants = (Dictionary<(string, string), Material>)materials.GetType().GetField( "Variants", flags ).GetValue( materials );
int sa, blend, noz, twoSided;
lock ( variants )
{
	var keys = variants.Keys.Select( k => k.Item2 ).Where( k => k.StartsWith( "gta_" ) ).ToList();
	sa = keys.Count;
	blend = keys.Count( k => k.Contains( "_blend" ) );
	noz = keys.Count( k => k.Contains( "_noz" ) );
	twoSided = keys.Count( k => k.Contains( "_2s" ) );
}
var shaders = Game.ActiveScene.GetAllComponents<ModelRenderer>().SelectMany( r => r.Model?.Materials ?? Enumerable.Empty<Material>() )
	.Select( m => m?.Shader?.ResourcePath ?? "null" ).GroupBy( x => x ).Select( g => $"{g.Key} x{g.Count()}" );
return $"materiales SA {sa} (mezcla {blend}, sin profundidad {noz}, dos caras {twoSided}); shaders en escena: {string.Join( ", ", shaders )}";
"""


mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    estaba = st.get("IsPlaying")
    if not estaba:
        out(mcp.tool("play_start"))
        time.sleep(15)
    # Sandbox puede tardar minutos en cargar (paquete recién actualizado): esperar a que haya jugador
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
    if proyecto == "fork":
        try:
            out("[materiales] " + run_cs(mcp, MATERIALES_FORK, "materiales"))
        except Exception as e:  # noqa: BLE001
            out(f"[materiales] ERROR {e}")

    for nombre, lugar, hora, minuto in CASOS:
        if solo and nombre not in solo:
            continue
        (px, py, pz), pitch, yaw, clima = LUGARES[lugar]
        code = (CASO.replace("PX", f"{px}f").replace("PY", f"{py}f").replace("PZ", f"{pz}f")
                .replace("PITCH", f"{pitch}f").replace("YAW", f"{yaw}f").replace("CLIMA", str(clima))
                .replace("HORA", str(hora)).replace("MINUTO", str(minuto)))
        try:
            r = run_cs(mcp, code, "caso")
            text, imgs = call_images(mcp, "camera_screenshot", {})
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] ERROR {e}")
            continue
        for k, data in enumerate(imgs):
            with open(os.path.join(OUT, f"{nombre}{'' if k == 0 else '_' + str(k)}.png"), "wb") as f:
                f.write(data)
        out(f"[{nombre}] {r} | {len(imgs)} imagen(es)")

    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("shader", "Shader", "World", "gtasa", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
