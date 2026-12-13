using System;
using System.Collections.Generic;

namespace GtaSa.Formats.World;

/// <summary>
/// Memoria de streaming de los modelos del mapa (tarea 02e, paso 2): la lista de cargados de <c>CStreaming</c> ordenada por
/// uso (<c>RequestModel</c> sobre un modelo cargado lo pasa al frente) y <c>MakeSpaceFor</c> (0x40E120), que quita del final
/// con <c>RemoveLeastUsedModel</c> (0x40CFD0) los que ninguna entidad usa (<c>m_nRefCount == 0</c>) hasta que entra lo pedido.
/// El tamaño de cada modelo es el del juego: el de su DFF en el IMG más su TXD (una vez mientras algún modelo la use), con
/// el tope de <see cref="WorldVisibility.StreamingMemoryBytes"/>. APROXIMACIÓN: sin el padre de las TXD (<c>txdp</c>) y sin
/// <c>DeleteRwObjectsBehindCamera</c> (si todo está en uso, se pasa del tope).
/// </summary>
public sealed class StreamingMemory
{
	readonly LinkedList<int> _order = new(); // frente = usado hace poco
	readonly Dictionary<int, (LinkedListNode<int> Node, long Bytes, string Txd)> _models = new();
	readonly Dictionary<string, (int Refs, long Bytes)> _txds = new( StringComparer.OrdinalIgnoreCase );

	public long Budget { get; set; } = WorldVisibility.StreamingMemoryBytes;
	public long Used { get; private set; }
	public int Count => _models.Count;

	public bool IsLoaded( int model ) => _models.ContainsKey( model );

	/// <summary>Modelo recién cargado (va al frente).</summary>
	public void Add( int model, long dffBytes, string txd, long txdBytes )
	{
		if ( _models.ContainsKey( model ) ) { Touch( model ); return; }
		var node = _order.AddFirst( model );
		_models[model] = (node, dffBytes, txd);
		Used += dffBytes;
		if ( string.IsNullOrEmpty( txd ) ) return;
		if ( _txds.TryGetValue( txd, out var t ) ) _txds[txd] = (t.Refs + 1, t.Bytes);
		else { _txds[txd] = (1, txdBytes); Used += txdBytes; }
	}

	/// <summary><c>RequestModel</c> de un modelo ya cargado: pasa al frente de la lista.</summary>
	public void Touch( int model )
	{
		if ( !_models.TryGetValue( model, out var m ) || m.Node == _order.First ) return;
		_order.Remove( m.Node );
		_order.AddFirst( m.Node );
	}

	public void Remove( int model )
	{
		if ( !_models.Remove( model, out var m ) ) return;
		_order.Remove( m.Node );
		Used -= m.Bytes;
		if ( string.IsNullOrEmpty( m.Txd ) || !_txds.TryGetValue( m.Txd, out var t ) ) return;
		if ( t.Refs > 1 ) _txds[m.Txd] = (t.Refs - 1, t.Bytes);
		else { _txds.Remove( m.Txd ); Used -= t.Bytes; }
	}

	/// <summary>
	/// <c>MakeSpaceFor</c>: mientras lo usado más <paramref name="bytes"/> pase del tope, quita el menos usado que no esté en uso.
	/// Devuelve los modelos quitados (quien los tenga cargados los suelta).
	/// </summary>
	public List<int> MakeSpaceFor( long bytes, Func<int, bool> inUse )
	{
		var removed = new List<int>();
		var node = _order.Last;
		while ( Used >= Budget - bytes && node != null )
		{
			var prev = node.Previous;
			if ( !inUse( node.Value ) )
			{
				removed.Add( node.Value );
				Remove( node.Value );
			}
			node = prev;
		}
		return removed;
	}
}
