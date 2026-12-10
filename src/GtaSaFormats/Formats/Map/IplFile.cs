using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Map;

/// <summary>Cuaternión tal como lo guarda el IPL (x, y, z, w). Ver <see cref="IplInstance.RotationGame"/>.</summary>
public readonly struct GtaQuat
{
	public readonly float X, Y, Z, W;
	public GtaQuat( float x, float y, float z, float w ) { X = x; Y = y; Z = z; W = w; }
	public GtaQuat Conjugate => new GtaQuat( -X, -Y, -Z, W );
	public override string ToString() => $"({X:0.####}, {Y:0.####}, {Z:0.####}, {W:0.####})";
}

/// <summary>
/// Instancia de un objeto del mapa (<c>CFileObjectInstance</c>, 40 B en el IPL binario). El campo "interior" de la línea
/// <c>inst</c> es el mismo <see cref="InstanceType"/> de 32 bits: el byte bajo es el área (0 = exterior).
/// </summary>
public sealed class IplInstance
{
	public int ModelId;
	/// <summary>Solo en IPL de texto (los binarios guardan únicamente el id).</summary>
	public string ModelName;
	public RwV3 Pos;
	/// <summary>Cuaternión como está en el archivo. La rotación real del objeto es su conjugado (<see cref="RotationGame"/>).</summary>
	public GtaQuat RotationFile;
	public uint InstanceType;
	/// <summary>Índice del LOD en la lista de <c>inst</c> del IPL de texto (también en los binarios: apuntan al IPL de texto del que cuelgan); -1 si no tiene.</summary>
	public int LodIndex;

	/// <summary>Área / interior (0 = San Andreas exterior). <c>CFileObjectInstance::m_nAreaCode</c>.</summary>
	public int Interior => (int)(InstanceType & 0xFF);
	public bool RedundantStream => (InstanceType & (1u << 8)) != 0;
	public bool DontStream => (InstanceType & (1u << 9)) != 0;
	public bool Underwater => (InstanceType & (1u << 10)) != 0;
	public bool Tunnel => (InstanceType & (1u << 11)) != 0;
	public bool TunnelTransition => (InstanceType & (1u << 12)) != 0;

	/// <summary>
	/// Rotación del objeto: <c>CFileLoader::LoadObjectInstance</c> niega la parte imaginaria antes de <c>SetRotate</c>, o
	/// sea que el archivo guarda el cuaternión inverso (conjugado). El juego usa un atajo (solo rumbo) cuando x e y son
	/// casi 0; es equivalente a esta rotación. Verificar el sentido contra el juego en la 02e.
	/// </summary>
	public GtaQuat RotationGame => RotationFile.Conjugate;
}

/// <summary>Zona de nombre (<c>map.zon</c>, <c>info.zon</c>, <c>zone</c>): <c>LoadZone</c>.</summary>
public sealed class IplZone
{
	public string Name;
	public int Type;
	public RwV3 Min, Max;
	public int Level;
	public string Text;
}

/// <summary>Zona de culling (<c>cull</c>, <c>LoadCullZone</c>). Los campos sin nombre conocido conservan el de gta-reversed.</summary>
public sealed class IplCullZone
{
	public RwV3 Center;
	public float Unknown, Length, Bottom, Width, Unknown2, ZTop;
	public int Flags;
	/// <summary>Solo la forma de 14 campos (espejo): dirección y <c>cm</c>.</summary>
	public bool HasMirror;
	public RwV3 MirrorDirection;
	public float Cm;
}

/// <summary>Volumen de oclusión (<c>occl</c>).</summary>
public sealed class IplOcclusion
{
	public float CenterX, CenterY, BottomZ, Width, Length, Height, RotZ, RotY, RotX;
	public uint Flags;
}

/// <summary>Garaje (<c>grge</c>).</summary>
public sealed class IplGarage
{
	public RwV3 P1, P2;
	public float FrontX, FrontY;
	public int Flags, Type;
	public string Name;
}

/// <summary>Entrada/salida de interior (<c>enex</c>, <c>LoadEntryExit</c>).</summary>
public sealed class IplEntryExit
{
	public RwV3 Enter, Exit;
	public float EnterAngle, ExitAngle, RangeX, RangeY, Unused;
	public int Area, Flags, SkyColor, NumPeds, TimeOn, TimeOff;
	public string Name;
}

/// <summary>Pickup fijo (<c>pick</c>): tipo de arma y posición.</summary>
public sealed class IplPickup
{
	public int WeaponType;
	public RwV3 Pos;
}

/// <summary>Generador de coches aparcados (<c>cars</c> y la sección de 48 B del IPL binario: <c>CFileCarGenerator</c>).</summary>
public sealed class IplCarGen
{
	public RwV3 Pos;
	/// <summary>Ángulo en grados en el IPL de texto; en radianes en el binario (como los guarda el juego en cada caso).</summary>
	public float Angle;
	public int ModelId, Color1, Color2;
	public uint Flags;
	public int AlarmChance, DoorLockChance, MinDelay, MaxDelay;
	public bool ForceSpawn => (Flags & 1) != 0;
	public bool IgnorePopulationLimit => (Flags & 2) != 0;
}

/// <summary>Salto acrobático (<c>jump</c>).</summary>
public sealed class IplStuntJump
{
	public RwV3 StartMin, StartMax, TargetMin, TargetMax, Camera;
	public int Reward;
}

/// <summary>Modificador de timecyc por zona (<c>tcyc</c>).</summary>
public sealed class IplTimeCycleMod
{
	public RwV3 Min, Max;
	public int FarClip, ExtraColor;
	public float ExtraColorIntensity, FalloffDist = 100f, LodDistMult = 1f;
}

/// <summary>Zona de audio (<c>auzo</c>): caja o esfera.</summary>
public sealed class IplAudioZone
{
	public string Name;
	public int Id, Flags;
	public bool IsBox;
	public RwV3 A, B;
	public float Radius;
}

/// <summary>
/// IPL de texto o binario (<c>bnry</c>). Texto: <c>CFileLoader::LoadScene</c>; binario: <c>tBinaryIplFile</c> (cabecera 0x4C,
/// instancias de 40 B y generadores de coches de 48 B; las otras 4 secciones están siempre vacías en la instalación).
/// Como el juego, un IPL de texto deja de leerse tras la primera línea de una sección <c>path</c> no vacía (resto de VC).
/// </summary>
public sealed class IplFile
{
	public bool IsBinary;
	/// <summary>Un IPL de texto cortado en una sección <c>path</c> (el juego no lee lo que viene después).</summary>
	public bool TruncatedAtPath;
	/// <summary>Líneas que el juego descarta en silencio (<c>sscanf</c> con menos campos: garajes sin nombre, etc.).</summary>
	public List<int> SkippedLines = new List<int>();
	public List<IplInstance> Instances = new List<IplInstance>();
	public List<IplZone> Zones = new List<IplZone>();
	public List<IplCullZone> CullZones = new List<IplCullZone>();
	public List<IplOcclusion> Occlusions = new List<IplOcclusion>();
	public List<IplGarage> Garages = new List<IplGarage>();
	public List<IplEntryExit> EntryExits = new List<IplEntryExit>();
	public List<IplPickup> Pickups = new List<IplPickup>();
	public List<IplCarGen> CarGens = new List<IplCarGen>();
	public List<IplStuntJump> StuntJumps = new List<IplStuntJump>();
	public List<IplTimeCycleMod> TimeCycleMods = new List<IplTimeCycleMod>();
	public List<IplAudioZone> AudioZones = new List<IplAudioZone>();

	public static bool IsBinaryIpl( byte[] data ) =>
		data.Length >= 4 && data[0] == 'b' && data[1] == 'n' && data[2] == 'r' && data[3] == 'y';

	public static IplFile Parse( byte[] data, string fileName = null )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		return IsBinaryIpl( data ) ? ParseBinary( data, fileName ) : ParseText( data, fileName );
	}

	const int BinaryHeaderSize = 0x4C;
	const int BinaryInstSize = 40;
	const int BinaryCarGenSize = 48;

	static IplFile ParseBinary( byte[] d, string fileName )
	{
		if ( d.Length < BinaryHeaderSize ) throw new InvalidDataException( $"{fileName}: IPL binario menor que su cabecera." );
		var ipl = new IplFile { IsBinary = true };
		var numInst = U32( d, 4 );
		var numCars = U32( d, 20 );
		var offInst = U32( d, 28 );
		var offCars = U32( d, 60 );
		CheckRange( d, offInst, numInst, BinaryInstSize, "instancias", fileName );
		CheckRange( d, offCars, numCars, BinaryCarGenSize, "coches", fileName );

		for ( var i = 0; i < numInst; i++ )
		{
			var o = (int)offInst + i * BinaryInstSize;
			ipl.Instances.Add( new IplInstance
			{
				Pos = new RwV3( F32( d, o ), F32( d, o + 4 ), F32( d, o + 8 ) ),
				RotationFile = new GtaQuat( F32( d, o + 12 ), F32( d, o + 16 ), F32( d, o + 20 ), F32( d, o + 24 ) ),
				ModelId = (int)U32( d, o + 28 ),
				InstanceType = U32( d, o + 32 ),
				LodIndex = (int)U32( d, o + 36 ),
			} );
		}
		for ( var i = 0; i < numCars; i++ )
		{
			var o = (int)offCars + i * BinaryCarGenSize;
			ipl.CarGens.Add( new IplCarGen
			{
				Pos = new RwV3( F32( d, o ), F32( d, o + 4 ), F32( d, o + 8 ) ), Angle = F32( d, o + 12 ),
				ModelId = (int)U32( d, o + 16 ), Color1 = (int)U32( d, o + 20 ), Color2 = (int)U32( d, o + 24 ),
				Flags = U32( d, o + 28 ), AlarmChance = (int)U32( d, o + 32 ), DoorLockChance = (int)U32( d, o + 36 ),
				MinDelay = (int)U32( d, o + 40 ), MaxDelay = (int)U32( d, o + 44 ),
			} );
		}
		return ipl;
	}

	static void CheckRange( byte[] d, uint offset, uint count, int size, string what, string fileName )
	{
		if ( count == 0 ) return;
		if ( (long)offset + (long)count * size > d.Length )
			throw new InvalidDataException( $"{fileName}: IPL binario: {count} {what} en {offset} no caben en {d.Length} bytes." );
	}

	static uint U32( byte[] d, int o ) => BitConverter.ToUInt32( d, o );
	static uint U32( byte[] d, uint o ) => BitConverter.ToUInt32( d, (int)o );
	static float F32( byte[] d, int o ) => BitConverter.ToSingle( d, o );

	enum Section { None, Inst, Mult, Zone, Cull, Occl, Path, Grge, Enex, Pick, Cars, Jump, Tcyc, Auzo }

	static IplFile ParseText( byte[] data, string fileName )
	{
		var ipl = new IplFile();
		var section = Section.None;
		foreach ( var l in TextLines.Read( data ) )
		{
			try
			{
				if ( section == Section.None )
				{
					section = FindSection( l[0] );
					continue;
				}
				if ( l[0].StartsWith( "end", StringComparison.OrdinalIgnoreCase ) ) { section = Section.None; continue; }
				if ( section == Section.Path ) { ipl.TruncatedAtPath = true; break; }
				ReadLine( ipl, section, l );
			}
			catch ( InvalidDataException e ) when ( fileName != null )
			{
				throw new InvalidDataException( $"{fileName}: {e.Message}", e );
			}
		}
		return ipl;
	}

	static Section FindSection( string word )
	{
		switch ( word.ToLowerInvariant() )
		{
			case "inst": return Section.Inst;
			case "mult": return Section.Mult;
			case "zone": return Section.Zone;
			case "cull": return Section.Cull;
			case "occl": return Section.Occl;
			case "path": return Section.Path;
			case "grge": return Section.Grge;
			case "enex": return Section.Enex;
			case "pick": return Section.Pick;
			case "cars": return Section.Cars;
			case "jump": return Section.Jump;
			case "tcyc": return Section.Tcyc;
			case "auzo": return Section.Auzo;
			default: return Section.None;
		}
	}

	static RwV3 V( TextLine l, int i ) => new RwV3( l.Float( i ), l.Float( i + 1 ), l.Float( i + 2 ) );

	static void ReadLine( IplFile ipl, Section s, TextLine l )
	{
		switch ( s )
		{
			case Section.Inst:
				if ( l.Count < 11 ) throw l.Bad( 10, "falta el campo" );
				ipl.Instances.Add( new IplInstance
				{
					ModelId = l.Int( 0 ), ModelName = l[1], InstanceType = (uint)l.Int( 2 ), Pos = V( l, 3 ),
					RotationFile = new GtaQuat( l.Float( 6 ), l.Float( 7 ), l.Float( 8 ), l.Float( 9 ) ), LodIndex = l.Int( 10 )
				} );
				break;
			case Section.Zone:
				if ( l.Count < 10 ) throw l.Bad( 9, "falta el campo" );
				ipl.Zones.Add( new IplZone
				{
					Name = l[0], Type = l.Int( 1 ), Min = V( l, 2 ), Max = V( l, 5 ), Level = l.Int( 8 ), Text = l[9]
				} );
				break;
			case Section.Cull:
				if ( l.Count >= 14 )
					ipl.CullZones.Add( new IplCullZone
					{
						Center = V( l, 0 ), Unknown = l.Float( 3 ), Length = l.Float( 4 ), Bottom = l.Float( 5 ), Width = l.Float( 6 ),
						Unknown2 = l.Float( 7 ), ZTop = l.Float( 8 ), Flags = l.Int( 9 ), HasMirror = true,
						MirrorDirection = V( l, 10 ), Cm = l.Float( 13 )
					} );
				else if ( l.Count >= 11 )
					ipl.CullZones.Add( new IplCullZone
					{
						Center = V( l, 0 ), Unknown = l.Float( 3 ), Length = l.Float( 4 ), Bottom = l.Float( 5 ), Width = l.Float( 6 ),
						Unknown2 = l.Float( 7 ), ZTop = l.Float( 8 ), Flags = l.Int( 9 )
					} );
				else throw l.Bad( 10, "cull con menos de 11 campos" );
				break;
			case Section.Occl:
				// El juego exige 10 campos; las 3 últimas filas de occlu.ipl (sin cargar) traen 7. Se aceptan ambas.
				if ( l.Count < 7 ) throw l.Bad( 6, "occl con menos de 7 campos" );
				ipl.Occlusions.Add( new IplOcclusion
				{
					CenterX = l.Float( 0 ), CenterY = l.Float( 1 ), BottomZ = l.Float( 2 ), Width = l.Float( 3 ), Length = l.Float( 4 ),
					Height = l.Float( 5 ), RotZ = l.Float( 6 ),
					RotY = l.TryFloat( 7, out var ry ) ? ry : 0, RotX = l.TryFloat( 8, out var rx ) ? rx : 0,
					Flags = l.TryInt( 9, out var fl ) ? (uint)fl : 0
				} );
				break;
			case Section.Grge:
				if ( l.Count < 11 ) { ipl.SkippedLines.Add( l.Number ); break; } // el juego las descarta (sscanf != 11): garajes sin nombre
				ipl.Garages.Add( new IplGarage
				{
					P1 = V( l, 0 ), FrontX = l.Float( 3 ), FrontY = l.Float( 4 ), P2 = V( l, 5 ), Flags = l.Int( 8 ), Type = l.Int( 9 ), Name = l[10]
				} );
				break;
			case Section.Enex:
				if ( l.Count < 18 ) throw l.Bad( 17, "enex con menos de 18 campos" );
				ipl.EntryExits.Add( new IplEntryExit
				{
					Enter = V( l, 0 ), EnterAngle = l.Float( 3 ), RangeX = l.Float( 4 ), RangeY = l.Float( 5 ), Unused = l.Float( 6 ),
					Exit = V( l, 7 ), ExitAngle = l.Float( 10 ), Area = l.Int( 11 ), Flags = l.Int( 12 ), Name = l.Str( 13 ),
					SkyColor = l.Int( 14 ), NumPeds = l.Int( 15 ), TimeOn = l.Int( 16 ), TimeOff = l.Int( 17 )
				} );
				break;
			case Section.Pick:
				if ( l.Count < 4 ) { ipl.SkippedLines.Add( l.Number ); break; }
				ipl.Pickups.Add( new IplPickup { WeaponType = l.Int( 0 ), Pos = V( l, 1 ) } );
				break;
			case Section.Cars:
				if ( l.Count < 12 ) { ipl.SkippedLines.Add( l.Number ); break; }
				ipl.CarGens.Add( new IplCarGen
				{
					Pos = V( l, 0 ), Angle = l.Float( 3 ), ModelId = l.Int( 4 ), Color1 = l.Int( 5 ), Color2 = l.Int( 6 ), Flags = (uint)l.Int( 7 ),
					AlarmChance = l.Int( 8 ), DoorLockChance = l.Int( 9 ), MinDelay = l.Int( 10 ), MaxDelay = l.Int( 11 )
				} );
				break;
			case Section.Jump:
				if ( l.Count < 16 ) { ipl.SkippedLines.Add( l.Number ); break; }
				ipl.StuntJumps.Add( new IplStuntJump
				{
					StartMin = V( l, 0 ), StartMax = V( l, 3 ), TargetMin = V( l, 6 ), TargetMax = V( l, 9 ), Camera = V( l, 12 ), Reward = l.Int( 15 )
				} );
				break;
			case Section.Tcyc:
			{
				var t = new IplTimeCycleMod { Min = V( l, 0 ), Max = V( l, 3 ), FarClip = l.Int( 6 ), ExtraColor = l.Int( 7 ), ExtraColorIntensity = l.Float( 8 ) };
				if ( l.TryFloat( 9, out var falloff ) ) t.FalloffDist = falloff;
				// Con 12 campos: [10] sin uso y [11] es el multiplicador de LOD; con menos, [10] hace de multiplicador.
				if ( l.Count >= 12 ) t.LodDistMult = l.Float( 11 );
				else if ( l.TryFloat( 10, out var m ) ) t.LodDistMult = m;
				ipl.TimeCycleMods.Add( t );
				break;
			}
			case Section.Auzo:
				// Caja (9 campos) o esfera (7), como CFileLoader::LoadAudioZone.
				if ( l.Count >= 9 )
					ipl.AudioZones.Add( new IplAudioZone { Name = l[0], Id = l.Int( 1 ), Flags = l.Int( 2 ), IsBox = true, A = V( l, 3 ), B = V( l, 6 ) } );
				else if ( l.Count >= 7 )
					ipl.AudioZones.Add( new IplAudioZone { Name = l[0], Id = l.Int( 1 ), Flags = l.Int( 2 ), A = V( l, 3 ), Radius = l.Float( 6 ) } );
				else throw l.Bad( 6, "auzo con menos de 7 campos" );
				break;
			case Section.Mult: // el juego no la carga
				break;
		}
	}
}
