"""03j: ¿qué cuelga el cliente con las superficies Slang? Abre Sandbox en su mapa por defecto (sin el mapa de GTA) y prueba
por pasos, cada uno con su captura de pantalla. Tiempo de espera de cada llamada: 150 s (si un paso cuelga el hilo
principal, sbox-cli se corta ahí).
Pasos (--pasos a,b,c; por defecto todos):
  material  crea un material con renderware.shader en código
  mallas    un triángulo con SimpleVertex por cada combinación de features (edificio, translúcido, sin z, aditivo, alfa)
  modelos   carga cada modelo de GTA (--modelos a,b) con Model.Load, uno por llamada, sin dibujarlo
  dibujar   dibuja delante de la cámara los modelos que cargaron
  cielo     el cielo de SA (renderware_sky.shader) en un SkyBox2D
  agua, hora, coronas, plantas, interiores   añade ese componente del fork a la escena
Salida en extracted/capturas/03j_aislar/; registro en _scripts/sbox/logs/fork_slang_aislar.log."""
import glob, os, shutil, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
SBOX = os.environ.get("FACEPUNCH_ENGINE", r"C:\Program Files (x86)\Steam\steamapps\common\sbox")
SHOTS = os.path.join(SBOX, "screenshots")
OUT = os.path.join(ROOT, "extracted", "capturas", "03j_aislar")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_slang_aislar.log"), "w", encoding="utf-8")
PASOS_PEDIDOS = sys.argv[sys.argv.index("--pasos") + 1].split(",") if "--pasos" in sys.argv else None
MODELOS = sys.argv[sys.argv.index("--modelos") + 1] if "--modelos" in sys.argv else "kmb_bags,veg_palm04,male01,infernus"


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
            shutil.copy(nuevos[-1], os.path.join(OUT, nombre + ".png"))
            return nombre + ".png"
        time.sleep(0.5)
    return "sin archivo"


DELANTE = r"""
var cam = Game.ActiveScene.Camera;
var pos = cam.WorldPosition + cam.WorldRotation.Forward.WithZ( 0 ).Normal * 300f;
"""

ABRIR = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
await MenuUtility.OpenGameAsync( "facepunch.sandbox", null, new(), true, default );
await Task.Delay( 8000 );
return $"abierto en {sw.ElapsedMilliseconds} ms; escena {Game.ActiveScene?.Name}";
"""

MATERIAL = r"""
var sw = System.Diagnostics.Stopwatch.StartNew();
var m = Material.Create( "t03j_a.vmat", "shaders/renderware.shader" );
m?.SetFeature( "F_RENDER_BACKFACES", 1 );
m?.Set( "Color", Texture.White );
return $"material {m?.Name} en {sw.ElapsedMilliseconds} ms; shader {m?.Shader?.ResourcePath}";
"""

MALLA = r"""
{
	var m = Material.Create( "t03j_NOMBRE.vmat", "shaders/renderware.shader" );
	CODIGO
	var mesh = new Mesh( m );
	var c = new Color32( 255, 255, 255, 200 );
	var v = new List<Renderware.SimpleVertex> {
		new() { Position = new Vector3( 0, 0, 0 ), Normal = Vector3.Up, Tangent = Vector3.Forward, Color = c, Night = 1 },
		new() { Position = new Vector3( 0, -100, 0 ), Normal = Vector3.Up, Tangent = Vector3.Forward, TexCoord = new Vector2( 1, 0 ), Color = c, Night = 1 },
		new() { Position = new Vector3( 0, 0, 100 ), Normal = Vector3.Up, Tangent = Vector3.Forward, TexCoord = new Vector2( 0, 1 ), Color = c, Night = 1 } };
	mesh.CreateVertexBuffer( v.Count, v );
	mesh.CreateIndexBuffer( 3, new List<int> { 0, 1, 2 } );
	mesh.Bounds = BBox.FromPoints( v.Select( x => x.Position ) );
	var go = new GameObject( true, "03j NOMBRE" );
	go.WorldPosition = pos + new Vector3( 0, OFF, 0 );
	go.AddComponent<ModelRenderer>().Model = Model.Builder.AddMesh( mesh ).Create();
}
"""
CASOS = [
    ("set_valores", 'm.Set( "g_vGtaMaterialColor", new Vector4( 1, 1, 1, 1 ) ); m.Set( "g_flGtaSurfAmbient", 1f ); m.Set( "g_nGtaLighting", 1 ); m.Set( "g_flGtaAlphaRef", 0.5f );', -200),
    ("edificio", 'm.SetFeature( "F_GTA_BUILDING", 1 );', -100),
    ("translucido", 'm.SetFeature( "F_TRANSLUCENT", 1 );', 0),
    ("sin_z", 'm.SetFeature( "F_WRITE_DEPTH", 0 );', 100),
    ("trans_sin_z", 'm.SetFeature( "F_TRANSLUCENT", 1 ); m.SetFeature( "F_WRITE_DEPTH", 0 ); m.SetFeature( "F_RENDER_BACKFACES", 1 );', 200),
    ("aditivo", 'm.SetFeature( "F_ADDITIVE_BLEND", 1 ); m.SetFeature( "F_WRITE_DEPTH", 0 );', 300),
    ("alfa", 'm.SetFeature( "F_ALPHA_TEST", 1 );', 400),
]
MALLAS = DELANTE + "".join(MALLA.replace("NOMBRE", n).replace("CODIGO", c).replace("OFF", str(o)) for n, c, o in CASOS) + \
    'await Task.Delay( 3000 ); return "mallas dibujadas";'

MODELO_CS = r"""
var sw = System.Diagnostics.Stopwatch.StartNew();
var model = Model.Load( "mount://gtasa/NOMBRE.dff.vmdl" );
var mats = string.Join( ",", model.Materials.Take( 4 ).Select( m => $"{m?.Name?.Split( '/' ).Last()} t{m?.GetFeature( "F_TRANSLUCENT" )}" ) );
return $"NOMBRE: {sw.ElapsedMilliseconds} ms válido {model.IsValid()} [{mats}]";
"""

DIBUJAR = DELANTE + r"""
int k = 0;
var sb = new System.Text.StringBuilder();
foreach ( var name in "LISTA".Split( ',' ) )
{
	var model = Model.Load( $"mount://gtasa/{name}.dff.vmdl" );
	var go = new GameObject( true, $"03j {name}" );
	go.WorldPosition = pos + new Vector3( 0, ( k++ - 1.5f ) * 150, 0 );
	go.AddComponent<ModelRenderer>().Model = model;
	sb.Append( $" {name}" );
	await Task.Delay( 1000 );
}
await Task.Delay( 3000 );
return "dibujados:" + sb;
""".replace("LISTA", MODELOS)

CIELO = r"""
var mount = Sandbox.Mounting.Directory.Get( "gtasa" ) as Renderware.GTAMount;
var mat = Renderware.SkyMaterial.Create( mount );
var sky = new GameObject( true, "03j cielo" ).AddComponent<SkyBox2D>();
sky.SkyMaterial = mat;
await Task.Delay( 4000 );
return $"cielo: material {mat?.Name} shader {mat?.Shader?.ResourcePath} válido {mat?.Shader?.IsValid()}";
"""


def componente(tipo):
    return r"""
var go = new GameObject( true, "03j TIPO" );
var sw = System.Diagnostics.Stopwatch.StartNew();
go.AddComponent<Renderware.TIPO>();
await Task.Delay( 4000 );
return $"TIPO añadido en {sw.ElapsedMilliseconds} ms (4 s de espera incluidos)";
""".replace("TIPO", tipo)

ESCENA = r"""
var sw = System.Diagnostics.Stopwatch.StartNew();
await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
var t = sw.ElapsedMilliseconds;
await Task.Delay( 10000 );
var world = Game.ActiveScene?.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
return $"escena cambiada en {t} ms; mundo {world?.Objects} objetos, {world?.Drawn} dibujados";
"""

GROVE = r"""
const float M = 39.3701f;
var posGta = new Vector3( 2495.33f, -1687.25f, 14f );
var player = Game.ActiveScene.GetAllComponents<PlayerController>().FirstOrDefault();
if ( player != null ) { player.WorldPosition = posGta * M; player.EyeAngles = new Angles( -5, 90, 0 ); if ( player.Body.IsValid() ) player.Body.Velocity = 0; }
var go = new GameObject( true, "03j mundo grove" );
var w = go.AddComponent<Renderware.WorldStreamer>();
w.SpawnGta = posGta;
for ( var i = 0; i < 60; i++ )
{
	await Task.Delay( 500 );
	if ( player != null ) { player.WorldPosition = posGta * M; if ( player.Body.IsValid() ) player.Body.Velocity = 0; }
}
return $"mundo en Grove: {w.Objects} objetos, {w.Drawn} dibujados, {w.Pending} pedidos";
"""

SONIDO = r"""
var sb = new System.Text.StringBuilder();
foreach ( var name in new[] { "city", "water" } )
{
	var sw = System.Diagnostics.Stopwatch.StartNew();
	var file = SoundFile.Load( $"mount://gtasa/audio/{name}.wav.vsnd" );
	sb.Append( $" {name}: {sw.ElapsedMilliseconds} ms válido {file?.IsValid()};" );
	if ( file is null || !file.IsValid() ) continue;
	var ev = new SoundEvent { Sounds = [file], Volume = 0.5f, DistanceAttenuation = name == "water", OcclusionEnabled = false, ReverbEnabled = false, AirAbsorption = false,
		EmbeddedResource = new Sandbox.Resources.EmbeddedResource { ResourceCompiler = "embed" } };
	var go = new GameObject( true, $"03j {name}" );
	if ( name == "city" ) { var p = go.AddComponent<SoundPointComponent>(); p.SoundEvent = ev; p.PlayOnStart = true; p.SoundOverride = true; p.Force2d = true; }
	else for ( int i = 0; i < 200; i++ ) { var c = new GameObject( go, true, "w" ) { WorldPosition = new Vector3( i * 3000, 0, 0 ) }; var b = c.AddComponent<SoundBoxComponent>(); b.Scale = new Vector3( 2000, 2000, 80 ); b.SoundEvent = ev; b.PlayOnStart = true; }
	await Task.Delay( 3000 );
	sb.Append( " sonando;" );
}
return sb.ToString();
"""

PASOS = [("material", MATERIAL), ("mallas", MALLAS), *[("modelo_" + n, MODELO_CS.replace("NOMBRE", n)) for n in MODELOS.split(",")], ("dibujar", DIBUJAR), ("cielo", CIELO), ("agua", componente("WaterSurface")), ("hora", componente("TimeOfDay")), ("coronas", componente("Coronas")), ("plantas", componente("Plants")), ("interiores", componente("Interiors")), ("escena", ESCENA), ("sonido", SONIDO), ("grove", GROVE), ("mundo", componente("WorldStreamer").replace("Task.Delay( 4000 )", "Task.Delay( 30000 )").replace("4 s de espera", "30 s de espera"))]

mcp = sm.Mcp(["--game", "facepunch.sandbox"], log, request_timeout=150)
try:
    time.sleep(25)
    out("[abrir] " + run_cs(mcp, ABRIR, "abrir"))
    # con --pasos, en el orden pedido ("modelos" son todos los modelo_*)
    orden = PASOS if not PASOS_PEDIDOS else [p for n in PASOS_PEDIDOS for p in PASOS if p[0] == n or (n == "modelos" and p[0].startswith("modelo_"))]
    for nombre, code in orden:
        t = time.time()
        out(f"[{nombre}] " + run_cs(mcp, code, nombre) + f" ({time.time() - t:.0f} s)")
        out(f"  pantalla: {pantalla(mcp, nombre)}")
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(k in l for k in ("renderware", "hader", "Exception", "rror", "Warn", "03j"))
          and "quality profile" not in l]
    out(f"consola ({len(av)}):")
    for l in av[-60:]:
        out("  " + l[:400])
finally:
    mcp.close()
