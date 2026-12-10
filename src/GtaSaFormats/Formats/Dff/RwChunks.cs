using System.Collections.Generic;
using System.IO;
using GtaSa.Formats.Rw;

namespace GtaSa.Formats.Dff;

/// <summary>Un chunk hijo dentro de un buffer: tipo, versión cruda y rango del contenido [Body, End).</summary>
internal readonly struct RwChunkRef
{
	public readonly uint Type;
	public readonly uint Version;
	public readonly int Body;
	public readonly int End;
	public int Size => End - Body;
	public RwChunkRef( uint type, uint version, int body, int end ) { Type = type; Version = version; Body = body; End = end; }
}

internal static class RwChunks
{
	/// <summary>
	/// Recorre los chunks hijos de [start, end). Un hijo que se sale del padre es error (<see cref="InvalidDataException"/>).
	/// Menos de 12 B al final del padre se ignoran (relleno).
	/// </summary>
	public static IEnumerable<RwChunkRef> Children( byte[] data, int start, int end )
	{
		var pos = start;
		while ( pos + RwChunkHeader.Size <= end )
		{
			var h = RwChunkHeader.Parse( data, pos );
			var body = pos + RwChunkHeader.Size;
			var chEnd = (long)body + h.DataSize;
			if ( chEnd > end )
				throw new InvalidDataException( $"Chunk {RwChunkId.Name( h.Type )} en {pos} mide {h.DataSize} B y se sale del padre (termina en {end})." );
			yield return new RwChunkRef( h.Type, h.RawVersion, body, (int)chEnd );
			pos = (int)chEnd;
		}
	}
}
