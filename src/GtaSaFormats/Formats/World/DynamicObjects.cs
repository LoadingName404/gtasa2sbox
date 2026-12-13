using System;
using System.Collections.Generic;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.World;

/// <summary>
/// Reglas del juego para los objetos dinámicos del mapa (tarea 02o): las instancias cuyo modelo tiene datos en
/// <c>object.dat</c> (<see cref="ObjectDatFile"/>) son <c>CDummyObject</c> que se vuelven <c>CObject</c> cerca del jugador. La
/// física la hace s&amp;box; de aquí salen las <b>decisiones</b> del juego (cuándo se suelta, cuánto daño, qué efecto) en sus
/// unidades: impulsos en kg × m por paso de 1/50 s (<see cref="GtaSpace.TimeStepSeconds"/>).
/// </summary>
public static class DynamicObjectRules
{
	/// <summary><c>CObject::Init</c>: <c>m_fHealth</c> inicial.</summary>
	public const float InitialHealth = 1000f;
	/// <summary><c>CPed::CPed</c>: <c>m_fMass</c> de un peatón (el jugador de Sandbox cuenta como uno al chocar).</summary>
	public const float PedMass = 70f;
	/// <summary><c>CPhysical</c>: un uproot limit desde 9999 no se arranca nunca por choque.</summary>
	public const float NeverUproot = 9999f;
	/// <summary><c>CPhysical::ProcessCollisionSectorList</c>: el choque llama a <c>ObjectDamage</c> si la intensidad pasa de 20.</summary>
	public const float CollisionDamageThreshold = 20f;
	/// <summary>Las motos y bicis (<c>IsSubBike</c>) hacen triple daño a los objetos.</summary>
	public const float BikeDamageMultiplier = 3f;
	/// <summary><c>ObjectDamage</c>: un golpe de más de 150 (× multiplicador) o la vida en 0 aplica el efecto.</summary>
	public const float DestroyDamage = 150f;
	/// <summary><c>CBulletInfo</c>/<c>CWeapon::FireInstantHit</c>: daño de una bala a un objeto.</summary>
	public const float BulletDamage = 50f;
	/// <summary>Daño de bala a un rompible que se rompe con balas (<c>BY_GUN</c>; con <c>SMASHABLE</c>, × <c>m_fSmashMultiplier</c>).</summary>
	public const float GunBreakDamage = 151f;
	/// <summary><c>CWeapon::FireInstantHit</c>: fuerza de una bala sobre un objeto suelto (× −normal), en impulso del juego.</summary>
	public const float BulletForce = 2f;
	/// <summary><c>CPopulation::FindDummyDistForModel</c>: a esta distancia el objeto vuelve a ser dummy (y se repone).</summary>
	public const float DummyDistance = 80f;
	/// <summary>Las bases de misiles (<c>MI_SAMSITE</c>, <c>MI_SAMSITE2</c>) a 750 m.</summary>
	public const float SamSiteDummyDistance = 750f;

	/// <summary><c>FindDummyDistForModel</c> por nombre de modelo.</summary>
	public static float DummyDistanceFor( string model ) =>
		string.Equals( model, "samsite", StringComparison.OrdinalIgnoreCase ) || string.Equals( model, "samsite2", StringComparison.OrdinalIgnoreCase )
			? SamSiteDummyDistance : DummyDistance;

	/// <summary>
	/// <c>CPopulation::ManageObject</c> (0x615DC0, Ghidra): un objeto del juego vuelve a ser dummy cuando él y su dummy (la posición
	/// original) están a más de <see cref="DummyDistanceFor"/> del centro del mundo del jugador. El dummy no guarda el daño
	/// (<c>CDummyObject::UpdateFromObject</c>, salvo IPL sin streaming dinámico): al volver a acercarse está como nuevo.
	/// </summary>
	public static bool ShouldRevertToDummy( string model, RwV3 objectPos, RwV3 dummyPos, RwV3 centre )
	{
		var d = DummyDistanceFor( model );
		return (objectPos - centre).Length > d && (dummyPos - centre).Length > d;
	}

	/// <summary>Explosión: daño a un objeto suelto = 300 × <see cref="BlastStrength"/>.</summary>
	public const float BlastObjectDamage = 300f;

	/// <summary>Fuerza de una explosión según la distancia: <c>min(1, 2 × (radio − distancia) / radio)</c>, 0 fuera del radio.</summary>
	public static float BlastStrength( float distance, float radius ) =>
		distance >= radius || radius <= 0f ? 0f : MathF.Min( 1f, 2f * (radius - distance) / radius );

	/// <summary>
	/// Impulso (del juego) de una explosión sobre un objeto suelto: masa / 1400 × fuerza × distancia visible, en la dirección
	/// del centro al objeto con z ≥ 0,2 (<c>ApplyMoveForce</c>; el giro va en la mitad del radio de la esfera del COL).
	/// </summary>
	public static float BlastImpulse( float massKg, float strength, float visibleDistance ) => massKg / 1400f * strength * visibleDistance;

	/// <summary>
	/// <c>CPhysical::ApplyAirResistance</c> con resistencia &gt; 0,1: velocidad y giro × resistencia por paso, es decir
	/// <c>e^(−k·t)</c> con k = −ln(resistencia) / paso (por segundo). Con ≤ 0,1 el juego frena con el cuadrado de la velocidad
	/// (APROXIMACIÓN: 0, ningún modelo de object.dat la usa así).
	/// </summary>
	public static float DampingPerSecond( float airResistance ) =>
		airResistance > 0.1f && airResistance < 1f ? -MathF.Log( airResistance ) / GtaSpace.TimeStepSeconds : 0f;

	/// <summary>
	/// Intensidad del choque de un cuerpo que viene a <paramref name="normalSpeedGta"/> (velocidad del juego hacia el objeto, &gt; 0)
	/// contra un objeto quieto. <c>ProcessCollisionSectorList</c>: un peatón (<c>bDisableTurnForce</c>) da masa × velocidad; un
	/// vehículo u objeto, (1 + elasticidad) × masa de choque × velocidad, con la masa de choque
	/// <c>1 / (r×n² / masa de giro + 1 / masa)</c>. APROXIMACIÓN: sin el brazo r (la masa de choque es la masa).
	/// </summary>
	public static float HitIntensity( float massKg, float normalSpeedGta, bool isPed, float elasticity = 0f ) =>
		isPed ? massKg * normalSpeedGta : (1f + elasticity) * massKg * normalSpeedGta;
}

/// <summary>Qué le pasó al objeto en un golpe (<see cref="DynamicObjectState"/>).</summary>
public struct ObjectHitResult
{
	/// <summary>Se soltó del suelo (<c>SetIsStatic(false)</c>): desde ahora lo mueve la física.</summary>
	public bool Uprooted;
	/// <summary><c>bWasDestroyed</c> de <c>ObjectDamage</c>.</summary>
	public bool Destroyed;
	/// <summary>Pasó a dibujarse con el modelo <c>_dam</c> (<c>m_bRenderDamaged</c>).</summary>
	public bool ModelChanged;
	/// <summary>Quedó invisible y sin colisión (destrozado o roto).</summary>
	public bool Removed;
	/// <summary>Se parte con el Breakable PLG (<c>g_breakMan.Add</c>); <see cref="BreakJustFaces"/> = cada triángulo suelto.</summary>
	public bool Break, BreakJustFaces;
	/// <summary><c>TryToExplode</c>: el objeto explota (<c>m_bCausesExplosion</c>).</summary>
	public bool Explode;
	/// <summary>Se dispara el efecto de partículas (<see cref="ObjectInfo.FxName"/>).</summary>
	public bool PlayFx;
	/// <summary>El efecto va en el punto del golpe (<c>m_vFxOffset.x &lt; −500</c>) en vez de en <see cref="ObjectInfo.FxOffset"/>.</summary>
	public bool FxAtHitPoint;
	/// <summary>Hidrante (<c>MI_FIRE_HYDRANT</c>) arrancado: chorro de agua (<c>TriggerWaterHydrant</c>).</summary>
	public bool HydrantWater;
	/// <summary>Una explosión empuja al objeto suelto (<see cref="DynamicObjectRules.BlastImpulse"/>).</summary>
	public bool BlastPush;
	/// <summary><c>CObject::Explode</c> de un objeto que no es rompible: sale despedido hacia arriba (<see cref="DynamicObjectState.ExplodeLaunchSpeed"/>).</summary>
	public bool ExplodeLaunch;
}

/// <summary>Qué golpea al objeto (decide la rama de <c>CPhysical::ProcessCollisionSectorList</c> o del arma).</summary>
public enum ObjectHitKind
{
	/// <summary>Un peatón (el jugador de Sandbox) que lo empuja: solo puede soltarlo.</summary>
	Ped,
	/// <summary>Un vehículo u otro objeto: daña (&gt; 20) y suelta.</summary>
	Vehicle,
	/// <summary>Una moto o bici: triple daño.</summary>
	Bike,
	/// <summary>Una bala.</summary>
	Bullet,
	/// <summary>Un golpe cuerpo a cuerpo (<c>WEAPON_UNARMED</c>…, daño del arma).</summary>
	Melee,
	/// <summary>Una explosión.</summary>
	Explosion,
}

/// <summary>
/// Estado de un <c>CObject</c> del mapa: vida, quieto o suelto, modelo dañado, roto. Port de <c>CObject::ObjectDamage</c>
/// (0x5A0D90), de la parte de objetos de <c>CPhysical::ProcessCollisionSectorList</c> (0x54BA60), de
/// <c>CWeapon::FireInstantHit</c>/<c>CBulletInfo::Update</c> y <c>CWorld::TriggerExplosionSectorList</c> (0x567750) para objetos.
/// </summary>
public sealed class DynamicObjectState
{
	public readonly string Model;
	public readonly ObjectInfo Info;
	/// <summary>¿Hay Breakable PLG en el atómico? Sin él, <c>BreakObject_c::Init</c> no hace nada (el objeto igual desaparece).</summary>
	public readonly bool HasBreakable;
	/// <summary>¿Tiene el DFF un atómico <c>_dam</c>? Sin él, "cambiar de modelo" deja de dibujarlo (<c>DeleteRwObject</c>).</summary>
	public readonly bool HasDamagedModel;
	/// <summary>Vidrio del IDE (<c>CGlass::IsObjectGlass</c>): lo rompe <c>CGlass</c>, no <c>ObjectDamage</c>.</summary>
	public readonly bool IsGlass;

	public float Health = DynamicObjectRules.InitialHealth;
	/// <summary><c>CEntity::m_bIsStatic</c>: quieto (sin física) hasta que algo lo arranca.</summary>
	public bool IsStatic = true;
	public bool RenderDamaged;
	/// <summary>Invisible y sin colisión (<c>!GetUsesCollision() &amp;&amp; !GetIsVisible()</c>).</summary>
	public bool Removed;
	public bool IsBroken;
	/// <summary><c>objectFlags.bIsExploded</c>.</summary>
	public bool IsExploded;

	public DynamicObjectState( string model, ObjectInfo info, bool hasBreakable, bool hasDamagedModel, bool isGlass )
	{
		Model = model; Info = info ?? throw new ArgumentNullException( nameof( info ) );
		HasBreakable = hasBreakable; HasDamagedModel = hasDamagedModel; IsGlass = isGlass;
	}

	/// <summary><c>SetObjectData</c>: masa ≥ 99998 = choques sin fuerza (<c>bDisableCollisionForce</c>), nunca se suelta.</summary>
	public bool DisableCollisionForce => Info.Immovable;
	/// <summary><c>physicalFlags.bExplosionProof</c> al crearse (inamovible y sin efecto de daño) o tras romperse.</summary>
	public bool ExplosionProof => (Info.Immovable && Info.DamageEffect == ObjectDamageEffect.None) || Removed;
	bool IsHydrant => string.Equals( Model, "fire_hydrant", StringComparison.OrdinalIgnoreCase );

	/// <summary>
	/// Un cuerpo choca con el objeto con <paramref name="intensity"/> (ver <see cref="DynamicObjectRules.HitIntensity"/>), por
	/// <c>ProcessCollisionSectorList</c>. Quieto: un peatón solo puede soltarlo (intensidad &gt; uproot); un vehículo u objeto
	/// además lo daña (&gt; 20 × 3 en moto). Suelto: lo daña igual (&gt; 20).
	/// </summary>
	public ObjectHitResult Collide( float intensity, ObjectHitKind kind )
	{
		var r = new ObjectHitResult();
		if ( Removed || intensity <= 0f ) return r;
		var info = Info;
		var isPed = kind == ObjectHitKind.Ped;
		if ( !isPed && Info.DamageEffect != ObjectDamageEffect.None )
		{
			var damage = (kind == ObjectHitKind.Bike ? DynamicObjectRules.BikeDamageMultiplier : 1f) * intensity;
			if ( damage > DynamicObjectRules.CollisionDamageThreshold )
			{
				Damage( damage, ObjectHitKind.Vehicle, ref r );
				if ( Removed ) return r; // el que chocó lo atraviesa
			}
		}
		if ( !IsStatic ) return r;
		if ( DisableCollisionForce || info.UprootLimit >= DynamicObjectRules.NeverUproot || intensity <= info.UprootLimit ) return r;
		if ( IsGlass ) return r; // CGlass::WindowRespondsToCollision: sin portar
		Uproot( ref r, true );
		return r;
	}

	/// <summary>
	/// Una bala (<c>CWeapon::FireInstantHit</c> 0x73BB4F): sin rompible (&lt; 200) la suelta si el uproot es ≤ 0 y la empuja; un
	/// rompible se daña con 151 (<c>BY_GUN</c>) o 151 × smash (<c>SMASHABLE</c>). En los dos casos, después, daño de bala (50).
	/// </summary>
	public ObjectHitResult Shot( out bool push )
	{
		var r = new ObjectHitResult();
		push = false;
		if ( Removed ) return r;
		if ( (byte)Info.DamageEffect < 200 )
		{
			if ( !DisableCollisionForce && Info.ColDamageMultiplier < 99.9f )
			{
				if ( IsStatic && Info.UprootLimit <= 0f ) Uproot( ref r, false );
				push = !IsStatic;
			}
		}
		else
		{
			switch ( Info.GunBreakMode )
			{
				case ObjectGunBreakMode.ByGun: Damage( DynamicObjectRules.GunBreakDamage, ObjectHitKind.Bullet, ref r ); break;
				case ObjectGunBreakMode.Smashable: Damage( Info.SmashMultiplier * DynamicObjectRules.GunBreakDamage, ObjectHitKind.Bullet, ref r ); break;
			}
		}
		Damage( DynamicObjectRules.BulletDamage, ObjectHitKind.Bullet, ref r );
		return r;
	}

	/// <summary>
	/// Un vehículo lo pisa sin llegar a 20 de intensidad (<c>ProcessCollisionSectorList</c>, <c>WEAPON_RUNOVERBYCAR</c>): si el
	/// efecto es de destrozar o romper (≥ 20) y el vehículo está por encima de la caja del objeto, 50 de daño.
	/// </summary>
	public ObjectHitResult RunOver()
	{
		var r = new ObjectHitResult();
		if ( (byte)Info.DamageEffect >= (byte)ObjectDamageEffect.SmashCompletely ) Damage( RunOverDamage, ObjectHitKind.Vehicle, ref r );
		return r;
	}

	/// <summary>Daño de un vehículo que pisa un objeto que se destroza (<see cref="RunOver"/>).</summary>
	public const float RunOverDamage = 50f;

	/// <summary>Golpe cuerpo a cuerpo con el daño del arma (<c>ObjectDamage</c> con un arma de mano).</summary>
	public ObjectHitResult Melee( float damage )
	{
		var r = new ObjectHitResult();
		Damage( damage, ObjectHitKind.Melee, ref r );
		return r;
	}

	/// <summary>
	/// Una explosión (<c>CWorld::TriggerExplosionSectorList</c> 0x567750) a <paramref name="strength"/> =
	/// <see cref="DynamicObjectRules.BlastStrength"/>: lo hace explotar si explota (<c>TryToExplode</c>); quieto, lo suelta si la
	/// "distancia visible" de la explosión pasa su uproot (o es <c>bar_barrier10</c>/<c>12</c>, <c>IsFence1Or2</c>) y si sigue
	/// quieto le hace un daño mínimo; suelto, lo empuja (<see cref="ObjectHitResult.BlastPush"/>, <see cref="DynamicObjectRules.BlastImpulse"/>)
	/// y le hace 300 × fuerza de daño de explosión.
	/// </summary>
	public ObjectHitResult Blast( float visibleDistance, float strength )
	{
		var r = new ObjectHitResult();
		if ( Removed ) return r;
		TryToExplode( ref r );
		if ( ExplosionProof || Removed ) return r;
		if ( IsStatic )
		{
			// APROXIMACIÓN: el juego mira bDisableTurnForce; los inamovibles (bDisableCollisionForce) no se mueven aunque se suelten.
			if ( !DisableCollisionForce && (visibleDistance > Info.UprootLimit || IsFence) && !IsGlass )
				Uproot( ref r, true );
			if ( IsStatic ) Damage( MathF.Min( 1f, strength ), ObjectHitKind.Explosion, ref r );
		}
		if ( IsStatic || Removed ) return r;
		r.BlastPush = !DisableCollisionForce;
		Damage( strength * DynamicObjectRules.BlastObjectDamage, ObjectHitKind.Explosion, ref r );
		return r;
	}

	bool IsFence => string.Equals( Model, "bar_barrier10", StringComparison.OrdinalIgnoreCase ) || string.Equals( Model, "bar_barrier12", StringComparison.OrdinalIgnoreCase );

	/// <summary><c>SetIsStatic(false)</c>; con <paramref name="hydrant"/> (choque, explosión) el hidrante suelta el chorro la primera vez.</summary>
	void Uproot( ref ObjectHitResult r, bool hydrant )
	{
		IsStatic = false;
		r.Uprooted = true;
		if ( !hydrant ) return;
		if ( IsHydrant && !IsExploded ) { r.HydrantWater = true; IsExploded = true; }
		else if ( !Info.CausesExplosion ) IsExploded = true;
	}

	/// <summary><c>CObject::TryToExplode</c> (0x59F2D0) + <c>CObject::Explode</c> (0x5A1340, sin la explosión, que pone el mount).</summary>
	bool TryToExplode( ref ObjectHitResult r )
	{
		if ( !Info.CausesExplosion || IsExploded ) return false;
		IsExploded = true;
		r.Explode = true;
		// Explode: un rompible recibe 10 000 de daño de explosión (se destroza); otro objeto salta (+0,5 m/paso hacia arriba y
		// ±0,0256 de costado, <see cref="ExplodeLaunchSpeed"/>) y queda suelto.
		if ( Info.DamageEffect == ObjectDamageEffect.Breakable || Info.DamageEffect == ObjectDamageEffect.BreakableRemoved )
			Damage( ExplodeSelfDamage, ObjectHitKind.Explosion, ref r );
		else if ( !DisableCollisionForce )
		{
			r.ExplodeLaunch = true;
			if ( IsStatic ) { IsStatic = false; r.Uprooted = true; }
		}
		if ( Info.FxType == ObjectFxType.PlayOnDestroyed && Info.FxName != null ) { r.PlayFx = true; r.FxAtHitPoint = false; }
		return true;
	}

	/// <summary><c>CObject::Explode</c>: daño que se hace un rompible al explotar.</summary>
	public const float ExplodeSelfDamage = 10000f;
	/// <summary><c>CObject::Explode</c>: velocidad que suma (m por paso): z = 0,5; x e y al azar en ±<see cref="ExplodeLaunchSideRand"/>.</summary>
	public const float ExplodeLaunchSpeed = 0.5f;
	public const float ExplodeLaunchSideRand = 0.0256f;

	/// <summary>Port de <c>CObject::ObjectDamage</c> (0x5A0D90) sin las excepciones de misión (muro de Big Smoke, montacargas).</summary>
	void Damage( float damage, ObjectHitKind kind, ref ObjectHitResult r )
	{
		if ( Removed ) return; // !GetUsesCollision()
		if ( kind == ObjectHitKind.Explosion && ExplosionProof ) return; // CanPhysicalBeDamaged
		var info = Info;
		Health = MathF.Max( 0f, Health - damage * info.ColDamageMultiplier );
		if ( info.DamageEffect == ObjectDamageEffect.None ) return;

		var destroyed = false;
		if ( damage * info.ColDamageMultiplier > DynamicObjectRules.DestroyDamage || Health == 0f )
		{
			switch ( info.DamageEffect )
			{
				case ObjectDamageEffect.ChangeModel:
					if ( !RenderDamaged ) { destroyed = true; r.ModelChanged = true; }
					RenderDamaged = true;
					break;
				case ObjectDamageEffect.SmashCompletely:
					Remove( ref r );
					destroyed = true;
					break;
				case ObjectDamageEffect.ChangeThenSmash:
					if ( RenderDamaged ) { Remove( ref r ); destroyed = true; }
					else { RenderDamaged = true; r.ModelChanged = true; }
					break;
				case ObjectDamageEffect.Breakable:
				case ObjectDamageEffect.BreakableRemoved:
					r.Break = HasBreakable;
					r.BreakJustFaces = damage * info.ColDamageMultiplier > info.SmashMultiplier * DynamicObjectRules.DestroyDamage;
					IsBroken = true;
					Remove( ref r );
					destroyed = true;
					break;
			}
			if ( Removed ) Health = 0f;
		}
		r.Destroyed |= destroyed;

		var exploded = destroyed && TryToExplode( ref r );
		if ( destroyed && exploded ) return;
		switch ( info.FxType )
		{
			case ObjectFxType.PlayOnHitDestroyed: break;
			case ObjectFxType.PlayOnDestroyed: if ( destroyed ) break; return;
			case ObjectFxType.PlayOnHit: if ( damage > 30f ) break; return;
			default: return;
		}
		if ( info.FxName == null ) return;
		r.PlayFx = true;
		r.FxAtHitPoint = info.FxOffset.X < -500f;
	}

	void Remove( ref ObjectHitResult r )
	{
		Removed = true;
		IsStatic = true;
		r.Removed = true;
	}

	/// <summary>Como nuevo (el dummy lo vuelve a crear: <see cref="DynamicObjectRules.ShouldRevertToDummy"/>).</summary>
	public void Reset()
	{
		Health = DynamicObjectRules.InitialHealth;
		IsStatic = true; RenderDamaged = false; Removed = false; IsBroken = false; IsExploded = false;
	}
}

/// <summary>Un trozo de un objeto roto (<c>BreakGroup_t</c>): sus triángulos alrededor de su centro y cómo sale volando.</summary>
public sealed class BreakGroup
{
	/// <summary>Material del Breakable PLG (textura del grupo).</summary>
	public int Material;
	/// <summary>Vértices de los triángulos (3 por triángulo), relativos a <see cref="Center"/>, en el espacio del objeto.</summary>
	public readonly List<RwV3> Positions = new List<RwV3>();
	public readonly List<RwV2> TexCoords = new List<RwV2>();
	/// <summary>Color del vértice × color del material (<c>SetBreakInfo</c>, sin el ambiente del cuadro, que suma el mount).</summary>
	public readonly List<RwV3> Colors = new List<RwV3>();
	/// <summary>Centro de la caja del grupo en el espacio del objeto (<c>CalcGroupCenter</c>).</summary>
	public RwV3 Center;
	/// <summary>Caja del grupo relativa al centro.</summary>
	public RwV3 Min, Max;
	/// <summary>Medio espesor por el eje más delgado (<c>m_BoundingSize</c>): la altura a la que se apoya en el suelo.</summary>
	public float BoundingSize;
	/// <summary>Eje más delgado (<c>BreakGroupType</c>): 0 = x (<c>RIGHT</c>), 1 = y (<c>UP</c>), 2 = z (<c>AT</c>); se acuesta con ese eje hacia la normal del suelo.</summary>
	public int ThinAxis;
	/// <summary>Velocidad inicial en el mundo, del juego (m por paso).</summary>
	public RwV3 Velocity;
	/// <summary>Giro inicial: grados por paso alrededor de <see cref="RotationAxis"/> (espacio del objeto, <c>rwCOMBINEPRECONCAT</c>).</summary>
	public float RotationSpeed;
	public RwV3 RotationAxis;
	/// <summary>Cuadros que vive (<c>m_FramesToLive</c>); se desvanece con alfa = cuadros × 2 (× 8 por caras).</summary>
	public int FramesToLive;
	public int TriangleCount => Positions.Count / 3;
}

/// <summary>
/// <c>BreakObject_c::Init</c> sin el dibujo: <c>SetBreakInfo</c> (0x59D7F0, un grupo por material o por triángulo),
/// <c>CalcGroupCenter</c> (0x59D190) y <c>SetGroupData</c> (0x59D570, velocidad de <c>object.dat</c> + azar, giro de 3–6°/paso).
/// </summary>
public static class BreakPieces
{
	/// <summary>Cuadros de vida: 256 + azar(0..32) (<c>SetBreakInfo</c>).</summary>
	public const int FramesToLive = 256;
	public const int FramesToLiveRand = 32;
	/// <summary><c>BreakObject_c::Update</c>: gravedad de los trozos, m por paso² (= 1/125).</summary>
	public const float Gravity = 1f / 125f;

	/// <summary>
	/// Los grupos de un rompible. <paramref name="justFaces"/>: un grupo por triángulo (destrozado) en vez de uno por material.
	/// <paramref name="random"/> reemplaza a <c>CGeneral::GetRandomNumberInRange</c>.
	/// </summary>
	public static List<BreakGroup> Build( DffBreakable info, bool justFaces, RwV3 breakVelocity, float velocityRand, Random random )
	{
		if ( info == null ) throw new ArgumentNullException( nameof( info ) );
		var count = justFaces ? info.Triangles.Length : info.Materials.Length;
		var groups = new List<BreakGroup>( count );
		for ( var i = 0; i < count; i++ )
			groups.Add( new BreakGroup { Material = -1, FramesToLive = FramesToLive + Range( random, 0, FramesToLiveRand ) } );

		for ( var t = 0; t < info.Triangles.Length; t++ )
		{
			var tri = info.Triangles[t];
			var g = groups[justFaces ? t : tri.Material];
			g.Material = tri.Material;
			var m = info.Materials[tri.Material];
			foreach ( var v in new[] { tri.V0, tri.V1, tri.V2 } )
			{
				g.Positions.Add( info.Positions[v] );
				g.TexCoords.Add( info.TexCoords[v] );
				var c = info.Colors[v];
				g.Colors.Add( new RwV3( c.R * m.R, c.G * m.G, c.B * m.B ) );
			}
		}
		groups.RemoveAll( g => g.Positions.Count == 0 );

		foreach ( var g in groups )
		{
			CalcGroupCenter( g );
			var v = breakVelocity;
			if ( velocityRand != 0f )
				v = new RwV3( v.X + Range( random, -velocityRand, velocityRand ), v.Y + Range( random, -velocityRand, velocityRand ), v.Z + Range( random, -velocityRand, velocityRand ) );
			g.Velocity = v;
			g.RotationSpeed = Range( random, 3f, 6f );
			var axis = new RwV3( Range( random, -1f, 1f ), Range( random, -1f, 1f ), Range( random, -1f, 1f ) );
			var len = axis.Length;
			g.RotationAxis = len > 1e-6f ? axis * (1f / len) : new RwV3( 0f, 0f, 1f );
		}
		return groups;
	}

	static void CalcGroupCenter( BreakGroup g )
	{
		var min = new RwV3( 9999999f, 9999999f, 9999999f );
		var max = new RwV3( -9999999f, -9999999f, -9999999f );
		foreach ( var p in g.Positions )
		{
			min = new RwV3( MathF.Min( min.X, p.X ), MathF.Min( min.Y, p.Y ), MathF.Min( min.Z, p.Z ) );
			max = new RwV3( MathF.Max( max.X, p.X ), MathF.Max( max.Y, p.Y ), MathF.Max( max.Z, p.Z ) );
		}
		var c = (min + max) * 0.5f;
		for ( var i = 0; i < g.Positions.Count; i++ ) g.Positions[i] = g.Positions[i] - c;
		g.Center = c;
		g.Min = min - c;
		g.Max = max - c;
		float w = max.X - min.X, l = max.Y - min.Y, h = max.Z - min.Z;
		// El eje más delgado (en el juego elige right/up/at para apoyarlo de plano en el suelo).
		g.ThinAxis = w <= l && w <= h ? 0 : l <= w && l <= h ? 1 : 2;
		g.BoundingSize = (g.ThinAxis == 0 ? w : g.ThinAxis == 1 ? l : h) / 2f;
	}

	/// <summary><c>CGeneral::GetRandomNumberInRange</c> (float en [min, max), entero en [min, max)).</summary>
	static float Range( Random r, float min, float max ) => min + (float)r.NextDouble() * (max - min);
	static int Range( Random r, int min, int max ) => max <= min ? min : r.Next( min, max );
}
