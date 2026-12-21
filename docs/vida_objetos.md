# Vida de los objetos dinámicos (tarea 04e)

Hecho en el fork (`sbox-mounts`, rama `renderware-gtasa`, sin commit). Amplía el PR 10 / la 02o ([objetos.md](objetos.md)): los objetos
del mapa con datos en `object.dat` ya tenían vida (`CObject::m_fHealth` = 1000) y `ObjectDamage`; faltaba que **lo que más hace daño en
Sandbox** (golpes cuerpo a cuerpo, balas, explosiones) llegara con la escala del juego, y que **todos los jugadores vean el mismo
resultado** en multijugador.

## La duda de la escala: ¿1000 de vida contra los 100 de CJ?

No son la misma vida ni se miden con el mismo daño. El juego lo resuelve en cada fuente de daño:

| Quién | Vida | Cómo le llega el daño |
|---|---|---|
| Peatón y CJ (`CPed::CPed`) | **100** (el 569 de CJ es su máximo con estadísticas) | el golpe de `melee.dat` tal cual (puño 6/9/15, bate 18/18/25) |
| Objeto (`CObject::Init`, `m_fHealth`) | **1000** | `ObjectDamage( daño )` resta `daño × multiplicador` de `object.dat` (0,1 a 5); un golpe de **más de 150** (por el multiplicador) lo destroza de una |

Y **el golpe cuerpo a cuerpo a un objeto se multiplica por 10**: `CTaskSimpleFight::FightHitObj` (0x61D400, Ghidra) llama
`CObject::ObjectDamage( GetStrikeDamage() × 10, … )` (`GetStrikeDamage` 0x61C740 = el daño de la tabla de `melee.dat` por el modificador de
grasa y músculo de CJ). Por eso 1000 en el objeto equivale a 100 en el peatón: **con multiplicador 1, una reja aguanta los mismos golpes
que un peatón** (`1000 / (10 s) = 100 / s`, comprobado por el arnés para golpes de 1 a 15), y un bate (18 × 10 = 180 > 150) la destroza de
un golpe. Por eso en el juego los objetos no duran "10 veces más": el daño que reciben también va multiplicado.

Sandbox usa la misma escala que el peatón del juego: el jugador tiene **100** de vida (`Player.MaxHealth`) y sus armas están ajustadas para
eso (puños y palanca: **12** por golpe, `MeleeWeapon.Damage`). Entonces el daño de Sandbox pasa tal cual como `GetStrikeDamage` y el juego
hace el resto (× 10): **un puño de Sandbox (12) → 120 al objeto → una reja de multiplicador 1 se rompe al 9.º golpe**. `APPROXIMATION`
(anotada en `DynamicObjectRules.StrikeDamageFromSandbox`): el juego usa el daño de su tabla de combos, no el del arma de Sandbox; el
modificador de grasa y músculo (CJ) y la adrenalina (50 por golpe) no existen en Sandbox.

## Qué daño llega por qué tipo de golpe

Direcciones de 1.0 US (Ghidra sobre `gta_sa.exe`, `re/gtasa_decomp/`; gta-reversed `Object.cpp`, `BulletInfo.cpp`, `Physical.cpp`).

| Golpe | Daño que recibe `ObjectDamage` | Notas |
|---|---|---|
| **Cuerpo a cuerpo** (`FightHitObj`, solo el jugador) | `GetStrikeDamage × 10` | Antes, si el efecto es < 200 (no rompible), suelta lo de uproot ≤ 0 y lo empuja (0,5 × −normal). |
| **Bala** (`CBulletInfo::Update` 0x7360D0) | **50** siempre; además **151** si es rompible con `BY_GUN`, **151 × smash** con `SMASHABLE` | El juego no mira el arma: una pistola y un fusil hacen lo mismo a un objeto. Sin efecto de rotura: suelta (uproot ≤ 0) y empuja. |
| **Explosión** (`TriggerExplosionSectorList` 0x567750) | **300 × fuerza**, fuerza = `min(1, 2 (radio − d) / radio)` | Quieto: lo suelta si la "distancia visible" pasa su uproot; lo que explota (`TryToExplode`) explota. |
| **Choque** (`CPhysical::ProcessCollisionSectorList` 0x54BA60) | la **intensidad** del choque (masa de choque × velocidad normal) si pasa de **20**; × 3 en moto | Un peatón (el jugador) solo puede soltarlo. Un vehículo que pisa algo que se destroza hace 50. No daña contra edificios ni suelo. |
| `CObject::Explode` (barriles, misiles) | 10 000 | |

`ObjectDamage` (0x5A0D90): `m_fHealth −= daño × multiplicador` (mínimo 0). **El efecto de daño se aplica cuando `daño × multiplicador >
150` o la vida llega a 0**: cambiar al modelo `_dam`, destrozar (desaparece), romper (Breakable: pedazos; por caras si pasa `smash × 150`) o
cambiar y luego destrozar. El **uproot limit** (soltarlo del suelo) es otra cosa y se mantiene aparte: lo decide la intensidad del choque.

## Cuánto aguanta cada clase de objeto

`ForkHarness object-health` (de object.dat entero, 869 modelos, 156 fichas): golpes seguidos hasta que se aplica el efecto de daño.

| Clase (efecto / disparo) | Modelos | Puño de Sandbox (12) | Puño del juego (6) | Bala | Bate (18) | Coche 1500 kg a 15 m/s |
|---|---:|---|---|---|---|---|
| Breakable / `BY_GUN` (rejas, cajas, vallas `DYN_*`, vidrios `*_shatter`) | 123 | 1–84 (mediana **9**) | 9–167 (17) | 1–50 (**1**) | 1–56 (1) | 1–23 (1) |
| Breakable / sin disparo (farolas, semáforos) | 45 | 1–834 (9) | 9–1667 (17) | 10–2000 (**20**) | 1–556 (1) | 1–226 (1) |
| Breakable / `SMASHABLE` (botellas, escaparates) | 36 | 1–28 (1) | 1–56 (9) | 1 | 1–19 (1) | 1–8 (1) |
| `CHANGE_MODEL` (contenedores, hidrantes, `bar_barrier`) | 46 | 1–17 (9) | 9–34 (17) | 10–40 (20) | 1–12 (1) | 1 |
| `SMASH_COMPLETELY` (conos, cajas de cartón, bidones) | 46 | 1–9 (1) | 1–17 (7) | 1–20 (8) | 1–20 (1) | 1 |
| Sin efecto de daño | 571 | no los daña | | | | |

(Hay 2 modelos más en `BreakableRemoved`, que se comportan como los rompibles. "Golpes hasta el efecto": en `CHANGE_MODEL` es el cambio a
`_dam`; en `SMASH_COMPLETELY`, que desaparezca.)

Ejemplos con nombre (puño de Sandbox / bala / coche a 15 m/s): `DYN_F_R_WOOD_1` 9 / 1 / 1; `lamppost3` 9 / 20 / 1 (se parte al choque, como
en el juego); `CJ_TRAFFIC_LIGHT3` 9 / 20 / 1; `trafficcone` 1 / 10 / 1; `cardboardbox` 1 / 8 / 1; `DYN_CRATE_1`, `DYN_BOX_PILE` 9 / 1 / 1;
`fire_hydrant` 9 / 20 / 1; `CJ_B_OPTIC1` (mult. 5) 1 / 1 / 1. Con `--tsv` sale una línea por modelo.

Estas cifras son las del juego, no se afinan a mano: salen de object.dat. Una farola aguanta 20 balas porque 50 × 1,0 por bala con 1000 de
vida; en el juego se rompe antes por el choque o por el bate, no por tiros.

## En el fork

| Archivo | Qué |
|---|---|
| `GTA/Game/Objects/DynamicObjects.cs` | `DynamicObjectRules.MeleeObjectDamageFactor` (10), `GamePedHealth`/`SandboxPlayerHealth`, `StrikeDamageFromSandbox`, `MeleeObjectDamage`, `HitsToDestroy`; `DynamicObjectState.Strike` (`FightHitObj`) y `Take( ObjectHit )`: **la entrada única** de cualquier golpe (`Collision`, `Bullet`, `Strike`, `Explosion`), determinista; `ObjectHitResult.Merge`. Sin motor. |
| `GTA/Resource/World/Objects/DynamicObject.cs` | `IDamageable.OnDamage`: `bullet`/`buckshot`, `explosion`, `melee` → un `ObjectHit`; `OnCollisionStart` → `ObjectHit` de choque; `IDamageable.Health`/`MaxHealth` (1000, la vida del juego; la lee y la cura Sandbox, lo roto no vuelve); `Key` = índice de la instancia en el mapa |
| `GTA/Resource/World/Objects/ObjectNet.cs` (nuevo) | los golpes entre máquinas (abajo) |
| `GTA/Resource/World/Objects/ObjectFx.cs` | la explosión de un objeto en un cliente es solo efecto (la del host hace el daño) |
| `GTA/Resource/World/Streaming/WorldStreamer.cs` | pasa la clave al `DynamicObject` y vacía la cola de red (`ObjectNet.Pump`) en cada cuadro |

## Red

El mundo del streamer es local a cada cliente (04d), así que **lo que viaja es cada golpe** (`ObjectHit`, 68 bytes), no los objetos: el
mismo golpe sobre el mismo `DynamicObjectState` da el mismo resultado en todas las máquinas (vida, `_dam`, roto, suelto); el arnés lo
comprueba (41 712 golpes, 0 diferencias entre dos réplicas).

- **Decide quien simula al que golpea.** Las armas de Sandbox hacen el daño **solo en el host** (`BaseCombatWeapon.ShootBullet`), así que
  balas, golpes y explosiones nacen en el host. Un choque lo cuenta la máquina que simula el otro cuerpo (el cliente del jugador o de su
  vehículo; el host, los props): nunca la que lo ve como proxy, para no contarlo dos veces.
- **El host serializa y retransmite.** Un cliente aplica su golpe al instante (predicción: mismas reglas, mismo estado) y se lo manda al
  host (`Rpc.Host`); el host lo aplica si tiene el objeto cerca y lo retransmite (`Rpc.Broadcast`, solo host) al resto; quien lo mandó lo ignora.
  El host retransmite aunque no tenga el objeto cargado.
- **RPC estáticos**, sin objeto de red: no se puede mandar un RPC desde dentro del cuerpo de otro (`Rpc.Calling`) ni desde el código de un
  arma reclamada por un RPC, así que todo va a una cola y `ObjectNet.Pump` la vacía una vez por cuadro desde el streamer.
- La clave es el índice de la instancia en el mapa (igual con los mismos datos del juego). Una máquina que no tiene el objeto cargado
  (lejos de su cámara) descarta el golpe: el dummy del juego no guarda el daño (`CPopulation::ManageObject`); al acercarse está como nuevo.

Límites (`APPROXIMATION`): (1) las **posiciones** de lo suelto no se sincronizan, cada máquina simula las suyas (solo coinciden las
decisiones); (2) los objetos de object.dat existen **cerca de la cámara de cada máquina**: si un cliente está lejos del host, el host no
tiene esos objetos y sus armas no los dañan (04d: ahí el host tendría que cargar los objetos alrededor de cada jugador); (3) un cliente
que se acerca después ve el objeto nuevo aunque en otra máquina ya se rompió (como en el juego, pero distinto a lo que ve el host).

## Pruebas

- `ForkHarness object-health` (`dotnet … ForkHarness.dll object-health "<carpeta del juego>" [--tsv]`): la escala, `Take` contra cada
  regla, la réplica entre máquinas y la tabla de arriba. `ForkHarness objects-port` sigue en 0 diferencias contra gtasa2sbox.
- `_scripts/sbox/fork_vida_objetos.py` (editor, Play, por el camino real de las armas): 9 golpes de 12 contra `DYN_F_R_WOOD_1b`
  (vida 880, 760, … 40, 0 y se rompe en 29 pedazos), balas contra una valla `BY_GUN` (1) y una farola (20 balas, 950 … 0), `Health`/`MaxHealth`,
  choque de 1500 kg a 15 m/s contra una farola (se parte) y la ida y vuelta del formato de red. **Sin probar:** la ruta cliente → host →
  clientes con dos máquinas (ver el final de `tareas/04_fidelidad/04e_vida_objetos.md`).
