using System.Collections.Concurrent;
using GtaSa.Formats.Dff;

namespace GtaSa.Mount;

/// <summary>
/// Luces y destellos de sol 2DFX de cada modelo de objeto (tarea 02i). Se llena al armar el modelo
/// (<see cref="DffModelLoader.Build"/>, que ya leyó el DFF) con los efectos de su atómico de objeto
/// (<see cref="DffFile.ObjectEffects"/>, como <c>CBaseModelInfo::Init2dEffects</c>). Clave: nombre del modelo en minúsculas.
/// </summary>
public static class ModelLights
{
	/// <summary>Un efecto 2DFX con su índice en el modelo (<c>C</c> en <c>ProcessLightsForEntity</c>: cuenta todos los 2DFX).</summary>
	public readonly record struct Entry( int Index, Dff2dEffect Effect );

	// No readonly: el hotload conserva los static readonly viejos (LECCIONES_NFSC.md §5.4).
	static ConcurrentDictionary<string, Entry[]> _byModel = new( StringComparer.OrdinalIgnoreCase );

	/// <summary>Guarda las luces (y destellos de sol) de un modelo; sin ninguna, queda el arreglo vacío compartido.</summary>
	public static void Register( string model, IReadOnlyList<Dff2dEffect> effects )
	{
		var list = new List<Entry>();
		for ( var i = 0; i < effects.Count; i++ )
		{
			var fx = effects[i];
			if ( (fx.Type == Dff2dEffectType.Light && fx.Light != null) || fx.Type == Dff2dEffectType.SunGlare ) list.Add( new Entry( i, fx ) );
		}
		_byModel[model] = list.Count == 0 ? Array.Empty<Entry>() : list.ToArray();
	}

	/// <summary>Las luces del modelo, o null si todavía no se armó (o se descartó).</summary>
	public static Entry[] Get( string model ) => _byModel.TryGetValue( model, out var e ) ? e : null;

	/// <summary>Olvida un modelo (cuando el caché de streaming lo descarta).</summary>
	public static void Forget( string model ) => _byModel.TryRemove( model, out _ );
}
