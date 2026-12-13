using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Rw;

namespace GtaSa.Formats.Dff;

/// <summary>
/// Frame de RenderWare (Frame List, 56 B por frame: matriz 3×3 <c>right, up, at</c>, posición, <c>i32 padre</c>,
/// <c>u32 flags</c>; librw <c>FrameStreamData</c>). La matriz y la posición son relativas al padre. Nombre del plugin
/// de Rockstar 0x0253F2FE (<c>NodeName</c>); HAnim (0x11E) para esqueletos.
/// </summary>
public sealed class DffFrame
{
	public RwV3 Right { get; internal set; }
	public RwV3 Up { get; internal set; }
	public RwV3 At { get; internal set; }
	public RwV3 Position { get; internal set; }
	/// <summary>Índice del frame padre, -1 si es raíz.</summary>
	public int Parent { get; internal set; }
	public uint MatrixFlags { get; internal set; }
	public string Name { get; internal set; } = "";
	/// <summary>Id de hueso de HAnim (-1 si el frame no tiene HAnim).</summary>
	public int HAnimId { get; internal set; } = -1;
	/// <summary>Si el frame es la raíz de una jerarquía HAnim: (id, índice, flags) de cada hueso.</summary>
	public List<(int Id, int Index, int Flags)> HAnimBones { get; } = new List<(int, int, int)>();
}

/// <summary>
/// Atómico (chunk 0x14): <c>Struct(i32 frame, i32 geometría, u32 flags, i32 sin uso)</c> y Extension (Right To Render,
/// Pipeline Set de Rockstar, MatFX…). Flags: 1 = <c>rpATOMICCOLLISIONTEST</c>, 4 = <c>rpATOMICRENDER</c>.
/// </summary>
public sealed class DffAtomic
{
	public int FrameIndex { get; internal set; }
	public int GeometryIndex { get; internal set; }
	public uint Flags { get; internal set; }
	/// <summary>
	/// Plugin 0x0253F2F3: id del pipeline de render de SA (gta-reversed): 0x53F20098 <c>CCustomBuildingDNPipeline</c>
	/// (día/noche), 0x53F2009A <c>CCustomCarEnvMapPipeline</c>, 0x53F2009C <c>CCustomBuildingPipeline</c>. Null = el del
	/// juego por defecto según el tipo de modelo.
	/// </summary>
	public uint? PipelineId { get; internal set; }
	/// <summary>Right To Render (0x1F): id de plugin y dato extra.</summary>
	public (uint Plugin, uint Extra)? RightToRender { get; internal set; }
	public bool MatFxEnabled { get; internal set; }
	public bool Renders => (Flags & 4) != 0;
}

/// <summary>
/// DFF de GTA SA: un Clump de RenderWare (chunk 0x10) con su Frame List, Geometry List, atómicos, luces y extensiones.
/// Todo en el espacio del juego (metros, Z arriba). Las extensiones que no se interpretan se cuentan
/// (<see cref="ChunkCounts"/>) y se saltan sin error.
/// <para>
/// Estructura (librw <c>Clump::streamRead</c>): <c>Struct(i32 atómicos[, i32 luces, i32 cámaras])</c>, Frame List,
/// Geometry List (<c>Struct(i32 n)</c> + n × Geometry), los atómicos, por cada luz <c>Struct(i32 frame)</c> + Light, por
/// cada cámara lo mismo + Camera, y Extension (colisión de vehículos 0x0253F2FA). Antes del Clump puede haber un
/// diccionario de animaciones UV (0x2B).
/// </para>
/// </summary>
public sealed class DffFile
{
	/// <summary>Versión RW del Clump (3.6.0.3 = 0x36003, 3.4.0.3 = 0x34003…).</summary>
	public uint LibraryVersion { get; private set; }
	public List<DffFrame> Frames { get; } = new List<DffFrame>();
	public List<DffGeometry> Geometries { get; } = new List<DffGeometry>();
	public List<DffAtomic> Atomics { get; } = new List<DffAtomic>();
	public int LightCount { get; private set; }
	public int CameraCount { get; private set; }
	/// <summary>Colisión incrustada (vehículos): el COL crudo, lo lee la 02c. Null si no hay.</summary>
	public byte[] CollisionData { get; private set; }
	public bool HasUvAnimDictionary { get; private set; }
	/// <summary>Chunks que no son Clump encontrados al nivel superior tras el primero (otro Clump, basura…).</summary>
	public int ExtraTopLevelChunks { get; private set; }

	/// <summary>Conteo de chunks de extensión por contexto: "material:MatFx" → n. Para <c>dff-survey</c>.</summary>
	public Dictionary<string, int> ChunkCounts { get; } = new Dictionary<string, int>();

	internal void Count( string context, uint id )
	{
		var key = context + ":" + RwChunkId.Name( id );
		ChunkCounts.TryGetValue( key, out var n );
		ChunkCounts[key] = n + 1;
	}

	/// <summary>Lee un DFF. Lanza <see cref="InvalidDataException"/> si está mal formado.</summary>
	public static DffFile Parse( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var f = new DffFile();
		var found = false;
		var pos = 0;
		while ( pos + RwChunkHeader.Size <= data.Length )
		{
			var h = RwChunkHeader.Parse( data, pos );
			if ( h.Type == 0 && h.DataSize == 0 ) break; // relleno del sector del IMG
			var body = pos + RwChunkHeader.Size;
			var end = (long)body + h.DataSize;
			if ( end > data.Length ) throw new InvalidDataException( $"Chunk raíz {RwChunkId.Name( h.Type )} de {h.DataSize} B en un archivo de {data.Length} B." );
			if ( h.Type == RwChunkId.Clump && !found )
			{
				f.LibraryVersion = h.LibraryVersion;
				f.ReadClump( data, body, (int)end );
				found = true;
			}
			else if ( h.Type == RwChunkId.UvAnimDictionary && !found ) f.HasUvAnimDictionary = true;
			else if ( found ) { f.ExtraTopLevelChunks++; break; }
			else throw new InvalidDataException( $"Chunk raíz inesperado {RwChunkId.Name( h.Type )} antes del Clump." );
			pos = (int)end;
		}
		if ( !found ) throw new InvalidDataException( "El archivo no tiene Clump." );
		return f;
	}

	void ReadClump( byte[] data, int body, int end )
	{
		var gotStruct = false;
		int numAtomics = 0, numLights = 0, numCameras = 0;
		var pendingFrame = false; // un Struct(i32 frame) antes de cada Light/Camera
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			switch ( c.Type )
			{
				case RwChunkId.Struct when !gotStruct:
				{
					gotStruct = true;
					var r = new RwReader( data, c.Body, c.End );
					numAtomics = r.I32();
					if ( RwChunkHeader.DecodeVersion( c.Version ) > 0x33000 && r.Remaining >= 8 ) { numLights = r.I32(); numCameras = r.I32(); }
					break;
				}
				case RwChunkId.Struct:
					pendingFrame = true;
					break;
				case RwChunkId.FrameList:
					ReadFrameList( data, c.Body, c.End );
					break;
				case RwChunkId.GeometryList:
					ReadGeometryList( data, c.Body, c.End );
					break;
				case RwChunkId.Atomic:
					ReadAtomic( data, c.Body, c.End );
					break;
				case RwChunkId.Light:
					if ( !pendingFrame ) throw new InvalidDataException( "Luz sin Struct de frame." );
					pendingFrame = false; LightCount++;
					break;
				case RwChunkId.Camera:
					if ( !pendingFrame ) throw new InvalidDataException( "Cámara sin Struct de frame." );
					pendingFrame = false; CameraCount++;
					break;
				case RwChunkId.Extension:
					foreach ( var e in RwChunks.Children( data, c.Body, c.End ) )
					{
						Count( "clump", e.Type );
						if ( e.Type == RwChunkId.CollisionModel ) CollisionData = new RwReader( data, e.Body, e.End ).Bytes( e.Size );
					}
					break;
				default:
					Count( "clump-hijo", c.Type );
					break;
			}
		}
		if ( !gotStruct ) throw new InvalidDataException( "Clump sin Struct." );
		if ( Atomics.Count != numAtomics ) throw new InvalidDataException( $"El Clump declara {numAtomics} atómicos y tiene {Atomics.Count}." );
		if ( LightCount != numLights || CameraCount != numCameras )
			throw new InvalidDataException( $"El Clump declara {numLights} luces/{numCameras} cámaras y tiene {LightCount}/{CameraCount}." );
	}

	void ReadFrameList( byte[] data, int body, int end )
	{
		var gotStruct = false;
		var ext = 0;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			if ( c.Type == RwChunkId.Struct && !gotStruct )
			{
				gotStruct = true;
				var r = new RwReader( data, c.Body, c.End );
				var n = r.I32();
				if ( n < 0 || n > 4096 ) throw new InvalidDataException( $"Frame List con {n} frames." );
				for ( var i = 0; i < n; i++ )
				{
					var f = new DffFrame { Right = r.V3(), Up = r.V3(), At = r.V3(), Position = r.V3(), Parent = r.I32(), MatrixFlags = r.U32() };
					if ( f.Parent >= i ) throw new InvalidDataException( $"Frame {i} con padre {f.Parent} (debe ser anterior)." );
					Frames.Add( f );
				}
			}
			else if ( c.Type == RwChunkId.Extension && ext < Frames.Count )
			{
				var frame = Frames[ext++];
				foreach ( var e in RwChunks.Children( data, c.Body, c.End ) )
				{
					Count( "frame", e.Type );
					if ( e.Type == RwChunkId.FrameName ) frame.Name = new RwReader( data, e.Body, e.End ).FixedString( e.Size );
					else if ( e.Type == RwChunkId.HAnimPlg ) ReadHAnim( frame, data, e.Body, e.End );
				}
			}
		}
		if ( !gotStruct ) throw new InvalidDataException( "Frame List sin Struct." );
	}

	/// <summary>librw <c>readHAnim</c>: <c>i32 versión (0x100), i32 id, i32 nº huesos</c>; si hay huesos, <c>i32 flags, i32 tamaño de keyframe</c> y (id, índice, flags) por hueso.</summary>
	static void ReadHAnim( DffFrame frame, byte[] data, int body, int end )
	{
		var r = new RwReader( data, body, end );
		r.I32();
		frame.HAnimId = r.I32();
		var n = r.I32();
		if ( n <= 0 ) return;
		r.I32(); r.I32();
		for ( var i = 0; i < n; i++ ) frame.HAnimBones.Add( (r.I32(), r.I32(), r.I32()) );
	}

	void ReadGeometryList( byte[] data, int body, int end )
	{
		var declared = -1;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			if ( c.Type == RwChunkId.Struct && declared < 0 ) declared = new RwReader( data, c.Body, c.End ).I32();
			else if ( c.Type == RwChunkId.Geometry ) Geometries.Add( DffGeometry.Read( data, c.Body, c.End, this ) );
		}
		if ( declared < 0 ) throw new InvalidDataException( "Geometry List sin Struct." );
		if ( declared != Geometries.Count ) throw new InvalidDataException( $"Geometry List declara {declared} y tiene {Geometries.Count}." );
	}

	void ReadAtomic( byte[] data, int body, int end )
	{
		var a = new DffAtomic();
		var gotStruct = false;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			switch ( c.Type )
			{
				case RwChunkId.Struct when !gotStruct:
				{
					gotStruct = true;
					var r = new RwReader( data, c.Body, c.End );
					a.FrameIndex = r.I32();
					a.GeometryIndex = r.I32();
					a.Flags = r.U32();
					break;
				}
				case RwChunkId.Geometry: // versiones < 3.4: la geometría va dentro del atómico
					Geometries.Add( DffGeometry.Read( data, c.Body, c.End, this ) );
					a.GeometryIndex = Geometries.Count - 1;
					break;
				case RwChunkId.Extension:
					foreach ( var e in RwChunks.Children( data, c.Body, c.End ) )
					{
						Count( "atomic", e.Type );
						var r = new RwReader( data, e.Body, e.End );
						if ( e.Type == RwChunkId.PipelineSet && e.Size >= 4 ) a.PipelineId = r.U32();
						else if ( e.Type == RwChunkId.RightToRender && e.Size >= 8 ) a.RightToRender = (r.U32(), r.U32());
						else if ( e.Type == RwChunkId.MatFxPlg && e.Size >= 4 ) a.MatFxEnabled = r.I32() != 0;
					}
					break;
			}
		}
		if ( !gotStruct ) throw new InvalidDataException( "Atómico sin Struct." );
		if ( a.FrameIndex < 0 || a.FrameIndex >= Frames.Count ) throw new InvalidDataException( $"Atómico con frame {a.FrameIndex} de {Frames.Count}." );
		if ( a.GeometryIndex < 0 || a.GeometryIndex >= Geometries.Count ) throw new InvalidDataException( $"Atómico con geometría {a.GeometryIndex} de {Geometries.Count}." );
		Atomics.Add( a );
	}

	// ---- Reglas del juego para modelos de objeto (CAtomicModelInfo) ----

	/// <summary>
	/// gta-reversed <c>GetNameAndDamage</c> (0x5370A0): un nombre de frame que termina en <c>_dam</c> es la versión dañada;
	/// <c>_l0</c>/<c>_L0</c> se quita. Devuelve el nombre del modelo y si es dañado.
	/// </summary>
	public static (string Name, bool Damaged) NameAndDamage( string frameName )
	{
		var n = frameName ?? "";
		if ( n.Length >= 4 && n.EndsWith( "_dam", StringComparison.Ordinal ) ) return (n[..^4], true);
		if ( n.Length >= 3 && n[^3] == '_' && (n[^2] == 'L' || n[^2] == 'l') && n[^1] == '0' ) return (n[..^3], false);
		return (n, false);
	}

	/// <summary>
	/// El atómico que usa un modelo de objeto del mapa (<c>CFileLoader::LoadAtomicFile</c> 0x5371F0 →
	/// <c>SetRelatedModelInfoCB</c> 0x537150): todos los atómicos del DFF son de ese modelo; los <c>_dam</c> van al modelo
	/// dañado y el resto a <c>SetAtomic</c>, así que gana el <b>último</b>. El juego le pone un frame nuevo vacío: la
	/// jerarquía de frames del DFF se ignora y la geometría se dibuja tal cual, en el origen del objeto. Null si no hay.
	/// </summary>
	public DffAtomic ObjectAtomic( bool damaged = false )
	{
		DffAtomic chosen = null;
		foreach ( var a in Atomics )
			if ( NameAndDamage( Frames[a.FrameIndex].Name ).Damaged == damaged ) chosen = a;
		return chosen;
	}

	/// <summary>
	/// Los 2DFX del modelo de objeto (los de la geometría del atómico de <see cref="ObjectAtomic"/>, como
	/// <c>CBaseModelInfo::Init2dEffects</c>). Vacío si no hay. Posiciones en el espacio del modelo (metros).
	/// </summary>
	public IReadOnlyList<Dff2dEffect> ObjectEffects( bool damaged = false )
	{
		var a = ObjectAtomic( damaged );
		return a == null ? Array.Empty<Dff2dEffect>() : Geometries[a.GeometryIndex].Effects2d;
	}
}
