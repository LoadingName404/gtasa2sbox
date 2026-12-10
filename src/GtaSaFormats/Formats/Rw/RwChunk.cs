using System;
using System.IO;

namespace GtaSa.Formats.Rw;

/// <summary>IDs de chunk de RenderWare que usa GTA SA (los de DFF los agrega la 02b).</summary>
public static class RwChunkId
{
	public const uint Struct = 0x01;
	public const uint String = 0x02;
	public const uint Extension = 0x03;
	public const uint Texture = 0x06;
	public const uint Material = 0x07;
	public const uint MaterialList = 0x08;
	public const uint FrameList = 0x0E;
	public const uint Geometry = 0x0F;
	public const uint Clump = 0x10;
	public const uint Atomic = 0x14;
	public const uint TextureNative = 0x15;
	public const uint TextureDictionary = 0x16;
	public const uint GeometryList = 0x1A;

	// DFF (tarea 02b). Núcleo de RW (librw rwbase.h / rwplg.h):
	public const uint Camera = 0x05;
	public const uint Light = 0x12;
	public const uint RightToRender = 0x1F;
	public const uint UvAnimDictionary = 0x2B;
	public const uint MorphPlg = 0x105;
	public const uint AnimPlg = 0x108;
	public const uint SkinPlg = 0x116;
	public const uint HAnimPlg = 0x11E;
	public const uint UserDataPlg = 0x11F;
	public const uint MatFxPlg = 0x120;
	public const uint UvAnimPlg = 0x135;
	public const uint BinMeshPlg = 0x50E;
	public const uint NativeDataPlg = 0x510;

	// Plugins de Rockstar (rwVENDORID_DEVELOPER = 0x0253F2; gta-reversed: rwID_*PLUGIN):
	public const uint PipelineSet = 0x0253F2F3;      // rwID_PIPELINEPLUGIN (atómico)
	public const uint EnvMapAtm = 0x0253F2F4;        // rwID_ENVMAPATMPLUGIN (atómico)
	public const uint SpecularMat = 0x0253F2F6;      // rwID_SPECMAPATMPLUGIN (material)
	public const uint TwoDEffect = 0x0253F2F8;       // rwID_2DEFFECTPLUGIN (geometría)
	public const uint ExtraVertColour = 0x0253F2F9;  // rwID_EXTRAVERCOLOURPLUGIN (geometría: prelight nocturno)
	public const uint CollisionModel = 0x0253F2FA;   // rwID_COLLISIONPLUGIN (clump: colisión de vehículos)
	public const uint ReflectionMat = 0x0253F2FC;    // rwID_ENVMAPPLUGIN (material)
	public const uint Breakable = 0x0253F2FD;        // rwID_BREAKABLEPLUGIN (geometría)
	public const uint FrameName = 0x0253F2FE;        // rwID_NODENAMEPLUGIN (frame)

	/// <summary>Nombre legible de un ID (para los conteos de <c>dff-survey</c>).</summary>
	public static string Name( uint id ) => id switch
	{
		Struct => "Struct", String => "String", Extension => "Extension", Camera => "Camera", Texture => "Texture",
		Material => "Material", MaterialList => "MaterialList", FrameList => "FrameList", Geometry => "Geometry",
		Clump => "Clump", Light => "Light", Atomic => "Atomic", TextureNative => "TextureNative",
		TextureDictionary => "TextureDictionary", GeometryList => "GeometryList", RightToRender => "RightToRender",
		UvAnimDictionary => "UvAnimDictionary", MorphPlg => "Morph", AnimPlg => "Anim", SkinPlg => "Skin",
		HAnimPlg => "HAnim", UserDataPlg => "UserData", MatFxPlg => "MatFx", UvAnimPlg => "UvAnim",
		BinMeshPlg => "BinMesh", NativeDataPlg => "NativeData", PipelineSet => "PipelineSet", EnvMapAtm => "EnvMapAtm",
		SpecularMat => "SpecularMat", TwoDEffect => "2dEffect", ExtraVertColour => "ExtraVertColour",
		CollisionModel => "CollisionModel", ReflectionMat => "ReflectionMat", Breakable => "Breakable",
		FrameName => "FrameName",
		_ => $"0x{id:X}",
	};
}

/// <summary>
/// Cabecera de 12 B de un chunk RenderWare: tipo, tamaño del contenido (sin la cabecera) y versión de la librería.
/// Los chunks se anidan: el contenido de uno es una secuencia de chunks (o datos propios si es de hoja, como Struct).
/// </summary>
public readonly struct RwChunkHeader
{
	public const int Size = 12;

	public uint Type { get; }
	public uint DataSize { get; }
	/// <summary>Versión cruda del archivo (campo de 32 bits).</summary>
	public uint RawVersion { get; }

	public RwChunkHeader( uint type, uint dataSize, uint rawVersion )
	{
		Type = type;
		DataSize = dataSize;
		RawVersion = rawVersion;
	}

	/// <summary>
	/// Versión de la librería RW en formato 0xMmPPbb (p. ej. 0x34003 = 3.4.0.3, 0x36003 = 3.6.0.3). GTA SA usa 3.4.0.3 en
	/// los TXD, 3.6.0.3 y 3.5.0.0 en DFF (verificar al leer). Decodifica como librw (<c>rwbase.cpp</c>).
	/// </summary>
	public uint LibraryVersion => DecodeVersion( RawVersion );

	public static uint DecodeVersion( uint raw )
	{
		if ( (raw & 0xFFFF0000) != 0 )
			return ((raw >> 14) & 0x3FF00) | ((raw >> 16) & 0x3F) | 0x30000;
		return raw << 8;
	}

	public static RwChunkHeader Parse( byte[] data, long pos )
	{
		if ( pos < 0 || pos + Size > data.Length )
			throw new InvalidDataException( $"Chunk RW fuera de los datos (pos {pos}, total {data.Length})." );
		var p = (int)pos;
		return new RwChunkHeader( BitConverter.ToUInt32( data, p ), BitConverter.ToUInt32( data, p + 4 ), BitConverter.ToUInt32( data, p + 8 ) );
	}
}
