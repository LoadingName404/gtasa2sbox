using System.Runtime.CompilerServices;
using GtaSa.Formats.Data;

namespace GtaSa.Mount;

/// <summary>
/// Superficies de la malla de colisión de un modelo (tarea 02c). Cada triángulo de colisión trae el material del juego
/// (<c>eSurfaceType</c>, índice de <c>surfinfo.dat</c>) y su luz (<c>tColLighting</c>):
/// <list type="bullet">
/// <item>Para s&amp;box: un material por triángulo (<c>AddCollisionMesh( verts, idx, materials )</c>) con el surface de s&amp;box
/// que corresponde (<see cref="SboxSurfaceFor"/>, tabla de la 02n). APROXIMACIÓN: solo afecta lo que s&amp;box hace por su
/// cuenta (pisadas, impactos); el juego usa su propia superficie.</item>
/// <item>Para el juego: esta tabla, consultada con el resultado de una traza (<see cref="FromTrace"/>). Es lo que el juego
/// lee de <c>CColPoint::m_nSurfaceTypeB</c>/<c>m_nLightingB</c>.</item>
/// </list>
/// <para>
/// <c>SceneTraceResult.Triangle</c> no sigue el orden en que se agregaron los triángulos (la física los reordena y descarta
/// los degenerados) sino el de <c>PhysicsShape.Triangulate</c> (<c>LECCIONES_NFSC.md</c> §3.2). Así que la primera vez que se
/// consulta una forma se arma la correspondencia triángulo de la física → material por el centro de cada triángulo. Para no
/// guardar la geometría, la tabla conserva solo una clave por triángulo (centro cuantizado a 1/16 de pulgada, ordenadas).
/// </para>
/// </summary>
public sealed class CollisionSurfaces
{
	/// <summary>Lo que el juego sabe de un triángulo de colisión que tocó una traza.</summary>
	public readonly struct Hit
	{
		/// <summary>Material del juego (<c>eSurfaceType</c>, 0..178).</summary>
		public readonly int Material;
		/// <summary><c>tColLighting</c>: nibble bajo luz de día (0–15), alto luz de noche.</summary>
		public readonly byte Light;

		public Hit( int material, byte light ) { Material = material; Light = light; }

		/// <summary>Nombre en <c>surfinfo.dat</c> (<c>TARMAC</c>, <c>GRASS_SHORT_LUSH</c>…).</summary>
		public string Name => GtaSurfaces.Name( Material );
		/// <summary>Fila de <c>surfinfo.dat</c> (agarre, agua, cristal, pasos…); null si la tabla no se cargó.</summary>
		public SurfaceInfo Info => GtaSurfaces.Info( Material );
	}

	/// <summary>Materiales del juego usados, en el orden de <c>AddSurface</c> (el índice de un triángulo es la posición aquí).</summary>
	public readonly List<byte> Palette = new();
	/// <summary>Índice en <see cref="Palette"/> de cada triángulo, en el orden de <c>AddCollisionMesh</c>.</summary>
	public readonly List<byte> Materials = new();

	readonly List<byte> lights = new();
	readonly List<long> centers = new();
	readonly Dictionary<byte, byte> paletteIndex = new();

	long[] sortedKeys;
	ushort[] sortedValues; // palette | light << 8

	/// <summary>Cantidad de triángulos agregados.</summary>
	public int Count => Materials.Count;

	/// <summary>Agrega un triángulo (vértices locales del modelo, pulgadas). Devuelve su índice de material.</summary>
	public byte Add( byte material, byte light, Vector3 a, Vector3 b, Vector3 c )
	{
		if ( !paletteIndex.TryGetValue( material, out var m ) )
		{
			m = (byte)Palette.Count; // a lo sumo 179 materiales distintos
			Palette.Add( material );
			paletteIndex[material] = m;
		}
		Materials.Add( m );
		lights.Add( light );
		centers.Add( Key( (a + b + c) / 3f ) );
		return m;
	}

	/// <summary>Cierra la tabla: ordena las claves para las consultas. Llamar una vez, tras el último <see cref="Add"/>.</summary>
	public void Finish()
	{
		var n = centers.Count;
		var order = new int[n];
		var keys = new long[n];
		for ( var i = 0; i < n; i++ ) { order[i] = i; keys[i] = centers[i]; }
		// Estable: con el mismo centro gana el primer triángulo (como TryAdd).
		Array.Sort( order, ( x, y ) => keys[x] != keys[y] ? keys[x].CompareTo( keys[y] ) : x.CompareTo( y ) );
		sortedKeys = new long[n];
		sortedValues = new ushort[n];
		for ( var i = 0; i < n; i++ )
		{
			var t = order[i];
			sortedKeys[i] = keys[t];
			sortedValues[i] = (ushort)(Materials[t] | lights[t] << 8);
		}
		centers.Clear();
	}

	// 21 bits por eje con signo (±1 048 576 celdas de 1/16 de pulgada = ±1,6 km): sobra para un modelo local.
	const int Bias = 1 << 20;

	static long Key( Vector3 p ) => Pack( (int)MathF.Round( p.x * 16f ), (int)MathF.Round( p.y * 16f ), (int)MathF.Round( p.z * 16f ) );

	static long Pack( int x, int y, int z ) => ((long)(x + Bias) << 42) | ((long)(y + Bias) << 21) | (long)(z + Bias);

	/// <summary>Valor (paleta | luz &lt;&lt; 8) del triángulo con esa clave, o -1. Prueba las celdas vecinas por el redondeo de borde.</summary>
	int Find( int x, int y, int z )
	{
		var exact = Lookup( x, y, z );
		if ( exact >= 0 ) return exact;
		for ( var dx = -1; dx <= 1; dx++ )
			for ( var dy = -1; dy <= 1; dy++ )
				for ( var dz = -1; dz <= 1; dz++ )
				{
					if ( dx == 0 && dy == 0 && dz == 0 ) continue;
					var v = Lookup( x + dx, y + dy, z + dz );
					if ( v >= 0 ) return v;
				}
		return -1;
	}

	int Lookup( int x, int y, int z )
	{
		var i = Array.BinarySearch( sortedKeys, Pack( x, y, z ) );
		if ( i < 0 ) return -1;
		while ( i > 0 && sortedKeys[i - 1] == sortedKeys[i] ) i--; // el primero con esa clave
		return sortedValues[i];
	}

	/// <summary>Superficie de s&amp;box de un material del juego (<see cref="SurfaceMap"/>, 02n); <c>default</c> si no hay.</summary>
	public static Surface SboxSurfaceFor( byte material )
	{
		var name = SurfaceMap.Sbox( GtaSurfaces.Name( material ) );
		return (name != null ? Surface.FindByName( name ) : null) ?? Surface.FindByName( "default" );
	}

	// ---------------------------------------------------------------- consulta

	// No readonly: el hotload conserva los readonly viejos (LECCIONES_NFSC.md §5.4).
	static Dictionary<string, CollisionSurfaces> byModel = new();
	static ConditionalWeakTable<PhysicsShape, ushort[]> shapeMaps = new();

	/// <summary>Registra la tabla de un modelo (por su nombre, el de <c>Model.Builder.WithName</c>).</summary>
	public static void Register( string modelName, CollisionSurfaces s )
	{
		lock ( byModel ) byModel[modelName.ToLowerInvariant()] = s;
	}

	/// <summary>Tabla registrada para un modelo, o null si no tiene (sin colisión del juego).</summary>
	public static CollisionSurfaces ForModel( Model model )
	{
		if ( model == null ) return null;
		lock ( byModel )
		{
			if ( model.Name != null && byModel.TryGetValue( model.Name.ToLowerInvariant(), out var s ) ) return s;
			if ( model.ResourcePath != null && byModel.TryGetValue( model.ResourcePath.ToLowerInvariant(), out s ) ) return s;
		}
		return null;
	}

	/// <summary>
	/// Superficie del juego del triángulo que tocó una traza contra la colisión de un modelo del mount. Null si la traza no
	/// tocó un modelo con tabla (otro objeto, el piso de una escena de prueba) o si el triángulo no se encontró.
	/// </summary>
	public static Hit? FromTrace( in SceneTraceResult tr )
	{
		if ( !tr.Hit || tr.Shape == null || tr.Triangle < 0 ) return null;
		var go = tr.GameObject ?? tr.Shape.Body?.GameObject;
		if ( go == null ) return null;
		var model = go.Components.Get<ModelCollider>( FindMode.EverythingInSelfAndAncestors )?.Model
			?? go.Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndAncestors )?.Model;
		var table = ForModel( model );
		if ( table == null || table.sortedKeys == null ) return null;

		var map = shapeMaps.GetValue( tr.Shape, table.BuildMap );
		if ( tr.Triangle >= map.Length ) return null;
		var v = map[tr.Triangle];
		return (v & 0xFF) == 0xFF ? null : new Hit( table.Palette[v & 0xFF], (byte)(v >> 8) );
	}

	/// <summary>Valor (paleta | luz &lt;&lt; 8) de cada triángulo de la física (orden de <c>Triangulate</c>); paleta 0xFF = sin pareja.</summary>
	ushort[] BuildMap( PhysicsShape shape )
	{
		shape.Triangulate( out var v, out var idx );
		var map = new ushort[idx.Length / 3];
		var missing = 0;
		for ( var i = 0; i < map.Length; i++ )
		{
			var c = (v[idx[i * 3]] + v[idx[i * 3 + 1]] + v[idx[i * 3 + 2]]) / 3f;
			var f = Find( (int)MathF.Round( c.x * 16f ), (int)MathF.Round( c.y * 16f ), (int)MathF.Round( c.z * 16f ) );
			if ( f < 0 ) { map[i] = 0xFF; missing++; }
			else map[i] = (ushort)f;
		}
		if ( missing > 0 ) Log.Warning( $"[gtasa] colisión: {missing} de {map.Length} triángulos de la física sin superficie" );
		return map;
	}
}
