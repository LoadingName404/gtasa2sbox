"""Tarea 03e: depuración del salpicado de las hojas (vegetación con alfa) en el fork. Abre el editor del fork, carga San
Andreas y fotografía las palmeras de Grove Street de cerca (FOV estrecho) cambiando en caliente parámetros de los
materiales SA de su textura. Capturas en extracted/capturas/03e_debug/ (no se versiona).

Uso:  python -I _scripts/sbox/fork_palmeras_debug.py [--textura planta256]"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03e_debug")
TMP = os.path.join(OUT, "_tmp")
textura = sys.argv[sys.argv.index("--textura") + 1] if "--textura" in sys.argv else "planta256"
os.makedirs(TMP, exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_palmeras_debug.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def captura(mcp, nombre):
    res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {}})
    imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
    if imgs:
        with open(os.path.join(OUT, nombre + ".png"), "wb") as f:
            f.write(imgs[0])
    return len(imgs)


LISTO = r"""
var scene = Game.ActiveScene;
if ( scene == null ) return "sin escena";
return scene.GetAllComponents<PlayerController>().Any() ? "listo" : "esperando";
"""

CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
return $"escena {ok}, streamer {world?.Objects} objetos";
"""

# cámara: la vista de grove_* de hora_clima_capturas.py, con FOV estrecho sobre las palmeras del fondo
CAMARA = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null ) player.UseCameraControls = false;
var cam = scene.Camera;
cam.WorldPosition = new Vector3( 2495f, -1740f, 40f ) * M;
cam.WorldRotation = Rotation.From( -3f, 88f, 0 );
cam.FieldOfView = 18f;
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().First();
tod.FreezeTime = true;
tod.Weather = Renderware.WeatherChoice.ExtraSunnyLA;
tod.Hour = HORA;
tod.Minute = 0;
await Task.Delay( 3000 );
return $"{tod.Clock.Hours}:00";
"""

# lista y cambia los materiales SA de la textura (por nombre de variante)
MATERIALES = r"""
var mount = Renderware.GTAMount.Find( "gtasa" );
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var materials = mount.GetType().GetProperty( "Materials", flags ).GetValue( mount );
var variants = (Dictionary<(string, string), Material>)materials.GetType().GetField( "Variants", flags ).GetValue( materials );
List<(string, Material)> mine;
lock ( variants )
	mine = variants.Where( v => v.Key.Item1.Contains( "/TEXTURA." ) && v.Key.Item2.StartsWith( "gta_" ) ).Select( v => (v.Key.Item1 + " " + v.Key.Item2, v.Value) ).ToList();
foreach ( var (name, m) in mine )
{
	CAMBIO
}
await Task.Delay( 1500 );
return string.Join( "; ", mine.Select( x => x.Item1 ) );
"""

CASOS = [
    ("fondo_rojo", 'Game.ActiveScene.Camera.BackgroundColor = Color.Red;'),
] if "--fondo" in sys.argv else [
    ("tal_cual", ""),
    ("ref_250", 'm.Set( "g_flGtaAlphaRef", 250f / 255f );'),
    ("luz_0", 'm.Set( "g_nGtaLighting", 0 ); m.Set( "g_flGtaAlphaRef", 140f / 255f );'),
    ("sin_mezcla", 'm.Set( "g_nGtaLighting", 1 ); m.SetFeature( "F_ALPHA_BLEND", 0 );'),
    ("una_cara", 'm.SetFeature( "F_ALPHA_BLEND", 1 ); m.SetFeature( "F_GTA_TWO_SIDED", 0 );'),
]

SONDA = r"""
var mount = Renderware.GTAMount.Find( "gtasa" );
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
var materials = mount.GetType().GetProperty( "Materials", flags ).GetValue( mount );
var variants = (Dictionary<(string, string), Material>)materials.GetType().GetField( "Variants", flags ).GetValue( materials );
List<Material> mine;
lock ( variants )
	mine = variants.Where( v => v.Key.Item1.Contains( "/TEXTURA." ) ).Select( v => v.Value ).ToList();
string Describe( object o, int depth )
{
	if ( o == null || depth > 2 ) return "";
	var sb = new System.Text.StringBuilder();
	foreach ( var f in o.GetType().GetFields( flags ) )
	{
		object v; try { v = f.GetValue( o ); } catch { continue; }
		if ( v == null ) continue;
		var tn = v.GetType().FullName ?? "";
		if ( tn.StartsWith( "Borealis" ) && !v.GetType().IsEnum )
		{
			var t = v.GetType();
			foreach ( var pn in new[] { "IsTranslucent", "IsAlphaTest", "FellBack", "DrawsTwoSided", "Name" } )
			{
				var pi = t.GetProperty( pn, flags );
				if ( pi != null ) { try { sb.Append( $" {f.Name}.{pn}={pi.GetValue( v )}" ); } catch ( Exception e ) { sb.Append( $" {f.Name}.{pn}=!{e.GetType().Name}" ); } }
			}
			if ( depth < 1 ) sb.Append( Describe( v, depth + 1 ) );
		}
	}
	return sb.ToString();
}
var outp = new List<string>();
void Tree( object o, string path, int depth, HashSet<object> seen )
{
	if ( o == null || depth > 3 || !seen.Add( o ) ) return;
	var t = o.GetType();
	if ( t.IsPrimitive || t.IsEnum || o is string ) return;
	foreach ( var f in t.GetFields( flags ) )
	{
		object v; try { v = f.GetValue( o ); } catch { continue; }
		var tn = f.FieldType.FullName ?? f.FieldType.Name;
		if ( tn.Contains( "Borealis" ) || tn.Contains( "Native" ) || tn.Contains( "IMaterial" ) || depth == 0 )
			outp.Add( $"{path}.{f.Name} : {tn} = {(v == null ? "null" : v.GetType().FullName)}" );
		foreach ( var pn in new[] { "IsTranslucent", "IsAlphaTest", "FellBack" } )
		{
			var pi = v?.GetType().GetProperty( pn, flags );
			if ( pi != null ) { try { outp.Add( $"   {path}.{f.Name}.{pn}={pi.GetValue( v )}" ); } catch ( Exception e ) { outp.Add( $"   {pn}=!{e.Message}" ); } }
		}
		if ( v != null && !(v is System.Collections.IEnumerable) && (tn.Contains( "Borealis" ) || tn.Contains( "Native" ) || tn.Contains( "Sandbox" )) )
			Tree( v, path + "." + f.Name, depth + 1, seen );
	}
}
foreach ( var m in mine ) Tree( m, "m", 0, new HashSet<object>( ReferenceEqualityComparer.Instance ) );
foreach ( var m in mine )
{
	outp.Add( m.Name + " B=" + m.GetFeature( "F_GTA_BUILDING" ) + " A=" + m.GetFeature( "F_ALPHA_BLEND" ) + Describe( m, 0 ) );
	CAMBIO
	await Task.Delay( 2000 );
	outp.Add( "  despues B=" + m.GetFeature( "F_GTA_BUILDING" ) + Describe( m, 0 ) );
}
return string.Join( " || ", outp );
"""

mcp = sm.Mcp(["--project", PROJ], log)
try:
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    if not st.get("IsPlaying"):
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
    out("[carga] " + run_cs(mcp, CARGA, "carga"))
    if "--sonda" in sys.argv:
        out("[camara] " + run_cs(mcp, CAMARA.replace("HORA", "0"), "camara"))
        out("[sonda] " + run_cs(mcp, SONDA.replace("TEXTURA", textura).replace("CAMBIO", 'm.SetFeature( "F_GTA_BUILDING", 0 );'), "sonda"))
    for hora in (() if "--sonda" in sys.argv else (0,) if "--fondo" in sys.argv else (12, 0)):
        out(f"[hora {hora}] " + run_cs(mcp, CAMARA.replace("HORA", str(hora)), "camara"))
        for nombre, cambio in CASOS:
            try:
                r = run_cs(mcp, MATERIALES.replace("TEXTURA", textura).replace("CAMBIO", cambio), "materiales")
                n = captura(mcp, f"{hora:02d}_{nombre}")
                out(f"  [{nombre}] {n} imagen(es) | {r}")
            except Exception as e:  # noqa: BLE001
                out(f"  [{nombre}] ERROR {e}")
        # deja los materiales como estaban para la otra hora
        run_cs(mcp, MATERIALES.replace("TEXTURA", textura).replace("CAMBIO", 'm.SetFeature( "F_GTA_TWO_SIDED", 1 ); m.Set( "g_flGtaAlphaRef", 100f / 255f );'), "materiales")
    out(mcp.tool("play_stop"))
finally:
    mcp.close()
