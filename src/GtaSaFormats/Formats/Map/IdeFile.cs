using System;
using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Data;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Map;

/// <summary>Sección de objetos de un IDE de la que sale un <see cref="IdeObject"/>.</summary>
public enum IdeObjectKind { Object, TimeObject, Animated }

/// <summary>Flags de <c>objs</c>/<c>tobj</c> (<c>sItemDefinitionFlags</c> de gta-reversed).</summary>
[Flags]
public enum IdeFlags : uint
{
	IsRoad = 1 << 0,
	DrawLast = 1 << 2,
	Additive = 1 << 3,
	AnimSomething = 1 << 5,
	NoZBufferWrite = 1 << 6,
	DontReceiveShadows = 1 << 7,
	GlassType1 = 1 << 9,
	GlassType2 = 1 << 10,
	GarageDoor = 1 << 11,
	Damageable = 1 << 12,
	Tree = 1 << 13,
	Palm = 1 << 14,
	DoesNotCollideWithFlyer = 1 << 15,
	Tag = 1 << 20,
	/// <summary>Desactiva el culling de caras traseras (árboles, rejas).</summary>
	DisableBackfaceCulling = 1 << 21,
	BreakableStatue = 1 << 22,
}

/// <summary>Un modelo de mapa (<c>objs</c>, <c>tobj</c> o <c>anim</c>) del IDE.</summary>
public sealed class IdeObject
{
	public int Id;
	public string Model;
	public string Txd;
	public IdeObjectKind Kind;
	/// <summary>Solo <c>anim</c>: nombre de la animación ("null" si no tiene).</summary>
	public string AnimName;
	/// <summary>Distancias de dibujo (1 a 3; la primera es la que usa el juego). Las del formato antiguo con varios LOD se conservan.</summary>
	public float[] DrawDistances;
	public uint FlagBits;
	/// <summary>Solo <c>tobj</c>: horas de aparición (0..24).</summary>
	public int TimeOn, TimeOff;
	public string File;
	public int Line;

	public float DrawDistance => DrawDistances[0];
	public IdeFlags Flags => (IdeFlags)FlagBits;
	public bool Has( IdeFlags f ) => (FlagBits & (uint)f) != 0;
}

/// <summary>Fila de una sección que se lee pero no se interpreta todavía (<c>cars</c>, <c>peds</c>, <c>weap</c>, <c>hier</c>).</summary>
public sealed class IdeRawItem
{
	public string Section;
	public int Id;
	public string Model;
	public string Txd;
	public string[] Fields;
	public string File;
	public int Line;
}

/// <summary>Línea <c>txdp</c>: el TXD <see cref="Name"/> toma las texturas que le falten de <see cref="Parent"/>.</summary>
public sealed class IdeTxdParent
{
	public string Name, Parent;
}

/// <summary>Línea de <c>2dfx</c> del IDE: efecto 2D de un modelo. Los campos por tipo van en <see cref="Fields"/> sin interpretar.</summary>
public sealed class Ide2dfx
{
	public int ModelId;
	public RwV3 Pos;
	public int Type;
	public string[] Fields;
	public string File;
	public int Line;
}

/// <summary>
/// Lector de IDE de texto (<c>CFileLoader::LoadObjectTypes</c>). Secciones: <c>objs</c>, <c>tobj</c>, <c>anim</c>, <c>txdp</c>,
/// <c>2dfx</c>; <c>cars</c>, <c>peds</c>, <c>weap</c> y <c>hier</c> quedan como filas crudas; <c>path</c> (resto de VC) se salta.
/// Lanza <see cref="InvalidDataException"/> cuando el juego no aceptaría la línea.
/// </summary>
public sealed class IdeFile
{
	public List<IdeObject> Objects = new List<IdeObject>();
	public List<IdeRawItem> Raw = new List<IdeRawItem>();
	public List<IdeTxdParent> TxdParents = new List<IdeTxdParent>();
	public List<Ide2dfx> Effects = new List<Ide2dfx>();

	public static IdeFile Parse( byte[] data, string fileName = null )
	{
		var ide = new IdeFile();
		string section = null;
		foreach ( var l in TextLines.Read( data ) )
		{
			try
			{
				if ( section == null )
				{
					var s = l[0].ToLowerInvariant();
					switch ( s )
					{
						case "objs": case "tobj": case "anim": case "txdp": case "2dfx":
						case "cars": case "peds": case "weap": case "hier": case "path":
							section = s;
							break;
					}
					continue;
				}
				if ( l[0].StartsWith( "end", StringComparison.OrdinalIgnoreCase ) ) { section = null; continue; }

				switch ( section )
				{
					case "objs": ide.Objects.Add( ReadObj( l, fileName ) ); break;
					case "tobj": ide.Objects.Add( ReadTobj( l, fileName ) ); break;
					case "anim": ide.Objects.Add( ReadAnim( l, fileName ) ); break;
					case "txdp":
						if ( l.Count < 2 ) throw l.Bad( 1, "falta el padre" );
						ide.TxdParents.Add( new IdeTxdParent { Name = l[0], Parent = l[1] } );
						break;
					case "2dfx":
						ide.Effects.Add( new Ide2dfx
						{
							ModelId = l.Int( 0 ), Pos = new RwV3( l.Float( 1 ), l.Float( 2 ), l.Float( 3 ) ), Type = l.Int( 4 ),
							Fields = l.Fields[5..], File = fileName, Line = l.Number
						} );
						break;
					case "path": break;
					default: // cars, peds, weap, hier
						ide.Raw.Add( new IdeRawItem
						{
							Section = section, Id = l.Int( 0 ), Model = l.Count > 1 ? l[1] : null, Txd = l.Count > 2 ? l[2] : null,
							Fields = l.Fields, File = fileName, Line = l.Number
						} );
						break;
				}
			}
			catch ( InvalidDataException e ) when ( fileName != null )
			{
				throw new InvalidDataException( $"{fileName}: {e.Message}", e );
			}
		}
		return ide;
	}

	/// <summary>
	/// <c>objs</c>: <c>id modelo txd distancia flags</c>, o el formato con nº de objetos (<c>id modelo txd n d1 [d2 [d3]] flags</c>).
	/// Igual que <c>CFileLoader::LoadObject</c>: si la forma de 5 campos no sale o la distancia es &lt; 4, se prueba la otra.
	/// </summary>
	static IdeObject ReadObj( TextLine l, string file )
	{
		var o = new IdeObject { Id = l.Int( 0 ), Model = l[1], Txd = l[2], Kind = IdeObjectKind.Object, File = file, Line = l.Number };
		if ( l.Count >= 5 && l.TryFloat( 3, out var d ) && l.TryInt( 4, out var fl ) && d >= 4.0f )
		{
			o.DrawDistances = new[] { d };
			o.FlagBits = (uint)fl;
			return o;
		}
		var n = l.Int( 3 );
		switch ( n )
		{
			case 1: o.DrawDistances = new[] { l.Float( 4 ) }; o.FlagBits = l.TryInt( 5, out var f1 ) ? (uint)f1 : 0; break;
			case 2: o.DrawDistances = new[] { l.Float( 4 ), l.Float( 5 ) }; o.FlagBits = (uint)l.Int( 6 ); break;
			case 3: o.DrawDistances = new[] { l.Float( 4 ), l.Float( 5 ), l.Float( 6 ) }; o.FlagBits = (uint)l.Int( 7 ); break;
			default: throw l.Bad( 3, "nº de objetos distinto de 1..3" );
		}
		return o;
	}

	/// <summary><c>tobj</c>: como <c>objs</c> más <c>horaOn horaOff</c> al final (<c>LoadTimeObject</c>).</summary>
	static IdeObject ReadTobj( TextLine l, string file )
	{
		var o = new IdeObject { Id = l.Int( 0 ), Model = l[1], Txd = l[2], Kind = IdeObjectKind.TimeObject, File = file, Line = l.Number };
		if ( l.Count >= 7 && l.TryFloat( 3, out var d ) && l.TryInt( 4, out var fl ) && d >= 4.0f )
		{
			o.DrawDistances = new[] { d };
			o.FlagBits = (uint)fl;
			o.TimeOn = l.Int( 5 );
			o.TimeOff = l.Int( 6 );
			return o;
		}
		var n = l.Int( 3 );
		if ( n < 1 || n > 3 ) throw l.Bad( 3, "nº de objetos distinto de 1..3" );
		o.DrawDistances = new float[n];
		for ( var i = 0; i < n; i++ ) o.DrawDistances[i] = l.Float( 4 + i );
		o.FlagBits = (uint)l.Int( 4 + n );
		o.TimeOn = l.Int( 5 + n );
		o.TimeOff = l.Int( 6 + n );
		return o;
	}

	/// <summary><c>anim</c>: <c>id modelo txd animación distancia flags</c> (<c>LoadAnimatedClumpObject</c>, exige los 6 campos).</summary>
	static IdeObject ReadAnim( TextLine l, string file ) => new IdeObject
	{
		Id = l.Int( 0 ), Model = l[1], Txd = l[2], AnimName = l[3], Kind = IdeObjectKind.Animated,
		DrawDistances = new[] { l.Float( 4 ) }, FlagBits = (uint)l.Int( 5 ), File = file, Line = l.Number
	};
}
