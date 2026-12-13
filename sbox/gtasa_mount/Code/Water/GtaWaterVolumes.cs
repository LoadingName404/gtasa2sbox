using GtaSa.Formats.Dff;
using GtaSa.Formats.Water;
using Sandbox;

namespace GtaSa.Mount;

/// <summary>
/// Volúmenes de agua para el jugador de Sandbox (02h): un trigger con la etiqueta <c>water</c> y un <see cref="WaterVolume"/> por
/// cada polígono de <c>water.dat</c> (el modo de nadar de <see cref="PlayerController"/> y la flotación de los cuerpos los usan), más
/// cuatro placas para el mar de fuera del mundo (z = 0, el juego pone agua en todo lo que está más allá de ±3000 m).
/// <para>
/// APROXIMACIÓN: cada volumen es una caja con el bbox del polígono (los 6 triángulos quedan algo más grandes: el trozo del bbox
/// fuera del triángulo también es agua), de la altura media del polígono hasta <see cref="Depth"/> m más abajo, sin olas
/// (<c>WaveAmplitude</c> 0: la superficie es la tapa de la caja) y sin flujo (0 en Steam). El juego no tiene volúmenes: nadar
/// es <c>CWaterLevel::GetWaterLevel</c> en el punto del ped (<see cref="GtaWater.TryGetWaterLevel"/>).
/// </para>
/// </summary>
static class GtaWaterVolumes
{
	/// <summary>Profundidad de los volúmenes, en metros (más hondo que cualquier fondo del mapa).</summary>
	public const float Depth = 250f;
	/// <summary>Cuánto se extiende el mar de fuera del mundo, en metros desde el borde.</summary>
	public const float OutsideReach = 6000f;

	public static GameObject Build( GameObject parent, GameWater water )
	{
		var root = new GameObject( parent, true, "GTA SA: volúmenes de agua" );
		root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		var n = 0;
		foreach ( var poly in water.Quads.Concat( water.Triangles ) )
		{
			float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, zs = 0;
			foreach ( var i in poly.V )
			{
				var v = water.Vertices[i];
				x0 = Math.Min( x0, v.X ); x1 = Math.Max( x1, v.X );
				y0 = Math.Min( y0, v.Y ); y1 = Math.Max( y1, v.Y );
				zs += v.Z;
			}
			Add( root, $"agua {poly.Line}", x0, y0, x1, y1, zs / poly.V.Length );
			n++;
		}
		// Fuera del mundo: cuatro placas alrededor del cuadrado de ±3000 m.
		const float W = GameWater.WorldHalf, R = OutsideReach;
		Add( root, "mar oeste", -W - R, -W - R, -W, W + R, 0f );
		Add( root, "mar este", W, -W - R, W + R, W + R, 0f );
		Add( root, "mar sur", -W, -W - R, W, -W, 0f );
		Add( root, "mar norte", -W, W, W, W + R, 0f );
		Log.Info( $"[gtasa] agua: {n} volúmenes de agua + 4 placas de mar fuera del mundo (profundidad {Depth} m)" );
		return root;
	}

	static void Add( GameObject parent, string name, float x0, float y0, float x1, float y1, float z )
	{
		var go = new GameObject( parent, true, name );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.Tags.Add( "water" );
		var top = new RwV3( (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z );
		go.WorldPosition = GtaSpaceSbox.ToSbox( top );
		var box = go.AddComponent<BoxCollider>();
		box.IsTrigger = true;
		box.Scale = new Vector3( GtaSpaceSbox.ToSbox( x1 - x0 ), GtaSpaceSbox.ToSbox( y1 - y0 ), GtaSpaceSbox.ToSbox( Depth ) );
		box.Center = new Vector3( 0, 0, -GtaSpaceSbox.ToSbox( Depth ) * 0.5f );
#pragma warning disable CS0618 // WaterVolume está marcado obsoleto a favor de WaterBody (que dibuja su propia agua)
		var volume = go.AddComponent<WaterVolume>();
		volume.WaveAmplitude = 0f;
#pragma warning restore CS0618
	}
}
