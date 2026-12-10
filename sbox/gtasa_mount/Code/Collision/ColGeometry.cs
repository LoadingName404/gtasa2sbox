using GtaSa.Formats.Col;

namespace GtaSa.Mount;

/// <summary>
/// Pasa un <see cref="ColModel"/> a la geometría de colisión del <c>Model.Builder</c>: una sola malla de triángulos
/// (<c>AddCollisionMesh</c>) con su material por triángulo.
/// <list type="bullet">
/// <item><b>Malla:</b> los triángulos se invierten (A, C, B): las caras de COL son horarias vistas desde su normal y la
/// colisión de s&amp;box es de <b>un solo lado</b> (<see cref="GtaSpaceSbox.FlipColWinding"/>).</item>
/// <item><b>Cajas:</b> 12 triángulos hacia afuera. Exactas.</item>
/// <item><b>Esferas:</b> APROXIMACIÓN: icosfera de 80 triángulos inscrita (hasta ~7 % menos de radio entre caras). El builder
/// tiene <c>AddCollisionSphere</c>/<c>AddCollisionBox</c>, pero sin superficie por primitiva y sin forma de saber qué
/// primitiva tocó una traza; como malla, cada triángulo conserva la superficie del juego (<see cref="CollisionSurfaces"/>).</item>
/// </list>
/// Todo en el espacio local del modelo, en pulgadas (<see cref="GtaSpaceSbox.ToSbox(GtaSa.Formats.Dff.RwV3)"/>).
/// </summary>
static class ColGeometry
{
	/// <summary>Agrega la colisión de <paramref name="col"/> a las listas. Devuelve la tabla de superficies (cerrada) o null si no hay triángulos.</summary>
	public static CollisionSurfaces Build( ColModel col, List<Vector3> verts, List<int> indices )
	{
		var table = new CollisionSurfaces();

		// Malla de triángulos
		var baseIndex = verts.Count;
		foreach ( var v in col.Vertices ) verts.Add( GtaSpaceSbox.ToSbox( v ) );
		foreach ( var t in col.Triangles )
		{
			if ( t.A == t.B || t.B == t.C || t.A == t.C ) continue; // degenerado (el juego lo ignora al intersecar)
			int a = baseIndex + t.A, b = baseIndex + (GtaSpaceSbox.FlipColWinding ? t.C : t.B), c = baseIndex + (GtaSpaceSbox.FlipColWinding ? t.B : t.C);
			indices.Add( a ); indices.Add( b ); indices.Add( c );
			table.Add( t.Material, t.Light, verts[a], verts[b], verts[c] );
		}

		foreach ( var box in col.Boxes ) AddBox( table, verts, indices, GtaSpaceSbox.ToSbox( box.Min ), GtaSpaceSbox.ToSbox( box.Max ), box.Surface.Material, box.Surface.Light );
		foreach ( var s in col.Spheres ) AddSphere( table, verts, indices, GtaSpaceSbox.ToSbox( s.Center ), GtaSpaceSbox.ToSbox( s.Radius ), s.Surface.Material, s.Surface.Light );

		if ( table.Count == 0 ) return null;
		table.Finish();
		return table;
	}

	/// <summary>Triángulo con la cara frontal hacia <paramref name="outward"/> (antihorario visto desde ahí, como pide s&amp;box).</summary>
	static void AddTri( CollisionSurfaces table, List<Vector3> verts, List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, byte material, byte light )
	{
		if ( Vector3.Dot( Vector3.Cross( b - a, c - a ), outward ) < 0 ) (b, c) = (c, b);
		var i = verts.Count;
		verts.Add( a ); verts.Add( b ); verts.Add( c );
		indices.Add( i ); indices.Add( i + 1 ); indices.Add( i + 2 );
		table.Add( material, light, a, b, c );
	}

	static void AddBox( CollisionSurfaces table, List<Vector3> verts, List<int> indices, Vector3 min, Vector3 max, byte material, byte light )
	{
		// Si el archivo trae min > max en algún eje, se ordena (el juego trata la caja por sus extremos).
		var lo = new Vector3( MathF.Min( min.x, max.x ), MathF.Min( min.y, max.y ), MathF.Min( min.z, max.z ) );
		var hi = new Vector3( MathF.Max( min.x, max.x ), MathF.Max( min.y, max.y ), MathF.Max( min.z, max.z ) );
		Vector3 P( int x, int y, int z ) => new Vector3( x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z );

		void Quad( Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n )
		{
			AddTri( table, verts, indices, p0, p1, p2, n, material, light );
			AddTri( table, verts, indices, p0, p2, p3, n, material, light );
		}
		Quad( P( 0, 0, 0 ), P( 1, 0, 0 ), P( 1, 1, 0 ), P( 0, 1, 0 ), new Vector3( 0, 0, -1 ) );
		Quad( P( 0, 0, 1 ), P( 1, 0, 1 ), P( 1, 1, 1 ), P( 0, 1, 1 ), new Vector3( 0, 0, 1 ) );
		Quad( P( 0, 0, 0 ), P( 1, 0, 0 ), P( 1, 0, 1 ), P( 0, 0, 1 ), new Vector3( 0, -1, 0 ) );
		Quad( P( 0, 1, 0 ), P( 1, 1, 0 ), P( 1, 1, 1 ), P( 0, 1, 1 ), new Vector3( 0, 1, 0 ) );
		Quad( P( 0, 0, 0 ), P( 0, 1, 0 ), P( 0, 1, 1 ), P( 0, 0, 1 ), new Vector3( -1, 0, 0 ) );
		Quad( P( 1, 0, 0 ), P( 1, 1, 0 ), P( 1, 1, 1 ), P( 1, 0, 1 ), new Vector3( 1, 0, 0 ) );
	}

	// Icosfera unitaria de una subdivisión (42 vértices, 80 caras), calculada una vez.
	static Vector3[] _icoVerts;
	static int[] _icoFaces;

	static void BuildIcosphere()
	{
		var t = (1f + MathF.Sqrt( 5f )) / 2f;
		var v = new List<Vector3>
		{
			new( -1, t, 0 ), new( 1, t, 0 ), new( -1, -t, 0 ), new( 1, -t, 0 ),
			new( 0, -1, t ), new( 0, 1, t ), new( 0, -1, -t ), new( 0, 1, -t ),
			new( t, 0, -1 ), new( t, 0, 1 ), new( -t, 0, -1 ), new( -t, 0, 1 ),
		};
		for ( var i = 0; i < v.Count; i++ ) v[i] = v[i].Normal;
		int[] f =
		{
			0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
			1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
			3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
			4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
		};
		var mid = new Dictionary<(int, int), int>();
		int Mid( int a, int b )
		{
			var key = a < b ? (a, b) : (b, a);
			if ( mid.TryGetValue( key, out var m ) ) return m;
			v.Add( ((v[a] + v[b]) * 0.5f).Normal );
			return mid[key] = v.Count - 1;
		}
		var faces = new List<int>();
		for ( var i = 0; i < f.Length; i += 3 )
		{
			int a = f[i], b = f[i + 1], c = f[i + 2];
			int ab = Mid( a, b ), bc = Mid( b, c ), ca = Mid( c, a );
			faces.AddRange( new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca } );
		}
		_icoVerts = v.ToArray();
		_icoFaces = faces.ToArray();
	}

	static void AddSphere( CollisionSurfaces table, List<Vector3> verts, List<int> indices, Vector3 center, float radius, byte material, byte light )
	{
		if ( _icoVerts == null ) BuildIcosphere();
		if ( radius <= 0 ) return;
		for ( var i = 0; i < _icoFaces.Length; i += 3 )
		{
			var a = center + _icoVerts[_icoFaces[i]] * radius;
			var b = center + _icoVerts[_icoFaces[i + 1]] * radius;
			var c = center + _icoVerts[_icoFaces[i + 2]] * radius;
			AddTri( table, verts, indices, a, b, c, (a + b + c) / 3f - center, material, light );
		}
	}
}
