"""04f: iluminación dinámica entre el mapa, el jugador y los props, en el fork (rama renderware de Facepunch/sbox-mounts).

En el editor (Play, Sandbox como juego padre) o en el cliente (--cliente), abre el mapa de San Andreas y, en cada punto y hora:
  - vuelca las luces de la escena (tipo, color, sombras, radio) y los valores del timecyc (Amb, Amb_Obj, Illumination, LightsMult);
  - cuenta los renderers del mapa por tipo de sombra (si los edificios proyectan sombra);
  - pone delante de la cámara una esfera blanca (models/dev/sphere.vmdl con materials/default/white.vmat: un prop de Sandbox) y
    un ped de GTA (male01), saca la imagen de la pantalla (comando `screenshot`) y mide el color de la esfera del lado del sol, del
    lado contrario y arriba, contra lo que daría el juego con el timecyc del momento para un objeto blanco sin prelight
    (CRenderer::SetupLightingForEntity: (Amb_Obj + Illumination * N.L) * LightsMult, en gamma) y contra el suelo de al lado;
  - de noche, enciende la linterna del jugador (PlayerFlashlight de Sandbox) y mide el centro de la pantalla con y sin ella.
Salida en extracted/capturas/04f_<nombre>/; registro en _scripts/sbox/logs/fork_iluminacion_<nombre>.log.

Después de los cambios de la 04f, el valor del juego lleva el multiplicador de la entidad (TimeOfDay.EntityLighting, de la luz
de la colisión bajo la cámara) y se vuelcan los atributos nuevos del shader de edificios y las luces puntuales de Coronas.
--sombras prende las sombras del sol (TimeOfDay.SunShadows).
--remontar sale de Play y desmonta gtasa antes de empezar (materiales del shader nuevo, sin cerrar el editor).

Uso:  python -I _scripts/sbox/fork_iluminacion.py [--nombre antes] [--cliente] [--solo p1,p2] [--remontar]"""
import glob, json, os, shutil, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402
from png_diff import leer_png  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
FORK = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare")
SBOX = os.environ.get("FACEPUNCH_ENGINE", r"C:\Program Files (x86)\Steam\steamapps\common\sbox")
SHOTS = os.path.join(SBOX, "screenshots")


def arg(nombre, defecto):
    return sys.argv[sys.argv.index(nombre) + 1] if nombre in sys.argv else defecto


cliente = "--cliente" in sys.argv
NOMBRE = arg("--nombre", "antes")
SOLO = arg("--solo", "")
OUT = os.path.join(ROOT, "extracted", "capturas", "04f_" + NOMBRE)
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", f"fork_iluminacion_{NOMBRE}.log"), "w", encoding="utf-8")

# (nombre, posición GTA en m, pitch (positivo = abajo), yaw (0 = +X este, 90 = norte), hora)
PUNTOS = [
    ("grove_dia", (2495.33, -1687.25, 14.0), (12, 180), 12),
    ("grove_tarde", (2495.33, -1687.25, 14.0), (12, 180), 19),
    ("grove_noche", (2495.33, -1687.25, 14.0), (12, 180), 0),
    ("farola_noche", (2470.0, -1660.0, 14.0), (12, 0), 23),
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
    run_cs(mcp, 'ConsoleSystem.Run( "screenshot" ); await Task.Delay( 1500 ); return "ok";', "shot")
    for _ in range(20):
        nuevos = sorted(set(glob.glob(os.path.join(SHOTS, "*.png"))) - antes)
        if nuevos:
            time.sleep(1)
            destino = os.path.join(OUT, nombre + ".png")
            shutil.copy(nuevos[-1], destino)
            return destino
        time.sleep(0.5)
    return None


def pixel(img, x, y, r=2):
    w, h, bpp, data = img
    acc, n = [0, 0, 0], 0
    for yy in range(int(y) - r, int(y) + r + 1):
        for xx in range(int(x) - r, int(x) + r + 1):
            if 0 <= xx < w and 0 <= yy < h:
                i = (yy * w + xx) * bpp
                for c in range(3):
                    acc[c] += data[i + c]
                n += 1
    return tuple(round(a / max(n, 1)) for a in acc)


CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = ABRIR;
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
return $"abierto {ok}; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados")} a los {sw.ElapsedMilliseconds} ms";
"""

# Mueve al jugador, fija la hora, espera al streamer y pone la esfera blanca y el ped delante de la cámara.
IR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = HORA; tod.Minute = 0; tod.FreezeTime = true; tod.Weather = Renderware.WeatherChoice.ExtraSunnyLA; tod.SunShadows = SOMBRAS; }
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var pos = new Vector3( PX, PY, PZ ) * M;
var angles = new Angles( PITCH, YAW, 0 );
void Place() { if ( player == null ) return; player.WorldPosition = pos; player.EyeAngles = angles; if ( player.Body.IsValid() ) player.Body.Velocity = 0; }
Place();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
for ( var i = 0; i < 40; i++ )
{
	await Task.Delay( 250 );
	Place();
	if ( i > 12 && world != null && world.Pending == 0 ) break;
}

foreach ( var old in scene.GetAllObjects( false ).Where( g => g.Name.StartsWith( "04f " ) ).ToList() ) old.Destroy();

var cam = scene.Camera;
var fwd = cam.WorldRotation.Forward.WithZ( 0 ).Normal;
var right = cam.WorldRotation.Right.WithZ( 0 ).Normal;
Vector3 Ground( Vector3 at )
{
	var tr = scene.Trace.Ray( at + Vector3.Up * 3 * M, at - Vector3.Up * 6 * M ).IgnoreDynamic().Run();
	return tr.Hit ? tr.HitPosition : at;
}

// a white sphere 1 m across, 4 m ahead and a little left, resting on the ground
var sphereGo = new GameObject( true, "04f sphere" );
var sphere = sphereGo.AddComponent<ModelRenderer>();
sphere.Model = Model.Sphere;
sphere.MaterialOverride = Material.Load( "materials/default/white.vmat" );
var size = Model.Sphere.Bounds.Size.x;
var scale = 1f * M / size;
sphereGo.WorldScale = scale;
var basePos = Ground( cam.WorldPosition + fwd * 4 * M - right * 0.8f * M );
sphereGo.WorldPosition = basePos + Vector3.Up * 0.5f * M;

// a GTA ped (renderware.shader without GtaBuilding), 4 m ahead and a little right
var pedGo = new GameObject( true, "04f ped" );
var ped = pedGo.AddComponent<SkinnedModelRenderer>();
ped.Model = Model.Load( "mount://gtasa/male01.dff.vmdl" );
pedGo.WorldPosition = Ground( cam.WorldPosition + fwd * 4 * M + right * 0.9f * M );
pedGo.WorldRotation = Rotation.LookAt( -fwd );

await Task.Delay( 1500 );
return $"hora {tod?.Hour}:{tod?.Minute:00}; cámara en {cam.WorldPosition / M} m; esfera {sphere.Model.IsValid()} ({size:0.#} u, escala {scale:0.###}); ped {ped.Model?.IsValid()}; pedidos {world?.Pending}";
"""

# Luces de la escena, valores del timecyc y sombras de los renderers del mapa.
VOLCAR = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var sb = new System.Text.StringBuilder();
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
var c = tod?.TimeCycle?.CurrentColours;
if ( c != null )
	sb.AppendLine( $"  timecyc: Amb {c.AmbientRed:0.###} {c.AmbientGreen:0.###} {c.AmbientBlue:0.###}; Amb_Obj {c.AmbientRedObj:0.###} {c.AmbientGreenObj:0.###} {c.AmbientBlueObj:0.###}; Illumination {c.Illumination:0.###}; LightsMult {tod.Sky.LightsMult:0.###}; DNBalance {Renderware.WorldLighting.DayNightBalance( tod.Clock.MinutesToday ):0.##}" );
foreach ( var l in scene.GetAllComponents<Light>() )
{
	var extra = l switch
	{
		PointLight p => $" radio {p.Radius / M:0.#} m, aten. {p.Attenuation:0.##}",
		SpotLight s => $" radio {s.Radius / M:0.#} m, cono {s.ConeOuter:0.#}°",
		DirectionalLight d => $" dir {d.WorldRotation.Forward}",
		_ => ""
	};
	sb.AppendLine( $"  {l.GetType().Name} '{l.GameObject.Name}' activa {l.Enabled && l.GameObject.Active} color {l.LightColor} sombras {l.Shadows}{extra}" );
}
foreach ( var a in scene.GetAllComponents<AmbientLight>() )
	sb.AppendLine( $"  AmbientLight activa {a.Enabled && a.GameObject.Active} color {a.Color}" );
foreach ( var s in scene.GetAllComponents<SkyBox2D>() )
	sb.AppendLine( $"  SkyBox2D activa {s.Enabled} indirecta {s.SkyIndirectLighting}" );
sb.AppendLine( $"  sondas: {scene.GetAllComponents<EnvmapProbe>().Count()} envmap, {scene.GetAllComponents<IndirectLightVolume>().Count()} volúmenes de luz indirecta" );

var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
var tipos = new Dictionary<string, int>();
if ( world != null )
{
	foreach ( var r in world.GameObject.GetComponentsInChildren<ModelRenderer>( true ) )
	{
		var k = $"{r.RenderType}";
		tipos[k] = tipos.GetValueOrDefault( k ) + 1;
	}
}
sb.AppendLine( "  renderers del mapa por sombra: " + string.Join( ", ", tipos.Select( t => $"{t.Key} {t.Value}" ) ) );
var attrs = scene.RenderAttributes;
sb.AppendLine( $"  atributos: GtaAmbient {attrs.GetVector( "GtaAmbient" )} GtaAmbientObj {attrs.GetVector( "GtaAmbientObj" )} GtaDirectional {attrs.GetVector( "GtaDirectional" )} GtaObjectLightMult {attrs.GetFloat( "GtaObjectLightMult" )} GtaDynamicLightsOff {attrs.GetFloat( "GtaDynamicLightsOff" )}" );
var cor = scene.GetAllComponents<Renderware.Coronas>().FirstOrDefault();
sb.Append( $"  entidades: brillo de contacto {tod?.ContactSurfaceBrightness:0.###}, multiplicador {tod?.EntityLighting:0.###}; coronas: {cor?.PointLightsOn} luces puntuales, {cor?.LightsOn} 2dfx prendidas, {cor?.Milliseconds:0.00} ms" );
return sb.ToString();
"""

# Píxeles de la esfera (lado del sol, contrario, arriba), del suelo junto a ella y lo que daría el juego, en coordenadas de pantalla.
SONDAS = r"""
const float M = 39.3701f;
var scene = Game.ActiveScene;
var cam = scene.Camera;
var sphere = scene.GetAllObjects( false ).FirstOrDefault( g => g.Name == "04f sphere" );
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( sphere == null || tod == null ) return "{}";
var c = tod.TimeCycle.CurrentColours;
var mult = tod.Sky.LightsMult;
float a = -3f * MathF.PI / 4f, b = MathF.PI / 4f;
var toSun = new Vector3( MathF.Cos( a ) * MathF.Cos( b ), MathF.Sin( a ) * MathF.Cos( b ), MathF.Sin( b ) ).Normal;
var center = sphere.WorldPosition;
var r = 0.5f * M;
var toCam = (cam.WorldPosition - center).Normal;
// normals that face the camera: the sun side (towards the sun, turned to the camera), the other side, and the top
Vector3 Facing( Vector3 n ) { var v = (n + toCam * 1.2f).Normal; return v; }
var points = new Dictionary<string, Vector3>
{
	["sol"] = Facing( toSun ),
	["sombra"] = Facing( -toSun.WithZ( 0 ).Normal ),
	["arriba"] = Facing( Vector3.Up ),
};
var res = new Dictionary<string, object>();
res["pantalla"] = new[] { Screen.Width, Screen.Height };
var m = tod.EntityLighting;
float GameValue( float amb, float ndl ) => MathF.Min( 1f, (amb + c.Illumination * 0.99609375f * MathF.Max( 0f, ndl )) * mult * m ) * 255f;
foreach ( var (k, n) in points )
{
	var p = center + n * r;
	var s = cam.PointToScreenPixels( p );
	var ndl = Vector3.Dot( n, toSun );
	res[k] = new { x = s.x, y = s.y, ndl, juego = new[] { GameValue( c.AmbientRedObj, ndl ), GameValue( c.AmbientGreenObj, ndl ), GameValue( c.AmbientBlueObj, ndl ) } };
}
var fwd = cam.WorldRotation.Forward.WithZ( 0 ).Normal;
var right = cam.WorldRotation.Right.WithZ( 0 ).Normal;
var g = center - Vector3.Up * 0.5f * M - right * 1.2f * M;
var gs = cam.PointToScreenPixels( g );
res["suelo"] = new { x = gs.x, y = gs.y };
res["centro"] = new { x = Screen.Width / 2, y = Screen.Height / 2 };
return System.Text.Json.JsonSerializer.Serialize( res );
"""

LINTERNA = r"""
var scene = Game.ActiveScene;
var fl = scene.GetAllComponents<Component>().FirstOrDefault( c => c.GetType().Name == "PlayerFlashlight" );
if ( fl == null ) return "sin PlayerFlashlight";
var prop = fl.GetType().GetProperty( "IsOn" );
prop.SetValue( fl, ESTADO );
var light = fl.GetType().GetProperty( "Light" ).GetValue( fl ) as Light;
var fill = fl.GetType().GetProperty( "FillLight" ).GetValue( fl ) as Light;
if ( light.IsValid() ) light.Enabled = ESTADO;
if ( fill.IsValid() ) fill.Enabled = ESTADO;
await Task.Delay( 800 );
return $"linterna {(ESTADO ? "encendida" : "apagada")}: {light?.GetType().Name} {light?.LightColor} sombras {light?.Shadows}; relleno {fill?.LightColor}";
"""

LIMPIAR = r"""
foreach ( var old in Game.ActiveScene.GetAllObjects( false ).Where( g => g.Name.StartsWith( "04f " ) ).ToList() ) old.Destroy();
return "limpio";
"""


def medir(mcp, nombre, png):
    sondas = json.loads(run_cs(mcp, SONDAS, "sondas") or "{}")
    if not sondas or not png:
        out("  sin sondas")
        return
    img = leer_png(png)
    sx = img[0] / sondas["pantalla"][0]
    sy = img[1] / sondas["pantalla"][1]
    for k in ("sol", "sombra", "arriba"):
        s = sondas[k]
        px = pixel(img, s["x"] * sx, s["y"] * sy)
        juego = tuple(round(v) for v in s["juego"])
        out(f"  esfera {k:6} (N.L {s['ndl']:+.2f}): s&box {px}  juego {juego}")
    g = sondas["suelo"]
    out(f"  suelo junto a la esfera: {pixel(img, g['x'] * sx, g['y'] * sy)}")
    return img, sondas, sx, sy


mcp = sm.Mcp(["--game", "facepunch.sandbox"] if cliente else ["--project", os.path.join(FORK, ".sbproj")], log)
try:
    if cliente:
        time.sleep(25)
        abrir = 'true; await MenuUtility.OpenGameAsync( "facepunch.sandbox", "mount://gtasa/maps/sanandreas.scene", new(), true, default )'
    else:
        st = sm.wait_compiled(mcp, log)
        out("status: " + json.dumps({k: st.get(k) for k in ("LastCompileSucceeded", "IsPlaying")}))
        if "--remontar" in sys.argv:
            if st.get("IsPlaying"):
                out(mcp.tool("play_stop"))
                time.sleep(5)
            # (el comando `unmount` está protegido: el método interno por reflexión, solo para pruebas)
            out(run_cs(mcp, 'var m = typeof( Sandbox.Mounting.Directory ).GetMethod( "SetMountState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static ); await (Task)m.Invoke( null, new object[] { "gtasa", false, false } ); await Task.Delay( 3000 ); return $"montado: {Sandbox.Mounting.Directory.Get( "gtasa" )?.IsMounted}";', "unmount"))
            st = {"IsPlaying": False}
        if not st.get("IsPlaying"):
            out(mcp.tool("play_start"))
            time.sleep(20)
        abrir = 'true; await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default )'
    escena = run_cs(mcp, 'return Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().Any() == true ? "ya" : "no";', "escena")
    if escena != "ya":
        out("[carga] " + run_cs(mcp, CARGA.replace("ABRIR", abrir), "carga"))
        time.sleep(5)
    for nombre, (x, y, z), (p, yaw), hora in PUNTOS:
        if SOLO and nombre not in SOLO.split(","):
            continue
        code = (IR.replace("PX", f"{x}f").replace("PY", f"{y}f").replace("PZ", f"{z}f")
                .replace("PITCH", f"{p}f").replace("YAW", f"{yaw}f").replace("HORA", str(hora)).replace("SOMBRAS", "true" if "--sombras" in sys.argv else "false"))
        out(f"[{nombre}] " + run_cs(mcp, code, "ir"))
        out(run_cs(mcp, VOLCAR, "volcar"))
        png = pantalla(mcp, nombre)
        r = medir(mcp, nombre, png)
        if hora >= 20 or hora < 6:
            out("  " + run_cs(mcp, LINTERNA.replace("ESTADO", "true"), "linterna"))
            png2 = pantalla(mcp, nombre + "_linterna")
            if r and png2:
                img, sondas, sx, sy = r
                img2 = leer_png(png2)
                cx, cy = sondas["centro"]["x"] * sx, sondas["centro"]["y"] * sy
                g = sondas["suelo"]
                out(f"  centro de la pantalla: sin linterna {pixel(img, cx, cy, 4)}  con linterna {pixel(img2, cx, cy, 4)}")
                out(f"  suelo junto a la esfera: sin {pixel(img, g['x'] * sx, g['y'] * sy)}  con {pixel(img2, g['x'] * sx, g['y'] * sy)}")
                s = sondas["sombra"]
                out(f"  esfera (lado sin sol): sin {pixel(img, s['x'] * sx, s['y'] * sy)}  con {pixel(img2, s['x'] * sx, s['y'] * sy)}")
            out("  " + run_cs(mcp, LINTERNA.replace("ESTADO", "false"), "linterna"))
    out(run_cs(mcp, LIMPIAR, "limpiar"))
finally:
    mcp.close()
