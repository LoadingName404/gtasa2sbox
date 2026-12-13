using GtaSa.Formats;
using GtaSa.Formats.Dff;
using GtaSa.Formats.Map;

namespace GtaSa.Mount;

/// <summary>
/// Conversión del espacio de GTA SA al de s&amp;box. Único lugar del mount donde se cambian ejes y unidades (regla 7).
/// Los dos espacios son dextrógiros con Z arriba y la misma cara frontal (ver <see cref="GtaSpace"/>): los ejes se
/// copian, las posiciones se escalan de metros a pulgadas y el orden de los triángulos se conserva.
/// Nombra las variables con su espacio: <c>posGta</c>, <c>posSbox</c>.
/// </summary>
public static class GtaSpaceSbox
{
	/// <summary>Los triángulos del juego se pasan a s&amp;box en el mismo orden (no hay cambio de mano).</summary>
	public const bool FlipWinding = !(GtaSpace.RightHanded && GtaSpace.FrontFaceCounterClockwise);

	/// <summary>
	/// Los triángulos de COL van al revés de los de s&amp;box (cara frontal horaria, ver <see cref="GtaSpace.ColFrontFaceCounterClockwise"/>):
	/// al pasarlos a <c>AddCollisionMesh</c> hay que invertirlos (A, C, B).
	/// </summary>
	public const bool FlipColWinding = !(GtaSpace.RightHanded && GtaSpace.ColFrontFaceCounterClockwise);

	/// <summary>Posición del juego (metros) → s&amp;box (pulgadas).</summary>
	public static Vector3 ToSbox( RwV3 posGta ) => new Vector3( posGta.X, posGta.Y, posGta.Z ) * GtaSpace.MetersToInches;

	/// <summary>Dirección o normal del juego → s&amp;box (sin escala).</summary>
	public static Vector3 DirToSbox( RwV3 dirGta ) => new Vector3( dirGta.X, dirGta.Y, dirGta.Z );

	/// <summary>Distancia en metros → pulgadas.</summary>
	public static float ToSbox( float metersGta ) => metersGta * GtaSpace.MetersToInches;

	/// <summary>Posición de s&amp;box (pulgadas) → juego (metros).</summary>
	public static RwV3 ToGta( Vector3 posSbox ) => new RwV3( posSbox.x / GtaSpace.MetersToInches, posSbox.y / GtaSpace.MetersToInches, posSbox.z / GtaSpace.MetersToInches );

	/// <summary>
	/// Rotación del juego (cuaternión estándar x, y, z, w; p. ej. <c>WorldRules.EntityRotation</c>) → s&amp;box. Mismos ejes y
	/// misma mano: se copian las componentes (tarea 02e).
	/// </summary>
	public static Rotation ToSbox( GtaQuat rotGta ) => new Rotation( rotGta.X, rotGta.Y, rotGta.Z, rotGta.W );

	/// <summary>
	/// Rumbo del juego (radianes; 0 = +Y, antihorario: <c>CPlaceable::SetHeading</c>) → rotación de s&amp;box (yaw 0 = +X):
	/// yaw = rumbo + 90° (tarea 02e).
	/// </summary>
	public static Rotation HeadingToSbox( float headingGta ) => Rotation.FromYaw( headingGta * 180f / MathF.PI + 90f );

	/// <summary>Velocidad del juego (m por paso de 1/50 s, <see cref="GtaSpace.TimeStepSeconds"/>) → s&amp;box (pulgadas/s).</summary>
	public static float SpeedToSbox( float speedGta ) => speedGta / GtaSpace.TimeStepSeconds * GtaSpace.MetersToInches;

	/// <summary>Velocidad de s&amp;box (pulgadas/s) → del juego (m por paso de 1/50 s).</summary>
	public static float SpeedToGta( float speedSbox ) => speedSbox / GtaSpace.MetersToInches * GtaSpace.TimeStepSeconds;

	/// <summary>Velocidad angular del juego (grados por paso) → s&amp;box (grados/s).</summary>
	public static float DegreesPerStepToSbox( float degreesPerStep ) => degreesPerStep / GtaSpace.TimeStepSeconds;

	/// <summary>Impulso de s&amp;box (kg·pulgada/s) → impulso del juego (kg × m por paso): el de la "intensidad de daño" y el uproot limit (02o).</summary>
	public static float ImpulseToGta( float impulseSbox ) => impulseSbox / GtaSpace.MetersToInches * GtaSpace.TimeStepSeconds;

	/// <summary>Impulso del juego (kg × m por paso) → s&amp;box (kg·pulgada/s).</summary>
	public static float ImpulseToSbox( float impulseGta ) => impulseGta / GtaSpace.TimeStepSeconds * GtaSpace.MetersToInches;

	/// <summary>UV del juego (origen arriba a la izquierda, V hacia abajo, como D3D) → s&amp;box (misma convención).</summary>
	public static Vector2 UvToSbox( RwV2 uvGta ) => new Vector2( uvGta.U, uvGta.V );
}
