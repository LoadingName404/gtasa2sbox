namespace GtaSa.Mount;

/// <summary>
/// Efectos de los objetos dinámicos (tarea 02o). APROXIMACIÓN: el juego usa sus sistemas de partículas (<c>effects.fxp</c>,
/// <c>g_fxMan.CreateFxSystem( m_pFxSystemBP )</c>) con el nombre de <c>object.dat</c>; el lector de <c>effects.fxp</c> no existe
/// todavía, así que cada nombre usa el prefab de efecto del motor de s&amp;box que más se le parece. Locales (no van por red).
/// </summary>
public static class GtaObjectFx
{
	/// <summary>Nombre de efecto de object.dat → prefab del motor (<c>core/prefabs</c>).</summary>
	static string PrefabFor( string fxName ) => fxName?.ToLowerInvariant() switch
	{
		"explosion_crate" => "prefabs/surface/wood_bullet.prefab",     // astillas de una caja
		"explosion_door" => "prefabs/surface/wood_bullet.prefab",
		"tree_hit_fir" => "prefabs/surface/wood_bullet.prefab",        // hojas y astillas
		"tree_hit_palm" => "prefabs/surface/wood_bullet.prefab",
		"water_hydrant" => "prefabs/effects/water/splash_large.prefab", // chorro del hidrante
		"explosion_medium" => "prefabs/engine/explosion_med.prefab",
		_ => "prefabs/surface/default-bullet.prefab",
	};

	/// <summary>El efecto <paramref name="fxName"/> de object.dat en <paramref name="posSbox"/>, mirando a <paramref name="dirSbox"/>.</summary>
	public static void Play( Scene scene, string fxName, Vector3 posSbox, Vector3 dirSbox )
	{
		var rot = dirSbox.Length > 0.01f ? Rotation.LookAt( -dirSbox ) : Rotation.LookAt( Vector3.Up );
		var go = Spawn( scene, PrefabFor( fxName ), new Transform( posSbox, rot ) );
		if ( go == null ) return;
		// Solo el efecto visual: el daño lo decide el juego (object.dat), no el prefab.
		foreach ( var damage in go.Components.GetAll<RadiusDamage>( FindMode.EverythingInSelfAndDescendants ) ) damage.Destroy();
		go.Enabled = true;
	}

	/// <summary>
	/// <c>CObject::Explode</c> → <c>CExplosion::AddExplosion( EXPLOSION_OBJECT )</c>: la explosión mediana del motor con su daño
	/// en el radio del juego (<paramref name="radiusSbox"/>). APROXIMACIÓN: daño y fuerza los del prefab.
	/// </summary>
	public static void Explosion( Scene scene, Vector3 posSbox, float radiusSbox, GameObject source )
	{
		var go = Spawn( scene, "prefabs/engine/explosion_med.prefab", new Transform( posSbox ) );
		if ( go == null ) return;
		foreach ( var damage in go.Components.GetAll<RadiusDamage>( FindMode.EverythingInSelfAndDescendants ) )
		{
			damage.Radius = radiusSbox;
			damage.Ignore = source;
			damage.DamageTags ??= new();
			damage.DamageTags.Add( "explosion" );
		}
		go.Enabled = true;
	}

	static GameObject Spawn( Scene scene, string path, Transform transform )
	{
		if ( scene == null ) return null;
		var prefab = ResourceLibrary.Get<PrefabFile>( path );
		if ( prefab == null )
		{
			Log.Warning( $"[gtasa] objetos: falta el prefab {path}" );
			return null;
		}
		var go = GameObject.Clone( prefab, new CloneConfig { Transform = transform, StartEnabled = false } );
		if ( !go.IsValid() ) return null;
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.NetworkMode = NetworkMode.Never;
		return go;
	}
}
