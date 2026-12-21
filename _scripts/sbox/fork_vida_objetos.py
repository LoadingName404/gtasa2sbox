"""Prueba de la 04e (vida de los objetos dinámicos del fork) en el editor de s&box, en Play.

Entra en Play (Sandbox es el juego padre), cambia a mount://gtasa/maps/sanandreas.scene, espera al streamer y, alrededor del spawn de
Grove Street: (1) golpes cuerpo a cuerpo de Sandbox (12 de daño, etiqueta "melee") por BaseCombatWeapon.ShootBullet, el camino real
del arma, contra una reja rompible: cuenta los golpes hasta que se rompe y la vida que va quedando; (2) balas ("bullet"); (3)
Health/MaxHealth de IDamageable; (4) un choque de 1500 kg a 15 m/s contra una farola; (5) el formato de red (ObjectNet.RoundTrip).
Deja el log en _scripts/sbox/logs/fork_vida_objetos.log y las capturas en extracted/capturas/04e_vida_objetos/ (no se versiona).

Uso:  python -I _scripts/sbox/fork_vida_objetos.py"""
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
OUT = os.path.join(ROOT, "extracted", "capturas", "04e_vida_objetos")
TMP = os.path.join(OUT, "_tmp")
os.makedirs(TMP, exist_ok=True)
os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "fork_vida_objetos.log"), "w", encoding="utf-8")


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


MELEE = r"""
var tags = new TagSet(); tags.Add( "melee" );
var t = Nearest( o => o.Info.DamageEffect == Renderware.ObjectDamageEffect.Breakable && !o.Info.Immovable && o.Info.ColDamageMultiplier == 1f && o.Info.UprootLimit >= 100 && (o.WorldPosition - spawn).Length > 6 * M && (o.State == null || !o.State.Removed) );
if ( t == null ) return "sin objeto rompible de multiplicador 1 cerca";
t.ResetToDummy();
LookAt( t.WorldPosition, 2.2f );
await Task.Delay( 800 );
var res = $"{Describe( t )}\n";
var wasRemoved = false;
for ( var i = 1; i <= 30 && !wasRemoved; i++ )
{
	var eye = player.WorldPosition + Vector3.Up * 64;
	var aim = t.WorldPosition + Vector3.Up * 0.6f * M;
	var h0 = Renderware.DynamicObject.Hits;
	Sandbox.BaseCombatWeapon.ShootBullet( scene, new Ray( eye, (aim - eye).Normal ), 3 * M, 0f, 12f, 1000f, player.GameObject, null, null, tags );
	var path = "ShootBullet";
	if ( Renderware.DynamicObject.Hits == h0 )
	{
		var d = new DamageInfo( 12, player.GameObject, null ) { Position = aim, Origin = eye };
		d.Tags.Add( "melee" );
		((Component.IDamageable)t).OnDamage( d );
		path = "OnDamage directo (el trazo no tocó)";
	}
	await Task.Delay( 60 );
	wasRemoved = t.Removed;
	res += $"  golpe {i}: vida {(t.State == null ? 1000 : t.State.Health):0}, quitado {wasRemoved} ({path})\n";
}
await Task.Delay( 600 );
return res + $"  pedazos vivos {Renderware.BreakPieces.Live}; esperado: 9 golpes (1000 / 120)";
"""

BALA = r"""
var tags = new TagSet(); tags.Add( "bullet" );
var res = "";
foreach ( var pred in new Func<Renderware.DynamicObject, bool>[]
{
	o => o.Info.DamageEffect == Renderware.ObjectDamageEffect.Breakable && o.Info.GunBreakMode != Renderware.ObjectGunBreakMode.NotByGun && !o.Info.Immovable,
	o => o.Info.DamageEffect == Renderware.ObjectDamageEffect.Breakable && o.Info.GunBreakMode == Renderware.ObjectGunBreakMode.NotByGun && !o.Info.Immovable,
} )
{
	var t = Nearest( o => pred( o ) && (o.WorldPosition - spawn).Length > 6 * M && (o.State == null || !o.State.Removed) );
	if ( t == null ) { res += "  (ninguno)\n"; continue; }
	t.ResetToDummy();
	LookAt( t.WorldPosition, 5 );
	await Task.Delay( 800 );
	res += $"  {t.ModelName} (disparo {t.Info.GunBreakMode}, mult {t.Info.ColDamageMultiplier}):";
	for ( var i = 1; i <= 25 && !t.Removed; i++ )
	{
		var eye = player.WorldPosition + Vector3.Up * 64;
		var aim = t.WorldPosition + Vector3.Up * 0.6f * M;
		var h0 = Renderware.DynamicObject.Hits;
		Sandbox.BaseCombatWeapon.ShootBullet( scene, new Ray( eye, (aim - eye).Normal ), 20 * M, 0f, 20f, 1000f, player.GameObject, null, null, tags );
		if ( Renderware.DynamicObject.Hits == h0 )
		{
			var d = new DamageInfo( 20, player.GameObject, null ) { Position = aim, Origin = eye };
			d.Tags.Add( "bullet" );
			((Component.IDamageable)t).OnDamage( d );
		}
		await Task.Delay( 40 );
		res += $" {(t.State == null ? 1000 : t.State.Health):0}";
	}
	res += $" -> quitado {t.Removed} tras esas balas\n";
}
return res;
"""

SALUD = r"""
var t = Nearest( o => o.Info.DamageEffect != Renderware.ObjectDamageEffect.None && !o.Info.Immovable && (o.WorldPosition - spawn).Length > 6 * M );
if ( t == null ) return "sin objeto";
t.ResetToDummy();
var d = (Component.IDamageable)t;
var res = $"{t.ModelName}: Health {d.Health}, MaxHealth {d.MaxHealth}";
var info = new DamageInfo( 12, player.GameObject, null ) { Position = t.WorldPosition, Origin = player.WorldPosition };
info.Tags.Add( "melee" );
d.OnDamage( info );
res += $"; tras un golpe de 12: {d.Health}";
d.Health = d.MaxHealth;
res += $"; curado: {d.Health}";
d.Health = 5000;
res += $"; pidiendo 5000: {d.Health}";
return res;
"""

RED = r"""
var o = new Renderware.ObjectHit { Type = Renderware.ObjectHitType.Strike, Kind = Renderware.ObjectHitKind.Bike, Amount = 12.5f, VisibleDistance = 300, Above = true, Point = new Vector3( 1, 2, 3 ), Direction = new Vector3( 0, 1, 0 ), Centre = new Vector3( 4, 5, 6 ) };
var ok = Renderware.ObjectNet.RoundTrip( 1234, o, out var back );
var same = back.Type == o.Type && back.Kind == o.Kind && back.Amount == o.Amount && back.VisibleDistance == o.VisibleDistance && back.Above == o.Above && back.Point == o.Point && back.Direction == o.Direction && back.Centre == o.Centre;
var live = dyn.Where( x => x.IsValid() && Renderware.ObjectNet.Find( x.Key ) == x ).Count();
return $"ida y vuelta {ok}, igual {same}; claves vivas {live} de {dyn.Count}; red activa {Networking.IsActive}, host {Networking.IsHost}; enviados {Renderware.ObjectNet.Sent}, recibidos {Renderware.ObjectNet.Received}, perdidos {Renderware.ObjectNet.Dropped}";
"""

CHOQUE = r"""
var target = Nearest( o => o.ModelName.Equals( "lamppost3", StringComparison.OrdinalIgnoreCase ) && (o.WorldPosition - spawn).Length > 8 * M ) ?? Nearest( o => o.Info.UprootLimit > 100 && o.Info.UprootLimit < 9999 && !o.Info.Immovable && (o.WorldPosition - spawn).Length > 8 * M );
if ( target == null ) return "sin objeto con uproot alto cerca";
target.ResetToDummy();
var before = Describe( target );
LookAt( target.WorldPosition, 14 );
await Task.Delay( 500 );
var dir = (target.WorldPosition - player.WorldPosition).WithZ( 0 ).Normal;
var go = new GameObject( true, "prueba 04e: cuerpo de 1500 kg" );
go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
go.WorldPosition = target.WorldPosition - dir * 4 * M + Vector3.Up * 0.8f * M;
go.WorldRotation = Rotation.LookAt( dir );
var rb = go.AddComponent<Rigidbody>();
var box = go.AddComponent<BoxCollider>();
box.Scale = new Vector3( 4f, 2f, 1.0f ) * M;
rb.MassOverride = 1500;
rb.Gravity = false;
rb.Velocity = dir * 15f * M;
await Task.Delay( 2500 );
var after = Describe( target );
go.Destroy();
return $"antes: {before}\n  después: {after}";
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
    for nombre, code in (("melee", MELEE), ("bala", BALA), ("salud", SALUD), ("choque_farola", CHOQUE), ("red", RED)):
        try:
            out(f"[{nombre}] " + run_cs(mcp, code, nombre))
        except Exception as e:  # noqa: BLE001
            out(f"[{nombre}] ERROR {e}")
        shot(mcp, nombre)
    w = mcp.tool("read_console", {"minimumLevel": "Info"})
    av = [l for l in w.splitlines() if any(x in l for x in ("objects", "renderware", "DynamicObject", "ObjectNet", "BreakPieces", "Exception", "rror"))]
    out(f"consola ({len(av)}):")
    for l in av[-40:]:
        out("  " + l)
    if not estaba:
        out(mcp.tool("play_stop"))
finally:
    mcp.close()
