using System;
using System.Collections.Generic;
using System.IO;

namespace GtaSa.Formats.Data;

/// <summary>Un vértice de <c>water.dat</c>: posición, altura, flujo y amplitud de las olas (grandes y pequeñas).</summary>
public struct WaterDatVertex
{
	public float X, Y, Z;
	/// <summary>Flujo del agua (el juego lo guarda como <c>int8( valor · 64 )</c>; en <c>water.dat</c> de Steam siempre es 0).</summary>
	public float FlowX, FlowY;
	/// <summary>Amplitud de las olas grandes (la 1.ª, de 5000 ms) y de las pequeñas (la 2.ª y la 3.ª).</summary>
	public float BigWaves, SmallWaves;
}

/// <summary>Un cuadrilátero o triángulo de <c>water.dat</c> con sus vértices en el orden del archivo.</summary>
public sealed class WaterDatPolygon
{
	public WaterDatVertex[] Vertices;
	/// <summary>Última columna: bit 0 = visible, bit 1 = profundidad limitada (<c>CWaterLevel::AddWaterLevelQuad</c>: <c>(Flags &amp; 1) == 0</c> es invisible).</summary>
	public uint Flags;
	/// <summary>Número de línea del archivo (desde 1).</summary>
	public int Line;

	public bool IsQuad => Vertices.Length == 4;
	public bool Invisible => (Flags & 1) == 0;
	public bool LimitedDepth => (Flags & 2) != 0;
}

/// <summary>
/// <c>data/water.dat</c> (y <c>water1.dat</c>, la configuración alternativa): texto, una línea por polígono con 3 o 4
/// vértices de 7 números (<c>x y z flujoX flujoY olasGrandes olasPequeñas</c>) y un número de flags al final. La primera
/// línea ("processed") no tiene números y se ignora, como en <c>CWaterLevel::LoadDataFile</c> (0x6EAE80: si no lee el primer
/// vértice, salta la línea). Los vértices se leen mientras haya 7 números seguidos (máximo 4); lo que queda es el flag.
/// </summary>
public sealed class WaterDatFile
{
	public List<WaterDatPolygon> Polygons { get; } = new();
	public List<string> Warnings { get; } = new();

	public int QuadCount { get { var n = 0; foreach ( var p in Polygons ) if ( p.IsQuad ) n++; return n; } }
	public int TriangleCount => Polygons.Count - QuadCount;

	public static WaterDatFile Parse( byte[] data )
	{
		if ( data == null ) throw new ArgumentNullException( nameof( data ) );
		var file = new WaterDatFile();
		foreach ( var line in TextLines.Read( data ) )
		{
			var verts = new List<WaterDatVertex>( 4 );
			var i = 0;
			while ( verts.Count < 4 && i + 7 <= line.Count && TryVertex( line, i, out var v ) )
			{
				verts.Add( v );
				i += 7;
			}
			if ( verts.Count == 0 ) continue; // "processed" y líneas sin números
			if ( verts.Count < 3 )
			{
				file.Warnings.Add( $"línea {line.Number}: {verts.Count} vértice(s), se esperaban 3 o 4; se salta" );
				continue;
			}
			uint flags = 0;
			if ( i < line.Count )
			{
				if ( uint.TryParse( line[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var f ) ) flags = f;
				else file.Warnings.Add( $"línea {line.Number}: flags '{line[i]}' no es un entero; se toma 0" );
			}
			file.Polygons.Add( new WaterDatPolygon { Vertices = verts.ToArray(), Flags = flags, Line = line.Number } );
		}
		return file;
	}

	static bool TryVertex( TextLine l, int i, out WaterDatVertex v )
	{
		v = default;
		if ( !l.TryFloat( i, out v.X ) || !l.TryFloat( i + 1, out v.Y ) || !l.TryFloat( i + 2, out v.Z ) ||
			!l.TryFloat( i + 3, out v.FlowX ) || !l.TryFloat( i + 4, out v.FlowY ) ||
			!l.TryFloat( i + 5, out v.BigWaves ) || !l.TryFloat( i + 6, out v.SmallWaves ) ) return false;
		return true;
	}
}
