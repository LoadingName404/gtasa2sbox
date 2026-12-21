"""03j: shaders de RenderWare pasados a Slang. Abre el mapa del fork en el CLIENTE (sbox-cli --game facepunch.sandbox, como la
pantalla de mapas) o en el editor (--editor), mide la carga y saca la imagen real de la pantalla (comando `screenshot`, como F12)
en los puntos de la 03h, cada uno con su hora. Al final vuelca los avisos de la consola (shaders, errores).
Salida en extracted/capturas/03j_<nombre>/; registro en _scripts/sbox/logs/fork_slang_<nombre>.log.

Uso:  python -I _scripts/sbox/fork_slang_capturas.py [--nombre x] [--editor] [--solo p1,p2]"""
import glob, json, os, shutil, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
FORK = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare")
SBOX = os.environ.get("FACEPUNCH_ENGINE", r"C:\Program Files (x86)\Steam\steamapps\common\sbox")
SHOTS = os.path.join(SBOX, "screenshots")


def arg(nombre, defecto):
    return sys.argv[sys.argv.index(nombre) + 1] if nombre in sys.argv else defecto


editor = "--editor" in sys.argv
NOMBRE = arg("--nombre", "editor" if editor else "cliente")
SOLO = arg("--solo", "")
OUT = os.path.join(ROOT, "extracted", "capturas", "03j_" + NOMBRE)
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"fork_slang_{NOMBRE}.log"), "w", encoding="utf-8")

# (nombre, posición GTA en m, ángulos de vista: pitch (negativo = arriba), yaw (0 = +X este, -90 = sur), hora)
PUNTOS = [
    ("grove_palmeras", (2495.33, -1687.25, 14.0), (-25, 90), 12),
    ("grove_arboles", (2470.0, -1670.0, 16.0), (-5, 180), 12),
    ("puente_rio_reja", (2566.0, -1729.0, 13.5), (5, 0), 12),        # RiverBridge2_LAe (2583, -1732): a lo largo del puente
    ("puente_rio_lado", (2600.0, -1700.0, 7.0), (2, -110), 12),      # desde el cauce, el costado del puente
    ("niebla_chiliad", (-2340.0, -1620.0, 484.0), (-8, 60), 12),     # vista lejana: niebla en el horizonte
    ("cielo_sol", (2495.33, -1687.25, 14.0), (-35, -60), 12),        # el sol a mediodía, al sur
    ("cielo_atardecer", (2495.33, -1687.25, 14.0), (-8, -100), 19),  # el sol bajo, al oeste (2420, -1660 cae dentro de un arbusto)
    ("agua_costa", (400.0, -1840.0, 10.0), (8, -90), 12),            # Santa María: agua de SA
    ("agua_olas", (400.0, -1900.0, 4.0), (25, -90), 12),             # 03i: olas de cerca
    ("agua_mar", (400.0, -2200.0, 6.0), (2, -90), 12),               # 03i: mar abierto
    ("noche_grove", (2495.33, -1687.25, 14.0), (-5, 180), 0),        # prelight de noche, luces 2DFX, calle de Grove
]


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def pantalla(mcp, nombre):
    antes = set(glob.glob(os.path.join(SHOTS, "*.png")))
    r = run_cs(mcp, 'ConsoleSystem.Run( "screenshot" ); await Task.Delay( 1500 ); return "screenshot pedido";', "shot")
    for _ in range(20):
        nuevos = sorted(set(glob.glob(os.path.join(SHOTS, "*.png"))) - antes)
        if nuevos:
            time.sleep(1)
            shutil.copy(nuevos[-1], os.path.join(OUT, nombre + ".png"))
            return f"{r}: {os.path.basename(nuevos[-1])}"
        time.sleep(0.5)
    return f"{r}: sin archivo nuevo"


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = ABRIR;
var abierto = sw.ElapsedMilliseconds;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
// (no Shader.Load here: in the client it hung the main thread with the Slang surfaces, 03j)
return $"abierto {ok} en {abierto} ms; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados, {world.Pending} pedidos")} a los {sw.ElapsedMilliseconds} ms (2 s de espera incluidos)";
"""

IR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; }
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var pos = new Vector3( PX, PY, PZ ) * M;
if ( player != null )
{
	player.WorldPosition = pos;
	player.EyeAngles = new Angles( PITCH, YAW, 0 );
	if ( player.Body.IsValid() ) player.Body.Velocity = 0;
}
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
for ( var i = 0; i < 40; i++ )
{
	await Task.Delay( 250 );
	if ( player != null ) { player.WorldPosition = pos; player.EyeAngles = new Angles( PITCH, YAW, 0 ); }
	if ( i > 12 && world != null && world.Pending == 0 ) break;
}
await Task.Delay( 1500 );
var cam = scene.Camera;
return $"hora {tod?.Hour}; cámara {(cam == null ? "no" : $"en {cam.WorldPosition / M} m")}; mundo pedidos {world?.Pending}";
"""

# materiales de los renderers a menos de 60 m: shader, features de render y si son válidos
VOLCAR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var cam = scene.Camera;
var cuenta = new Dictionary<string, int>();
var ejemplos = new Dictionary<string, string>();
foreach ( var r in scene.GetAllComponents<ModelRenderer>() )
{
	if ( !r.Model.IsValid() || r.WorldPosition.Distance( cam.WorldPosition ) > 60 * M ) continue;
	foreach ( var m in r.Model.Materials )
	{
		if ( m == null ) continue;
		var sh = m.Shader;
		var clave = $"{(sh == null ? "null" : sh.ResourcePath)} b{m.GetFeature( "F_GTA_BUILDING" )} t{m.GetFeature( "F_TRANSLUCENT" )} a{m.GetFeature( "F_ALPHA_TEST" )} add{m.GetFeature( "F_ADDITIVE_BLEND" )} z{m.GetFeature( "F_WRITE_DEPTH" )} 2s{m.GetFeature( "F_RENDER_BACKFACES" )} válido {sh?.IsValid()}";
		cuenta[clave] = cuenta.GetValueOrDefault( clave ) + 1;
		ejemplos.TryAdd( clave, m.Name );
	}
}
return string.Join( "\n", cuenta.OrderByDescending( c => c.Value ).Select( c => $"  {c.Value,4} x {c.Key}  (p. ej. {ejemplos[c.Key]})" ) );
"""


mcp = sm.Mcp(["--project", os.path.join(FORK, ".sbproj")] if editor else ["--game", "facepunch.sandbox"], log)
try:
    t0 = time.time()
    if editor:
        st = sm.wait_compiled(mcp, log)
        out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "IsPlaying")}) + f" a los {time.time() - t0:.0f} s")
        if not st.get("IsPlaying"):
            out(mcp.tool("play_start"))
            time.sleep(20)
        abrir = 'true; await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default )'
    else:
        time.sleep(25)
        abrir = 'true; await MenuUtility.OpenGameAsync( "facepunch.sandbox", "mount://gtasa/maps/sanandreas.scene", new(), true, default )'
    t1 = time.time()
    out("[carga] " + run_cs(mcp, CARGA.replace("ABRIR", abrir), "carga") + f" (reloj: {time.time() - t1:.0f} s)")
    time.sleep(5)
    for nombre, (x, y, z), (p, yaw), hora in PUNTOS:
        if SOLO and nombre not in SOLO.split(","):
            continue
        code = (IR.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f")
                .replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f").replace("HORA", str(hora)))
        out(f"[{nombre}] " + run_cs(mcp, code, "ir"))
        out(f"  pantalla: {pantalla(mcp, nombre)}")
        if nombre in ("grove_arboles", "puente_rio_reja", "agua_costa", "agua_olas"):
            out(run_cs(mcp, VOLCAR, "volcar"))
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("renderware", "hader", "Exception", "rror", "Warn", "legacy"))]
    out(f"consola ({len(av)}):")
    for l in av[-80:]:
        out("  " + l[:400])
finally:
    mcp.close()
