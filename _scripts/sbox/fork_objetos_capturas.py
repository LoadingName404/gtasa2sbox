"""Prueba del PR 10 de la 03f (objetos dinámicos y rompibles del fork) en el editor de s&box, en Play.

Igual que objetos_capturas.py (02o) pero con el fork (sbox-mounts\\RenderWare, componentes Renderware.DynamicObject y
Renderware.BreakPieces). Entra en Play (Sandbox es el juego padre), cambia a mount://gtasa/maps/sanandreas.scene, espera al
streamer y, alrededor del spawn de Grove Street: conteo de objetos dinámicos, choque de un cuerpo de 1500 kg contra una farola y
un hidrante, empuje del jugador, balas sobre un objeto que se destroza y uno rompible, explosión y reaparición al alejarse.
Captura la vista en cada paso en extracted/capturas/03f_objetos_fork/ (no se versiona) y deja el log en _scripts/sbox/logs/.

Uso:  python -I _scripts/sbox/fork_objetos_capturas.py"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "03f_objetos_fork")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_objetos_capturas.log"), "w", encoding="utf-8")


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

CARGA = r"""
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var ok = await Game.ChangeSceneAsync( "mount://gtasa/maps/sanandreas.scene", default );
Renderware.WorldStreamer world = null;
var quiet = 0;
for ( var i = 0; i < 600 && quiet < 4; i++ )
{
	world = Game.ActiveScene.GetAllComponents<Renderware.WorldStreamer>().FirstOrDefault();
	quiet = world != null && world.SceneLoaded && world.Pending == 0 ? quiet + 1 : 0;
	await Task.Delay( 500 );
}
var tod = Game.ActiveScene.GetAllComponents<Renderware.TimeOfDay>().FirstOrDefault();
if ( tod != null ) { tod.Hour = 12; tod.Minute = 0; tod.FreezeTime = true; }
await Task.Delay( 3000 );
return $"cambio de escena {ok}; mundo {(world == null ? "no está" : $"{world.Objects} objetos, {world.Drawn} dibujados")} a los {sw.ElapsedMilliseconds} ms";
"""

# Utilidades comunes a todos los pasos (el código de cada paso va después).
PRELUDE = r"""
const float M = 40f; // Units.Scale del fork
var scene = Game.ActiveScene;
var player = scene.GetAllComponents<PlayerController>().FirstOrDefault();
var dyn = scene.GetAllComponents<Renderware.DynamicObject>().ToList();
Vector3 spawn = new Vector3( 2495.33f, -1687.25f, 13.5f ) * M;
string Describe( Renderware.DynamicObject o ) => o == null ? "ninguno" :
	$"{o.ModelName} en {(o.WorldPosition / M):0.0} (masa {o.Info.Mass}, uproot {o.Info.UprootLimit}, efecto {o.Info.DamageEffect}, smash {o.Info.SmashMultiplier}) " +
	$"estado: {(o.State == null ? "sin tocar" : $"vida {o.State.Health:0}, quieto {o.State.IsStatic}, dañado {o.State.RenderDamaged}, quitado {o.State.Removed}, roto {o.State.IsBroken}")}, suelto {o.Loose}, pos ahora {(o.WorldPosition / M):0.0}, inclinación {Vector3.Dot( o.WorldRotation.Up, Vector3.Up ):0.00}";
Renderware.DynamicObject Nearest( Func<Renderware.DynamicObject, bool> pred ) =>
	dyn.Where( o => o.IsValid() && pred( o ) ).OrderBy( o => (o.WorldPosition - spawn).Length ).FirstOrDefault();
void LookAt( Vector3 target, float back )
{
	if ( player == null ) return;
	var flat = (target - spawn).WithZ( 0 ).Normal;
	if ( flat.Length < 0.1f ) flat = Vector3.Forward;
	var from = target - flat * back * M;
	var tr = scene.Trace.Ray( from + Vector3.Up * 50 * M, from + Vector3.Down * 50 * M ).WithTag( "world" ).Run();
	player.WorldPosition = (tr.Hit ? tr.HitPosition : from) + Vector3.Up * 4;
	player.EyeAngles = Rotation.LookAt( target - (player.WorldPosition + Vector3.Up * 64) ).Angles();
}
"""

CONTEO = r"""
var groups = dyn.GroupBy( o => o.ModelName ).OrderByDescending( g => g.Count() ).Take( 25 ).Select( g => $"{g.Key}×{g.Count()}" );
var near = dyn.Count( o => (o.WorldPosition - spawn).Length < 120 * M );
return $"{dyn.Count} objetos dinámicos creados ({near} a menos de 120 m del spawn); jugador {(player == null ? "no está" : (player.WorldPosition / M).ToString())}; modelos: {string.Join( ", ", groups )}";
"""

CHOQUE = r"""
var target = Nearest( o => FILTRO );
if ( target == null ) return "sin objeto con uproot alto cerca";
var before = Describe( target );
LookAt( target.WorldPosition, 14 );
await Task.Delay( 500 );
var dir = (target.WorldPosition - player.WorldPosition).WithZ( 0 ).Normal;
var go = new GameObject( true, "prueba 03f PR 10: cuerpo de 1500 kg" );
go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
go.WorldPosition = target.WorldPosition - dir * 4 * M + Vector3.Up * 0.8f * M;
go.WorldRotation = Rotation.LookAt( dir );
var rb = go.AddComponent<Rigidbody>();
var box = go.AddComponent<BoxCollider>();
box.Scale = new Vector3( 4f, 2f, 1.0f ) * M;
rb.MassOverride = 1500;
rb.Gravity = false;  // sin roce con el suelo: llega con VEL m/s
rb.Velocity = dir * VEL * M;
var hits0 = Renderware.DynamicObject.Hits;
await Task.Delay( 2500 );
var after = Describe( target );
var speed = rb.Velocity.Length / M;
go.Destroy();
return $"antes: {before}\n  después: {after}\n  golpes vistos {Renderware.DynamicObject.Hits - hits0}, sueltos {Renderware.DynamicObject.Uprooted}, velocidad del cuerpo después {speed:0.0} m/s";
"""

EMPUJE = r"""
var target = Nearest( o => o.Info.UprootLimit < 60 && !o.Info.Immovable && o.Info.DamageEffect != Renderware.ObjectDamageEffect.None && (o.State == null || !o.State.Removed) );
if ( target == null ) target = Nearest( o => o.Info.UprootLimit < 60 && !o.Info.Immovable );
if ( target == null || player == null ) return "sin objeto de uproot bajo cerca";
var before = Describe( target );
LookAt( target.WorldPosition, 2.5f );
await Task.Delay( 700 );
var hits0 = Renderware.DynamicObject.Hits;
var dir = (target.WorldPosition - player.WorldPosition).WithZ( 0 ).Normal;
player.UseInputControls = false;
// La prueba no tiene teclado: mueve el cuerpo del controlador como cuando camina (WishVelocity solo no lo mueve desde aquí).
for ( var i = 0; i < 90; i++ ) { player.WishVelocity = dir * 200; player.Body.Velocity = dir * 200 + Vector3.Up * player.Body.Velocity.z; await Task.Delay( 16 ); }
player.WishVelocity = 0;
player.UseInputControls = true;
await Task.Delay( 1000 );
return $"antes: {before}\n  después: {Describe( target )}\n  golpes vistos {Renderware.DynamicObject.Hits - hits0}; cuerpo del jugador: {player.Body?.GetType().Name} masa {player.Body?.Mass}";
"""

BALA = r"""
var smash = Nearest( o => (o.Info.DamageEffect == Renderware.ObjectDamageEffect.SmashCompletely || o.Info.DamageEffect == Renderware.ObjectDamageEffect.ChangeThenSmash) && (o.State == null || !o.State.Removed) );
var brk = Nearest( o => o.Info.DamageEffect == Renderware.ObjectDamageEffect.Breakable && o.Info.GunBreakMode != Renderware.ObjectGunBreakMode.NotByGun && !o.Info.Immovable && (o.State == null || !o.State.Removed) )
	?? Nearest( o => o.Info.DamageEffect == Renderware.ObjectDamageEffect.Breakable && (o.State == null || !o.State.Removed) );
var res = "";
foreach ( var t in new[] { smash, brk } )
{
	if ( t == null ) { res += "\n  (ninguno)"; continue; }
	LookAt( t.WorldPosition, 6 );
	await Task.Delay( 600 );
	var before = Describe( t );
	var origin = player.WorldPosition + Vector3.Up * 64;
	for ( var i = 0; i < 4 && !t.Removed; i++ )
	{
		var d = new DamageInfo( 30, player.GameObject, null ) { Position = t.WorldPosition + Vector3.Up * 20, Origin = origin };
		d.Tags.Add( "bullet" );
		((Component.IDamageable)t).OnDamage( d );
		await Task.Delay( 150 );
	}
	await Task.Delay( 400 );
	res += $"\n  antes: {before}\n  después de balas: {Describe( t )}; pedazos vivos {Renderware.BreakPieces.Live}, destrozados {Renderware.DynamicObject.Destroyed}";
}
return res;
"""

EXPLOSION = r"""
var t = Nearest( o => !o.Info.Immovable && o.Info.UprootLimit < 300 && (o.State == null || !o.State.Removed) && (o.WorldPosition - spawn).Length > 10 * M );
if ( t == null ) return "sin objeto";
LookAt( t.WorldPosition, 12 );
await Task.Delay( 600 );
var before = Describe( t );
var centre = t.WorldPosition + Vector3.Down * 0.5f * M + (player.WorldPosition - t.WorldPosition).WithZ( 0 ).Normal * 2 * M;
var d = new DamageInfo( 100, player.GameObject, null ) { Position = t.WorldPosition, Origin = centre };
d.Tags.Add( "explosion" );
((Component.IDamageable)t).OnDamage( d );
await Task.Delay( 1500 );
return $"antes: {before}\n  después: {Describe( t )}";
"""

REAPARICION = r"""
var touched = dyn.Where( o => o.IsValid() && o.State != null ).ToList();
var desc = touched.Select( o => $"{o.ModelName}(quieto {o.State.IsStatic}, quitado {o.State.Removed})" ).ToList();
var rev0 = Renderware.DynamicObject.Reverted;
player.WorldPosition = spawn + new Vector3( 0, 200, 40 ) * M;
await Task.Delay( 2500 );
var rev = Renderware.DynamicObject.Reverted - rev0;
LookAt( spawn, 1 );
await Task.Delay( 2500 );
var alive = scene.GetAllComponents<Renderware.DynamicObject>().Where( o => o.State != null && (!o.State.IsStatic || o.State.Removed) ).Select( o => o.ModelName ).ToList();
return $"tocados {touched.Count}: {string.Join( ", ", desc )}\n  repuestos al alejarse: {rev}; tocados que siguen sin reponer al volver: {alive.Count} {string.Join( ", ", alive )}";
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
    out("[conteo] " + run_cs(mcp, CONTEO, "conteo"))
    choque_farola = CHOQUE.replace("FILTRO", "o.Info.UprootLimit > 100 && o.Info.UprootLimit < 9999 && !o.Info.Immovable && (o.WorldPosition - spawn).Length > 8 * M").replace("VEL", "15f")
    choque_hidrante = CHOQUE.replace("FILTRO", "o.ModelName == \"fire_hydrant\"").replace("VEL", "4f")
    for nombre, code in (("choque_farola", choque_farola), ("choque_hidrante", choque_hidrante), ("empuje", EMPUJE), ("bala", BALA), ("explosion", EXPLOSION), ("reaparicion", REAPARICION)):
        try:
            out(f"[{nombre}] " + run_cs(mcp, code, nombre))
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] ERROR {e}")
        shot(mcp, nombre)
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(x in l for x in ("objects", "renderware", "DynamicObject", "BreakPieces", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-40:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
