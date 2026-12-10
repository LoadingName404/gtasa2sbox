using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Rw;

namespace GtaSa.Formats.Dff;

/// <summary>
/// Referencia a textura dentro de un material (chunk 0x06): <c>Struct(u32 filtro/direccionamiento)</c>, <c>String</c>
/// nombre, <c>String</c> máscara (alfa aparte; en SA casi siempre vacía) y Extension. La textura en sí está en un TXD.
/// </summary>
public sealed class DffTexture
{
	public string Name { get; internal set; } = "";
	public string Mask { get; internal set; } = "";
	/// <summary>Campo crudo: bits 0–7 filtro (rwFILTER*), 8–11 direccionamiento U, 12–15 V (rwTEXTUREADDRESS*), bit 16 mipmaps automáticos.</summary>
	public uint FilterAddressing { get; internal set; }
	public int Filter => (int)(FilterAddressing & 0xFF);
	public int AddressU => (int)((FilterAddressing >> 8) & 0xF);
	public int AddressV => (int)((FilterAddressing >> 12) & 0xF);
}

/// <summary>Efecto de MatFX (plugin 0x120). Tipos de librw <c>MatFX</c>: 1 bump, 2 envmap, 4 dual, 5 uv transform.</summary>
public sealed class DffMatFxEffect
{
	public int Type { get; internal set; }
	/// <summary>Bump/envmap: coeficiente.</summary>
	public float Coefficient { get; internal set; }
	/// <summary>Envmap: usar el alfa del framebuffer.</summary>
	public bool FrameBufferAlpha { get; internal set; }
	/// <summary>Dual: modos de mezcla (rwBLEND*).</summary>
	public int SrcBlend { get; internal set; }
	public int DstBlend { get; internal set; }
	/// <summary>Envmap y dual: textura (o la "bumped" en bump). Puede ser null.</summary>
	public DffTexture Texture { get; internal set; }
	/// <summary>Bump: textura del mapa de bump.</summary>
	public DffTexture BumpTexture { get; internal set; }
}

/// <summary>Reflexión de SA (plugin 0x0253F2FC, <c>CCustomCarEnvMapPipeline</c>): escala y desplazamiento del envmap, intensidad.</summary>
public sealed class DffReflection
{
	public float ScaleX { get; internal set; }
	public float ScaleY { get; internal set; }
	public float OffsetX { get; internal set; }
	public float OffsetY { get; internal set; }
	public float Intensity { get; internal set; }
}

/// <summary>Especular de SA (plugin 0x0253F2F6): nivel y nombre de la textura especular.</summary>
public sealed class DffSpecular
{
	public float Level { get; internal set; }
	public string Texture { get; internal set; } = "";
}

/// <summary>
/// Material de RenderWare (chunk 0x07): <c>Struct(u32 flags, RwRGBA color, i32 sin uso, i32 texturizado, [3 × f32
/// ambient/specular/diffuse])</c>, Texture si está texturizado, y Extension (MatFX, reflexión y especular de SA, UV anim).
/// </summary>
public sealed class DffMaterial
{
	public uint Flags { get; internal set; }
	/// <summary>Color del material. Con <c>rpGEOMETRYMODULATEMATERIALCOLOR</c> multiplica la textura (y su alfa).</summary>
	public RwRgba Color { get; internal set; }
	public DffTexture Texture { get; internal set; }
	public float Ambient { get; internal set; } = 1f;
	public float Specular { get; internal set; } = 1f;
	public float Diffuse { get; internal set; } = 1f;

	/// <summary>MatFX: tipo de efecto global (0 ninguno, 1 bump, 2 envmap, 3 bump+envmap, 4 dual, 5 uv transform, 6 dual + uv).</summary>
	public int MatFxType { get; internal set; }
	public List<DffMatFxEffect> MatFxEffects { get; } = new List<DffMatFxEffect>();
	public DffReflection Reflection { get; internal set; }
	public DffSpecular SpecularMap { get; internal set; }
	/// <summary>Nombres de las animaciones UV asignadas (plugin 0x135; el diccionario está al principio del archivo).</summary>
	public List<string> UvAnimations { get; } = new List<string>();

	internal static DffMaterial Read( byte[] data, int body, int end, uint version, DffFile file )
	{
		var m = new DffMaterial();
		var gotStruct = false;
		var textured = true;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			switch ( c.Type )
			{
				case RwChunkId.Struct when !gotStruct:
				{
					gotStruct = true;
					var r = new RwReader( data, c.Body, c.End );
					m.Flags = r.U32();
					m.Color = r.Rgba();
					r.I32();
					textured = r.I32() != 0;
					if ( RwChunkHeader.DecodeVersion( c.Version ) >= 0x30400 && r.Remaining >= 12 )
					{
						m.Ambient = r.F32(); m.Specular = r.F32(); m.Diffuse = r.F32();
					}
					break;
				}
				case RwChunkId.Texture when textured && m.Texture == null:
					m.Texture = ReadTexture( data, c.Body, c.End );
					break;
				case RwChunkId.Extension:
					foreach ( var e in RwChunks.Children( data, c.Body, c.End ) )
					{
						file.Count( "material", e.Type );
						switch ( e.Type )
						{
							case RwChunkId.MatFxPlg: m.ReadMatFx( data, e.Body, e.End ); break;
							case RwChunkId.ReflectionMat:
							{
								var r = new RwReader( data, e.Body, e.End );
								m.Reflection = new DffReflection { ScaleX = r.F32(), ScaleY = r.F32(), OffsetX = r.F32(), OffsetY = r.F32(), Intensity = r.F32() };
								break;
							}
							case RwChunkId.SpecularMat:
							{
								var r = new RwReader( data, e.Body, e.End );
								m.SpecularMap = new DffSpecular { Level = r.F32(), Texture = r.FixedString( System.Math.Min( 24, r.Remaining ) ) };
								break;
							}
							case RwChunkId.UvAnimPlg:
								foreach ( var s in RwChunks.Children( data, e.Body, e.End ) )
								{
									if ( s.Type != RwChunkId.Struct ) continue;
									var r = new RwReader( data, s.Body, s.End );
									var mask = r.U32();
									for ( var i = 0; i < 8; i++ )
										if ( (mask & (1u << i)) != 0 ) m.UvAnimations.Add( r.FixedString( 32 ) );
								}
								break;
						}
					}
					break;
			}
		}
		if ( !gotStruct ) throw new InvalidDataException( "Material sin Struct." );
		return m;
	}

	/// <summary>librw <c>readMaterialMatFX</c>: u32 tipo global y dos ranuras de efecto (u32 tipo + datos).</summary>
	void ReadMatFx( byte[] data, int body, int end )
	{
		var r = new RwReader( data, body, end );
		MatFxType = (int)r.U32();
		for ( var slot = 0; slot < 2 && r.Remaining >= 4; slot++ )
		{
			var fx = new DffMatFxEffect { Type = (int)r.U32() };
			switch ( fx.Type )
			{
				case 1: // bump: f32 coef, i32 hay textura "bumped", [Texture], i32 hay textura, [Texture]
					fx.Coefficient = r.F32();
					if ( r.I32() != 0 ) fx.Texture = ReadTextureChunk( data, r );
					if ( r.I32() != 0 ) fx.BumpTexture = ReadTextureChunk( data, r );
					break;
				case 2: // envmap: f32 coef, i32 alfa del framebuffer, i32 hay textura, [Texture]
					fx.Coefficient = r.F32();
					fx.FrameBufferAlpha = r.I32() != 0;
					if ( r.I32() != 0 ) fx.Texture = ReadTextureChunk( data, r );
					break;
				case 4: // dual: i32 src, i32 dst, i32 hay textura, [Texture]
					fx.SrcBlend = r.I32();
					fx.DstBlend = r.I32();
					if ( r.I32() != 0 ) fx.Texture = ReadTextureChunk( data, r );
					break;
				default: // 0 nada, 5 uv transform: sin datos
					break;
			}
			if ( fx.Type != 0 ) MatFxEffects.Add( fx );
		}
	}

	static DffTexture ReadTextureChunk( byte[] data, RwReader r )
	{
		var h = RwChunkHeader.Parse( data, r.Pos );
		if ( h.Type != RwChunkId.Texture ) throw new InvalidDataException( $"MatFX: se esperaba Texture y hay 0x{h.Type:X}." );
		var body = r.Pos + RwChunkHeader.Size;
		var end = body + (int)h.DataSize;
		if ( end > r.End ) throw new InvalidDataException( "MatFX: textura más larga que el plugin." );
		r.Pos = end;
		return ReadTexture( data, body, end );
	}

	internal static DffTexture ReadTexture( byte[] data, int body, int end )
	{
		var t = new DffTexture();
		var strings = 0;
		foreach ( var c in RwChunks.Children( data, body, end ) )
		{
			if ( c.Type == RwChunkId.Struct && c.Size >= 4 ) t.FilterAddressing = new RwReader( data, c.Body, c.End ).U32();
			else if ( c.Type == RwChunkId.String )
			{
				var s = new RwReader( data, c.Body, c.End ).FixedString( c.Size );
				if ( strings == 0 ) t.Name = s; else if ( strings == 1 ) t.Mask = s;
				strings++;
			}
		}
		return t;
	}
}
