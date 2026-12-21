"""Prueba de la 04d (colisión del mapa entero y caídas) con el fork en el editor de s&box, en Play.

Abre (o se conecta a) el editor con sbox-mounts\\RenderWare\\.sbproj, entra en Play (Sandbox), cambia a
mount://gtasa/maps/sanandreas.scene y espera al streamer y a Renderware.WorldCollision. Después, con la cámara en Grove Street:
- costo: tiempos de armado, archivos, instancias, formas, memoria, física y cuadro con y sin la colisión;
- suelo lejos de la cámara (Las Venturas, San Fierro, Chiliad) y su superficie del juego (CollisionSurfaces.FromTrace);
- un cuerpo suelto en Las Venturas (donde el streamer no cargó nada) que no cae;
- un cuerpo en mar abierto que cae y WorldCollision borra (z <= -100);
- el jugador debajo del mapa, que vuelve al suelo.
Log en _scripts/sbox/logs/fork_colision_red.log y capturas en extracted/capturas/04d/ (no se versionan).

Uso:  python -I _scripts/sbox/fork_colision_red.py"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "04d")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_colision_red.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def run_cs(mcp, code, nombre):
    path = os.path.join(TMP, nombre + ".cs")
    with open(path, "w", encoding="utf-8") as f:
        f.write(PRELUDE + code)
    return mcp.tool("run_csharp", {"path": path.replace("\\", "/")}).strip()


def shot(mcp, nombre):
    try:
        res = mcp.request("tools/call", {"name": "camera_screenshot", "arguments": {}})
        imgs = [base64.b64decode(c["data"]) for c in (res or {}).get("content", []) if c.get("type") == "image"]
        if imgs:
            with open(os.path.join(OUT, nombre + ".png"), "wb") as f:
                f.write(imgs[0])
    except Exception as e:  # noqa: BLE001
        out(f"  captura: ERROR {e}")


LISTO = r"""
var active = Game.ActiveScene;
if ( active == null ) return "sin escena";
return active.GetAllComponents<PlayerController>().Any() ? $"listo: {active.Name}" : $"esperando ({active.Name})";
"""

PRELUDE = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var col = scene.GetAllComponents<Renderware.WorldCollision>().FirstOrDefault();
var world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
Vector3 G( float x, float y, float z ) => new Vector3( x, y, z ) * M;
string Mem() => $"proceso {Sandbox.Diagnostics.PerformanceStats.ApproximateProcessMemoryUsage / 1048576} MiB, heap {System.GC.GetTotalMemory( false ) / 1048576} MiB";
float Avg( Sandbox.Diagnostics.PerformanceStats.Timings t, int n ) { var h = t.History.TakeLast( n ).ToList(); return h.Count == 0 ? 0 : h.Average( f => f.TotalMs ); }
"""

CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var mem0 = Mem();
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	scene = Game.ActiveScene;
	world = scene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	col = scene.GetAllComponents<Renderware.WorldCollision>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 && col != null && col.Loaded ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = scene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
await Task.Delay( 3000 );
return $"cambio de escena {ok} en {sw.ElapsedMilliseconds} ms; memoria antes: {mem0}; después: {Mem()}\n" +
	$"  colisión: {(col == null ? "no está" : $"{col.Loaded}, {col.Archives} archivos, {col.Instances} instancias, {col.Models} modelos, {col.Shapes} formas; mallas {col.MeshMilliseconds:0} ms, modelos {col.ModelMilliseconds:0} ms, colisionadores {col.ColliderMilliseconds:0} ms")}\n" +
	$"  streamer: {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados, {scene.GetAllComponents<ModelCollider>().Count()} ModelCollider en la escena")}";
"""

COSTO = r"""
// física por cuadro (PerformanceStats.Timings.Physics) en ventanas de 4 s, alternando con y sin la colisión del mapa
var root = col.GameObject.Children.FirstOrDefault( c => c.Name == "collision" );
var on = new List<float>(); var off = new List<float>(); var fon = new List<float>(); var foff = new List<float>();
long rebuild = 0;
for ( var k = 0; k < 3; k++ )
{
	await Task.Delay( 4000 );
	on.Add( Avg( Sandbox.Diagnostics.PerformanceStats.Timings.Physics, 200 ) ); fon.Add( (float)Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000 );
	root.Enabled = false;
	await Task.Delay( 4000 );
	off.Add( Avg( Sandbox.Diagnostics.PerformanceStats.Timings.Physics, 200 ) ); foff.Add( (float)Sandbox.Diagnostics.PerformanceStats.FrameTime * 1000 );
	var sw = System.Diagnostics.Stopwatch.StartNew();
	root.Enabled = true;
	rebuild = sw.ElapsedMilliseconds;
}
var biggest = root.Components.GetAll<Renderware.ArchiveCollider>( FindMode.EverythingInDescendants ).OrderByDescending( c => c.Count ).Take( 5 ).Select( c => $"{c.Archive} {c.Count}" );
string L( List<float> l ) => string.Join( " / ", l.Select( v => v.ToString( "0.00" ) ) );
return $"física por cuadro con colisión {L( on )} ms, sin {L( off )} ms; cuadro con {L( fon )} ms, sin {L( foff )} ms\n" +
	$"  volver a crear todas las formas: {rebuild} ms; archivos más grandes: {string.Join( ", ", biggest )}";
"""

MEMORIA = r"""
// al final: destruir la colisión (formas y modelos sin referencias) y ver cuánto baja la memoria
var root = col.GameObject.Children.FirstOrDefault( c => c.Name == "collision" );
System.GC.Collect(); await Task.Delay( 3000 );
var before = (Sandbox.Diagnostics.PerformanceStats.ApproximateProcessMemoryUsage, System.GC.GetTotalMemory( true ));
root.Destroy();
await Task.Delay( 2000 ); System.GC.Collect(); System.GC.WaitForPendingFinalizers(); System.GC.Collect(); await Task.Delay( 5000 );
var after = (Sandbox.Diagnostics.PerformanceStats.ApproximateProcessMemoryUsage, System.GC.GetTotalMemory( true ));
return $"proceso {before.Item1 / 1048576} -> {after.Item1 / 1048576} MiB, heap {before.Item2 / 1048576} -> {after.Item2 / 1048576} MiB";
"""

SUELO = r"""
var lines = new List<string>();
foreach ( var (name, x, y) in new[] { ("Grove Street", 2495f, -1687f), ("Las Venturas Strip", 2040f, 1300f), ("Downtown SF", -1900f, 900f), ("Mount Chiliad", -2320f, -1640f), ("Desierto", -400f, 2250f), ("Mar abierto", 3500f, -3500f) } )
{
	var tr = scene.Trace.Ray( G( x, y, 1000 ), G( x, y, -1000 ) ).WithTag( "world" ).Run();
	var hit = Renderware.CollisionSurfaces.FromTrace( tr );
	lines.Add( $"{name}: {(tr.Hit ? $"suelo a z {tr.HitPosition.z / M:0.0} en {tr.GameObject?.Name}, superficie {hit?.Name ?? "?"}" : "sin suelo")}" );
}
return string.Join( "\n  ", lines ) + $"\n  (la cámara está en {(scene.Camera.WorldPosition / M)}; el streamer tiene {world.Objects} objetos)";
"""

PROP_LEJOS = r"""
float x = 2040f, y = 1300f;
var tr = scene.Trace.Ray( G( x, y, 1000 ), G( x, y, -1000 ) ).WithTag( "world" ).Run();
var go = new GameObject( true, "prop de prueba (LV)" );
go.WorldPosition = tr.HitPosition + Vector3.Up * 2 * M;
var box = go.AddComponent<BoxCollider>(); box.Scale = 1 * M;
var rb = go.AddComponent<Rigidbody>();
await Task.Delay( 6000 );
var z = go.WorldPosition.z / M;
var r = $"suelo z {tr.HitPosition.z / M:0.00}; caja soltada a 2 m: tras 6 s z {z:0.00} (dormida {rb.PhysicsBody?.Sleeping})";
go.Destroy();
return r;
"""

PROP_MAR = r"""
var removed0 = col.Removed;
var go = new GameObject( true, "prop de prueba (mar)" );
go.WorldPosition = G( 3500, -3500, -90 ); // bajo el agua (que frena la caída), sin fondo
var box = go.AddComponent<BoxCollider>(); box.Scale = 1 * M;
go.AddComponent<Rigidbody>();
var sw = System.Diagnostics.Stopwatch.StartNew();
float last = 0;
while ( go.IsValid() && sw.ElapsedMilliseconds < 20000 ) { last = go.WorldPosition.z / M; await Task.Delay( 50 ); }
return go.IsValid() ? $"sigue vivo tras 20 s (z {last:0})" : $"borrado a los {sw.ElapsedMilliseconds} ms (última z vista {last:0}); Removed {removed0} -> {col.Removed}";
"""

JUGADOR = r"""
if ( player == null ) return "sin jugador";
var put0 = col.PlayersPutBack;
var from = player.WorldPosition;
player.WorldPosition = G( 2495, -1687, -150 );
player.Body.Velocity = Vector3.Zero;
var sw = System.Diagnostics.Stopwatch.StartNew();
while ( col.PlayersPutBack == put0 && sw.ElapsedMilliseconds < 5000 ) await Task.Delay( 16 );
var at = player.WorldPosition / M;
await Task.Delay( 2000 );
var after = player.WorldPosition / M;
return $"puesto en z -150: devuelto {(col.PlayersPutBack > put0 ? $"a los {sw.ElapsedMilliseconds} ms a {at}" : "NO")}; 2 s después en {after} (en el suelo: {player.IsOnGround})";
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
    shot(mcp, "grove")
    for nombre, code in (("costo", COSTO), ("suelo", SUELO), ("prop_lejos", PROP_LEJOS), ("prop_mar", PROP_MAR), ("jugador", JUGADOR), ("memoria", MEMORIA)):
        try:
            out(f"[{nombre}] " + run_cs(mcp, code, nombre))
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] ERROR {e}")
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(x in l for x in ("World collision", "World:", "without a surface", "Exception", "rror", "fell"))]
    out(f"consola ({len(av)}):")
    for l in av[-40:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
