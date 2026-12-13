using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Rw;

namespace GtaSa.Formats.Dff;

/// <summary>Flags de geometría de RenderWare (<c>rpGEOMETRY*</c>).</summary>
[Flags]
public enum DffGeometryFlags : uint
{
	TriStrip = 0x01,
	Positions = 0x02,
	Textured = 0x04,
	Prelit = 0x08,
	Normals = 0x10,
	Light = 0x20,
	ModulateMaterialColor = 0x40,
	Textured2 = 0x80,
	Native = 0x01000000,
}

/// <summary>Una malla del Bin Mesh PLG: material e índices (lista de triángulos o tira, según la cabecera).</summary>
public sealed class DffMeshSplit
{
	public int Material { get; internal set; }
	public int[] Indices { get; internal set; }
}

/// <summary>
/// Bin Mesh PLG (0x50E): la geometría partida por material, tal como la dibuja el juego. Cabecera
/// <c>u32 flags (0 lista, 1 tira), u32 nº mallas, u32 nº índices</c>; por malla <c>u32 nº índices, u32 material</c> y
/// los índices en u32 (librw <c>readMesh</c>).
/// </summary>
public sealed class DffBinMesh
{
	public bool IsTriStrip { get; internal set; }
	public int TotalIndices { get; internal set; }
	public List<DffMeshSplit> Splits { get; } = new List<DffMeshSplit>();
}

/// <summary>
/// Geometría de RenderWare (chunk 0x0F). Todo en el espacio del juego (metros, Z arriba), sin convertir.
/// <para>
/// Struct (librw <c>Geometry::streamRead</c>): <c>u32 flags, i32 nº triángulos, i32 nº vértices, i32 nº morph targets</c>;
/// [3 × f32 surface props si la versión es &lt; 3.4]; si no es nativa: [prelight RwRGBA × nv], nº de juegos UV ×
/// (RwTexCoords × nv), triángulos (4 × u16: v1, v0, material, v2); y por morph target: esfera, <c>i32 hay posiciones,
/// i32 hay normales</c>, posiciones y normales. Después: Material List y Extension (Bin Mesh, colores nocturnos, 2DFX…).
/// </para>
/// </summary>
public sealed class DffGeometry
{
	public DffGeometryFlags Flags { get; internal set; }
	public int VertexCount { get; internal set; }
	public int TriangleCount { get; internal set; }
	public int MorphTargetCount { get; internal set; }
	public int TexCoordSetCount { get; internal set; }

	public RwV3[] Positions { get; internal set; }
	/// <summary>Normales por vértice (null si la geometría no las trae: casi todo el mapa).</summary>
	public RwV3[] Normals { get; internal set; }
	/// <summary>Prelight de día (luz horneada), null si no está <c>rpGEOMETRYPRELIT</c>.</summary>
	public RwRgba[] Prelit { get; internal set; }
	/// <summary>Prelight de noche (plugin 0x0253F2F9, <c>CCustomBuildingDNPipeline</c>); null si no lo hay.</summary>
	public RwRgba[] NightColors { get; internal set; }
	public List<RwV2[]> TexCoords { get; } = new List<RwV2[]>();
	/// <summary>Triángulos del Struct (con material). Puede venir vacío si solo está el Bin Mesh.</summary>
	public DffTriangle[] Triangles { get; internal set; } = Array.Empty<DffTriangle>();
	public RwSphere BoundingSphere { get; internal set; }

	public List<DffMaterial> Materials { get; } = new List<DffMaterial>();
	/// <summary>Materiales de la lista que reutilizan uno anterior (índice ≥ 0 en el Struct de la Material List).</summary>
	public int InstancedMaterials { get; internal set; }
	public DffBinMesh BinMesh { get; internal set; }
	public List<Dff2dEffect> Effects2d { get; } = new List<Dff2dEffect>();

	public bool HasSkin { get; internal set; }
	public bool HasBreakable { get; internal set; }
	/// <summary>Datos crudos del Breakable PLG (objetos rompibles; los usará quien porte <c>BreakablePlugin</c>).</summary>
	public byte[] BreakableData { get; internal set; }
	/// <summary>El Breakable PLG decodificado (tarea 02o, <see cref="DffBreakable"/>), o null si la geometría no lo trae.</summary>
	public DffBreakable ReadBreakable() => HasBreakable ? DffBreakable.Parse( BreakableData ) : null;
	public uint LibraryVersion { get; internal set; }

	public bool IsNative => (Flags & DffGeometryFlags.Native) != 0;
	public bool ModulateMaterialColor => (Flags & DffGeometryFlags.ModulateMaterialColor) != 0;

	internal static DffGeometry Read( byte[] data, int body, int end, DffFile file )
	{
		var g = new DffGeometry();
		var gotStruct = false;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			switch ( c.Type )
			{
				case RwChunkId.Struct when !gotStruct:
					gotStruct = true;
					g.LibraryVersion = RwChunkHeader.DecodeVersion( c.Version );
					g.ReadStruct( data, c.Body, c.End );
					break;
				case RwChunkId.MaterialList:
					g.ReadMaterialList( data, c.Body, c.End, file );
					break;
				case RwChunkId.Extension:
					foreach ( var e in RwChunks.Children( data, c.Body, c.End ) )
					{
						file.Count( "geometry", e.Type );
						switch ( e.Type )
						{
							case RwChunkId.BinMeshPlg: g.ReadBinMesh( data, e.Body, e.End ); break;
							case RwChunkId.ExtraVertColour: g.ReadNightColors( data, e.Body, e.End ); break;
							case RwChunkId.TwoDEffect: g.Effects2d.AddRange( Dff2dEffect.ReadAll( data, e.Body, e.End ) ); break;
							case RwChunkId.SkinPlg: g.HasSkin = true; break;
							case RwChunkId.Breakable:
								// gta-reversed BreakableStreamRead (0x59CEC0): u32 cabecera; 0 = sin datos (casi todas las geometrías).
								if ( e.Size >= 4 && new RwReader( data, e.Body, e.End ).U32() != 0 )
								{
									g.HasBreakable = true;
									g.BreakableData = new RwReader( data, e.Body, e.End ).Bytes( e.Size );
								}
								break;
						}
					}
					break;
			}
		}
		if ( !gotStruct ) throw new InvalidDataException( "Geometría sin Struct." );
		if ( g.Materials.Count == 0 && g.TriangleCount > 0 ) throw new InvalidDataException( "Geometría con triángulos y sin materiales." );
		g.Validate();
		return g;
	}

	void ReadStruct( byte[] data, int body, int end )
	{
		var r = new RwReader( data, body, end );
		var rawFlags = r.U32();
		TriangleCount = r.I32();
		VertexCount = r.I32();
		MorphTargetCount = r.I32();
		if ( TriangleCount < 0 || VertexCount < 0 || VertexCount > 0x10000 || MorphTargetCount < 1 )
			throw new InvalidDataException( $"Geometría con cuentas inválidas (tri {TriangleCount}, vért {VertexCount}, morph {MorphTargetCount})." );
		Flags = (DffGeometryFlags)(rawFlags & 0xFF00FFFF);
		// librw Geometry::create: nº de juegos UV en los bits 16–23; si es 0, 1 con TEXTURED y 2 con TEXTURED2.
		TexCoordSetCount = (int)((rawFlags >> 16) & 0xFF);
		if ( TexCoordSetCount == 0 )
			TexCoordSetCount = (Flags & DffGeometryFlags.Textured) != 0 ? 1 : (Flags & DffGeometryFlags.Textured2) != 0 ? 2 : 0;
		if ( LibraryVersion < 0x34000 ) r.Skip( 12 );

		if ( !IsNative )
		{
			if ( (Flags & DffGeometryFlags.Prelit) != 0 )
			{
				Prelit = new RwRgba[VertexCount];
				for ( var i = 0; i < VertexCount; i++ ) Prelit[i] = r.Rgba();
			}
			for ( var s = 0; s < TexCoordSetCount; s++ )
			{
				var uv = new RwV2[VertexCount];
				for ( var i = 0; i < VertexCount; i++ ) uv[i] = r.V2();
				TexCoords.Add( uv );
			}
			Triangles = new DffTriangle[TriangleCount];
			for ( var i = 0; i < TriangleCount; i++ )
			{
				var v1 = r.U16(); var v0 = r.U16(); var mat = r.U16(); var v2 = r.U16();
				Triangles[i] = new DffTriangle( v0, v1, v2, mat );
			}
		}

		for ( var m = 0; m < MorphTargetCount; m++ )
		{
			var sphere = new RwSphere( r.V3(), r.F32() );
			var hasPositions = r.I32() != 0;
			var hasNormals = r.I32() != 0;
			RwV3[] pos = null, nrm = null;
			if ( hasPositions ) { pos = new RwV3[VertexCount]; for ( var i = 0; i < VertexCount; i++ ) pos[i] = r.V3(); }
			if ( hasNormals ) { nrm = new RwV3[VertexCount]; for ( var i = 0; i < VertexCount; i++ ) nrm[i] = r.V3(); }
			if ( m == 0 ) { BoundingSphere = sphere; Positions = pos; Normals = nrm; }
		}
		Positions ??= new RwV3[VertexCount];
		r.ExpectEnd( "Struct de geometría" );
	}

	/// <summary>librw <c>MaterialList::streamRead</c>: <c>Struct(i32 n, n × i32 índice)</c>; índice &lt; 0 = material nuevo (sigue un chunk Material), ≥ 0 = reutiliza ese.</summary>
	void ReadMaterialList( byte[] data, int body, int end, DffFile file )
	{
		int[] indices = null;
		var next = 0;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			if ( c.Type == RwChunkId.Struct && indices == null )
			{
				var r = new RwReader( data, c.Body, c.End );
				var n = r.I32();
				if ( n < 0 || n > 4096 ) throw new InvalidDataException( $"Material List con {n} materiales." );
				indices = new int[n];
				for ( var i = 0; i < n; i++ ) indices[i] = r.I32();
				AddInstanced( indices, ref next );
			}
			else if ( c.Type == RwChunkId.Material && indices != null )
			{
				if ( next >= indices.Length ) throw new InvalidDataException( "Material List con más materiales de los declarados." );
				Materials.Add( DffMaterial.Read( data, c.Body, c.End, c.Version, file ) );
				next++;
				AddInstanced( indices, ref next );
			}
		}
		if ( indices == null ) throw new InvalidDataException( "Material List sin Struct." );
		if ( Materials.Count != indices.Length ) throw new InvalidDataException( $"Material List: {Materials.Count} de {indices.Length} materiales." );
	}

	void AddInstanced( int[] indices, ref int next )
	{
		while ( next < indices.Length && indices[next] >= 0 )
		{
			if ( indices[next] >= Materials.Count ) throw new InvalidDataException( $"Material List: el material {next} reutiliza {indices[next]}, que no existe." );
			Materials.Add( Materials[indices[next]] );
			InstancedMaterials++;
			next++;
		}
	}

	void ReadBinMesh( byte[] data, int body, int end )
	{
		var r = new RwReader( data, body, end );
		var bm = new DffBinMesh { IsTriStrip = r.U32() == 1 };
		var n = r.I32();
		bm.TotalIndices = r.I32();
		// Geometría nativa (consolas): el Bin Mesh trae solo las cabeceras. En PC no debería pasar.
		var hasIndices = r.Remaining > n * 8;
		for ( var i = 0; i < n; i++ )
		{
			var count = r.I32();
			var split = new DffMeshSplit { Material = r.I32() };
			if ( count < 0 ) throw new InvalidDataException( "Bin Mesh con nº de índices negativo." );
			split.Indices = new int[hasIndices ? count : 0];
			if ( hasIndices ) for ( var k = 0; k < count; k++ ) split.Indices[k] = (int)r.U32();
			bm.Splits.Add( split );
		}
		BinMesh = bm;
	}

	/// <summary>gta-reversed <c>pluginExtraVertColourStreamReadCB</c>: <c>u32 magic</c>; si no es 0, RwRGBA × nv (noche).</summary>
	void ReadNightColors( byte[] data, int body, int end )
	{
		var r = new RwReader( data, body, end );
		if ( r.U32() == 0 ) return;
		NightColors = new RwRgba[VertexCount];
		for ( var i = 0; i < VertexCount; i++ ) NightColors[i] = r.Rgba();
	}

	void Validate()
	{
		foreach ( var t in Triangles )
			if ( t.V0 >= VertexCount || t.V1 >= VertexCount || t.V2 >= VertexCount || t.Material >= Materials.Count )
				throw new InvalidDataException( $"Triángulo fuera de rango ({t.V0}, {t.V1}, {t.V2}, mat {t.Material}; {VertexCount} vért, {Materials.Count} mat)." );
		if ( BinMesh != null )
			foreach ( var s in BinMesh.Splits )
			{
				if ( s.Material < 0 || s.Material >= Materials.Count ) throw new InvalidDataException( $"Bin Mesh con material {s.Material} de {Materials.Count}." );
				foreach ( var i in s.Indices )
					if ( i >= VertexCount ) throw new InvalidDataException( $"Bin Mesh con índice {i} de {VertexCount} vértices." );
			}
	}

	/// <summary>
	/// Los triángulos que dibuja el juego: los del Bin Mesh si lo hay (el pipeline instancia desde él), desarmando las tiras
	/// como librw <c>Geometry::generateTriangles</c> (en las tiras, los impares alternan v1/v2 y se saltan los degenerados);
	/// si no, los del Struct. Mismo sentido que en el archivo (ver <see cref="GtaSpace"/>). El PC no registra el plugin ADC
	/// (0x134, de PS2; <c>PluginAttach</c> 0x53D870), así que sus bits no se aplican: hay 2 DFF con ADC en la instalación y
	/// en ellos el Bin Mesh trae algunos triángulos más que el Struct (p. ej. <c>bloodrb.dff</c>: 113 contra 110).
	/// </summary>
	public List<DffTriangle> RenderTriangles()
	{
		var list = new List<DffTriangle>();
		if ( BinMesh == null || BinMesh.Splits.Count == 0 || BinMesh.TotalIndices == 0 )
		{
			list.AddRange( Triangles );
			return list;
		}
		foreach ( var s in BinMesh.Splits )
		{
			var ix = s.Indices;
			if ( ix.Length < 3 ) continue;
			if ( BinMesh.IsTriStrip )
			{
				for ( var j = 0; j < ix.Length - 2; j++ )
				{
					var a = ix[j]; var b = ix[j + 1 + (j % 2)]; var c = ix[j + 2 - (j % 2)];
					if ( a == b || b == c || a == c ) continue;
					list.Add( new DffTriangle( a, b, c, s.Material ) );
				}
			}
			else
			{
				for ( var j = 0; j + 2 < ix.Length; j += 3 )
					list.Add( new DffTriangle( ix[j], ix[j + 1], ix[j + 2], s.Material ) );
			}
		}
		return list;
	}
}
