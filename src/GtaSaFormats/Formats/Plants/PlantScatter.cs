using System;
using System.Collections.Generic;
using GtaSa.Formats.Dff;

namespace GtaSa.Formats.Plants;

/// <summary><c>rand()</c>/<c>srand()</c> de la CRT de MSVC: el juego depende de su secuencia (hierba con <c>srand(0)</c>, objetos con una semilla por triángulo).</summary>
public struct MsvcRand
{
	uint _state;
	public MsvcRand( uint seed ) { _state = seed; }
	/// <summary><c>rand()</c>: 0..32767.</summary>
	public int Next()
	{
		unchecked { _state = _state * 214013u + 2531011u; }
		return (int)((_state >> 16) & 0x7FFF);
	}
	/// <summary>0..1 inclusive (<c>rand() / RAND_MAX</c>, el 3,051851e-05 del ejecutable es 1/32767).</summary>
	public float Next01() => Next() * (1f / 32767f);
	/// <summary><c>CGeneral::GetRandomNumberInRange( min, max )</c> de floats.</summary>
	public float Range( float min, float max ) => min + (max - min) * Next01();
}

/// <summary>
/// Un triángulo de colisión con superficie que crea plantas u objetos (<c>CPlantLocTri</c>), en metros del juego y con el orden de
/// vértices del COL (horario visto desde la normal: <c>(V3 − V1) × (V2 − V1)</c> apunta hacia arriba).
/// </summary>
public struct PlantTri
{
	public RwV3 V1, V2, V3, Center;
	/// <summary><c>m_SphereRadius</c> = distancia del centro al primer vértice × 1,75.</summary>
	public float SphereRadius;
	public int SurfaceId;
	/// <summary><c>tColLighting</c>: nibble bajo = día, alto = noche.</summary>
	public byte Light;
	public bool CreatesPlants, CreatesObjects;
	/// <summary>Plantas máximas de cada definición (<c>m_nMaxNumPlants</c>), ya con la densidad por el área.</summary>
	public ushort Num0, Num1, Num2;
	public PlantSurfProp Prop;
	/// <summary>Quién lo aportó y su posición en esa fuente (para reconocerlo entre cuadros).</summary>
	public int SourceKey, Index;

	public ushort Num( int k ) => k == 0 ? Num0 : k == 1 ? Num1 : Num2;
	public float DayLight => (Light & 0xF) / 15f;
	public float NightLight => (Light >> 4) / 15f;
	/// <summary><c>tColLighting::GetCurrentLighting</c>: mezcla día/noche con el balance del shader del mundo (0 = día, 1 = noche).</summary>
	public float CurrentLighting( float dnBalance ) => DayLight + (NightLight - DayLight) * dnBalance;
}

/// <summary>Una planta generada para un triángulo: posición del juego y escalas.</summary>
public struct PlantInstance
{
	public RwV3 Pos;
	public float ScaleXY, ScaleZ;
	/// <summary>Factor de viento de esta planta sin el viento global: <c>(rand · WBendVar + 1) · WBendScl</c>. La cabeza se desplaza <c>viento · factor · z</c> en X e Y.</summary>
	public float WindFactor;
}

/// <summary>
/// Porte de <c>CPlantLocTri::Add</c> (conteo) y de <c>CGrassRenderer::DrawTriPlants</c> (colocación): gta-reversed <c>PlantLocTri.cpp</c>,
/// <c>GrassRenderer.cpp</c>, y el decompilado de <c>DrawTriPlants</c> (0x5DAD00), que usa <c>srand( (int)seed )</c> con una semilla en [0, 1) → <b>siempre
/// <c>srand(0)</c></b>: la colocación dentro de cada triángulo es la misma para todos (barycéntricas de la misma secuencia de <c>rand()</c>).
/// </summary>
public static class PlantScatter
{
	/// <summary><c>PLANTS_MAX_DISTANCE</c>: triángulos a menos de esto (m) de la cámara crean plantas.</summary>
	public const float PlantsMaxDistance = 100f;
	/// <summary><c>PROC_OBJECTS_MAX_DISTANCE</c>: entidades a menos de esto (m) entran en la caché.</summary>
	public const float ProcObjectsMaxDistance = 340f;
	/// <summary><c>MAX_NUM_PLANT_TRIANGLES</c>.</summary>
	public const int MaxTriangles = 256;
	/// <summary><c>MAX_NUM_PROC_OBJECTS</c>: entidades en la caché.</summary>
	public const int MaxEntities = 40;
	/// <summary><c>PLANTS_ALPHA_MIN_DIST</c> / <c>PLANTS_ALPHA_MAX_DIST</c> (<c>SetCloseFarAlphaDist</c>).</summary>
	public const float CloseDist = 3f, FarDist = 60f;

	/// <summary>Calidad de efectos del menú del juego (<c>Fx_c::GetFxQuality</c>): con Low no se dibujan plantas y con Medium la distancia es la mitad.</summary>
	public enum FxQuality { Low = 0, Medium = 1, High = 2, VeryHigh = 3 }

	public static float FarDistFor( FxQuality q ) => q >= FxQuality.High ? FarDist : FarDist * 0.5f;

	public static float Area( RwV3 v1, RwV3 v2, RwV3 v3 ) => RwV3.Cross( v2 - v1, v3 - v1 ).Length * 0.5f;

	/// <summary>
	/// <c>CPlantLocTri::Add</c>: llena los datos del triángulo y los conteos por densidad. Devuelve false si la superficie no crea nada
	/// (sin plantas por densidad cero y sin objetos): el juego devuelve null y no lo guarda.
	/// </summary>
	public static bool TryMake( RwV3 v1, RwV3 v2, RwV3 v3, byte surface, byte light, bool createsPlants, bool createsObjects, PlantsFile plants, out PlantTri tri )
	{
		tri = default;
		tri.V1 = v1; tri.V2 = v2; tri.V3 = v3;
		tri.Light = light;
		tri.SurfaceId = surface;
		tri.CreatesPlants = createsPlants;
		tri.CreatesObjects = createsObjects;
		tri.Center = (v1 + v2 + v3) * (1f / 3f);
		tri.SphereRadius = (tri.Center - v1).Length * 1.75f;
		if ( createsObjects && !createsPlants ) return true;

		var prop = plants.Get( surface );
		if ( prop == null )
		{
			// El juego desreferencia null aquí si plants.dat no la lista (superficie con ProcPlant sin fila): sin plantas.
			if ( createsObjects ) { tri.CreatesPlants = false; return true; }
			return false;
		}
		tri.Prop = prop;
		var area = Area( v1, v2, v3 );
		tri.Num0 = (ushort)(area * prop.Plants[0].Density);
		tri.Num1 = (ushort)(area * prop.Plants[1].Density);
		tri.Num2 = (ushort)(area * prop.Plants[2].Density);
		if ( tri.Num0 + tri.Num1 + tri.Num2 > 0 ) return true;
		if ( createsObjects ) { tri.CreatesPlants = false; return true; }
		return false;
	}

	/// <summary>Color base de una planta (<c>DrawTriPlants</c>): <c>min(I, 255) · canal / 256</c> y, lejos, el alfa desvanecido hasta 0 en 20 m.</summary>
	public static void BaseColor( PlantData d, float camDist, float farDist, out byte r, out byte g, out byte b, out byte a )
	{
		var mult = MathF.Min( d.Intensity, 255f );
		r = (byte)((ushort)(mult * d.R) / 256);
		g = (byte)((ushort)(mult * d.G) / 256);
		b = (byte)((ushort)(mult * d.B) / 256);
		if ( camDist >= farDist )
		{
			var alpha = MathF.Floor( (farDist + 20f - camDist) * d.A / 20f );
			a = (byte)Math.Clamp( alpha, 0f, 255f );
		}
		else a = d.A;
	}

	/// <summary><c>CGrassRenderer::GenPointInTriangle</c> (0x5DAB00): refleja los pesos si pasan de 1.</summary>
	public static RwV3 PointInTriangle( RwV3 v1, RwV3 v2, RwV3 v3, float stepA, float stepB )
	{
		if ( stepA + stepB > 1f ) { stepA = 1f - stepA; stepB = 1f - stepB; }
		return v1 * (1f - stepA - stepB) + v2 * stepA + v3 * stepB;
	}

	/// <summary>
	/// Las plantas de la definición <paramref name="k"/> (0..2) de un triángulo. Cuenta <c>(max + 8) &amp; 0xFFF8</c> como el juego
	/// (de 8 en 8, al menos 8). Las más cercanas que <c>CloseDist − 2</c> a la cámara se saltan (consumen los mismos <c>rand()</c>).
	/// </summary>
	public static void Generate( in PlantTri tri, int k, RwV3 cam, List<PlantInstance> output )
	{
		var d = tri.Prop.Plants[k];
		var count = (tri.Num( k ) + 8) & 0xFFF8;
		var rng = new MsvcRand( 0 );
		var windFactorScale = d.WindScale;
		for ( var j = 0; j < count; j++ )
		{
			var x = rng.Next01();
			var y = rng.Next01();
			var pos = PointInTriangle( tri.V1, tri.V2, tri.V3, x, y );
			var r1 = rng.Next01();
			var r2 = rng.Next01();
			var r3 = rng.Next01();
			if ( (pos - cam).Length < CloseDist - 2f ) continue;
			output.Add( new PlantInstance
			{
				Pos = pos,
				ScaleXY = r1 * d.ScaleVarXY + d.ScaleXY,
				ScaleZ = r2 * d.ScaleVarZ + d.ScaleZ,
				WindFactor = (r3 * d.WindVariation + 1f) * windFactorScale,
			} );
		}
	}

	/// <summary>Tabla de viento de los árboles (<c>CWeather::saTreeWindOffsets</c>).</summary>
	static readonly float[] TreeWindOffsets = { 1f, 0.5f, 0.2f, 0.7f, 0.4f, 1f, 0.5f, 0.3f, 0.2f, 0.1f, 0.7f, 0.6f, 0.3f, 1f, 0.5f, 0.2f };

	/// <summary>
	/// <c>CPlantMgr::CalculateWindBending</c> (0x5DB3D0). <paramref name="randomSeed"/> = <c>RandomSeed</c> (un número al azar que cambia cada dos
	/// llamadas). Con viento ≥ 0,5 usa la tabla (incluye el <c>1 + …</c> del original: <c>fWindOffset += 1 + fContrib · tabla[i2]</c>).
	/// </summary>
	public static float WindBending( float wind, uint timeMs, ushort randomSeed )
	{
		if ( wind >= 0.5f )
		{
			var t = unchecked( (uint)randomSeed + timeMs * 8u );
			var i1 = (int)(((t & 0xFFFF) / 4096) % 16);
			var i2 = (i1 + 1) % 16;
			var contrib = (t % 4096) / 4096f;
			var w = (1f - contrib) * TreeWindOffsets[i1];
			w += 1f + contrib * TreeWindOffsets[i2];
			return w * wind * 0.015f;
		}
		return MathF.Sin( 6.28f / 4096f * (timeMs % 4096) ) / (wind >= 0.2f ? 125f : 200f);
	}
}
