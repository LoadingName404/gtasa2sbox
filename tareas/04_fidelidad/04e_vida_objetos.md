---
modelo: sonnet
esfuerzo: high
depende: [03f (PR 10), 04d (red de los objetos)]
toca: [sbox-mounts: RenderWare/Code/GTA/Game/Objects/, RenderWare/Code/GTA/Resource/World/Objects/DynamicObject.cs]
---
> **ALTO:** esta tarea es para **Sonnet** con esfuerzo **high**. Si tu modelo no es Sonnet, no la ejecutes: díselo
> al usuario y espera (regla en `tareas/README.md`).

> **Código de s&box:** el motor es código abierto y está en `C:\Users\wilia\proyectos\sbox-public` (solo lectura).
> Si necesitas saber cómo funciona algo del motor (Borealis, shaders, escenas, mounts, red), consúltalo ahí en vez de
> adivinar. Antes, `git pull --ff-only`. Es un checkout parcial: lee con `git show HEAD:ruta` y busca con
> `git grep -n patrón HEAD -- 'engine/*.cs'`.

# Tarea 04e: vida de los objetos dinámicos

Lee antes `tareas/04_fidelidad/README.md`, `docs/objetos.md` (02o) y `tareas/03_renderware/03f_sistemas_mundo.md` (PR 10).

## Qué reporta el usuario
En el primer mount (02o) los objetos se rompían **solo al chocarlos** o al tirarles algo. **Golpearlos no hacía nada.** En SA
una reja se rompe después de golpearla un rato: tiene vida. Hay que darle vida a cada objeto y que se aplique el efecto de
daño del juego cuando llegue a 0, venga de donde venga el daño: golpes, balas, explosiones o choques.

## Cómo lo hace el juego (verificar en gta-reversed)
- `CObject` tiene salud (`m_fHealth`, empieza en 1000) y `CObject::ObjectDamage( damage, … )` la resta, multiplicada por el
  multiplicador de daño de `object.dat`. Al llegar a 0 aplica el efecto de daño: cambiar a `_dam`, partirse,
  destrozarse o soltarse.
- Ver de dónde se llama:
  - armas cuerpo a cuerpo: `CPedAttack`/`CWeapon::FireMelee`;
  - balas: `CWeapon::FireInstantHit`;
  - explosiones: `CExplosion`;
  - choques: `CObject::ObjectDamage` desde la respuesta de colisión, con el impulso.

  Comparar con lo que hizo la 02o, que usaba el impulso del choque y el uproot limit.
- El uproot limit, que suelta el objeto del suelo, es otra cosa distinta de la salud. Hay que mantener las dos.

## Qué hacer
1. Portar la salud y `ObjectDamage` a `GTA/Game/Objects/`, sin motor y probado por el arnés:
   - tabla de qué daño llega por qué tipo de golpe;
   - cuánto aguanta cada clase de objeto.
2. En `DynamicObject`, recibir el daño de s&box con la interfaz de daño del motor (`IDamageable` o la que use Sandbox para
   armas y golpes). El daño de Sandbox se convierte a la escala del juego (`APPROXIMATION:` y anotado).
3. Los choques siguen como en la 02o, pero ahora restan vida en lugar de romper de una.
4. Red: la vida y la rotura las decide el host (según el diseño de la 04d) y todos ven el mismo resultado.

## Criterio
- Golpear una reja con un arma cuerpo a cuerpo de Sandbox la rompe después de varios golpes, parecido a SA.
- Dispararle a una caja o a un vidrio lo rompe.
- Chocar fuerte sigue rompiendo.
- El usuario lo compara con el juego.

## Estado
- [x] Salud y `ObjectDamage` del juego documentados y portados: `docs/vida_objetos.md` (la escala: `FightHitObj` hace `ObjectDamage(
  GetStrikeDamage × 10 )`, 1000 del objeto = 100 del peatón; bala 50/151, explosión 300, choque su intensidad). `DynamicObjectState.Strike` y
  `Take( ObjectHit )` (fork, sin motor). `ForkHarness object-health` y la tabla de cuánto aguanta cada clase
- [x] Daño de s&box conectado: `IDamageable.OnDamage` (`melee`, `bullet`/`buckshot`, `explosion`) con el daño de Sandbox como golpe del juego
  (`APPROXIMATION`), `Health`/`MaxHealth`. Probado en Play por `BaseCombatWeapon.ShootBullet`: reja de madera a los 9 golpes de 12
- [x] Choques con vida: ya restaban vida desde el PR 10 (`Collide`); ahora pasan por el mismo `Take`
- [x] Red (hecho, **sin probar con dos clientes**): `ObjectNet` (los golpes viajan, cada máquina aplica los mismos; el host retransmite)
- [ ] Comparado por el usuario

### Qué probar (usuario)
1. **Cuerpo a cuerpo**: en Grove Street (spawn), con los puños o la palanca de Sandbox, golpear una valla de madera `DYN_F_R_WOOD`
   (la de la acera): debería romperse al 9.º golpe; una caja de cartón, al 1.º; una farola, al 9.º. Comparar con SA: puños de CJ (daño
   6/9/15 por golpe de combo, el golpe de 15 es el que más cuenta) contra la misma valla. Con bate en SA se rompe de uno.
2. **Balas**: una valla o caja de madera `DYN_*` se rompe con una bala; una farola, con 20; un semáforo, con 20.
3. **Choque**: un vehículo de 1500 kg contra una farola la parte a 15 m/s de una; a 5 m/s hacen falta ~7 choques seguidos (conos y cartón: uno).
4. **Red**: host + un cliente, los dos cerca de la misma valla; que el cliente la golpee/choque y el host vea los pedazos al mismo golpe (y
   al revés). Con el cliente lejos del host (> 200 m) las armas no dañan los objetos (límite conocido, ver `docs/vida_objetos.md`).
