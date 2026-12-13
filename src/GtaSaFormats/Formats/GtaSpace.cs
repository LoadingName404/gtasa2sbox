namespace GtaSa.Formats;

/// <summary>
/// Único lugar con las constantes de ejes y unidades del juego. La biblioteca entrega todo en el espacio de GTA SA; la
/// conversión a s&amp;box se hace en el mount (<c>GtaSpaceSbox</c>), solo en la frontera con el motor.
/// <para>
/// Espacio de GTA SA (verificado en la 02b, ver <c>docs/formatos.md</c> → "Ejes"): <b>metros</b>, X = este, Y = norte,
/// Z = arriba. Es dextrógiro (X × Y = Z), como RenderWare. Las caras frontales de los DFF van en sentido
/// <b>antihorario visto desde el lado de la normal</b>: <c>dff-survey</c> midió 1 547 708 triángulos cuya cruz
/// (v1 − v0) × (v2 − v0) apunta como las normales de sus vértices, contra 14 434 al revés (0,9 %, caras dobles y
/// normales retocadas a mano).
/// </para>
/// <para>
/// s&amp;box: pulgadas, X adelante, Y izquierda, Z arriba; también dextrógiro, y sus primitivas
/// (<c>VertexBuffer.AddQuad</c>) ponen la cara frontal antihoraria vista desde la normal. Por eso la conversión es solo
/// de escala: los ejes se copian (X → X, Y → Y, Z → Z), el mapa no queda espejado y los triángulos no se invierten.
/// </para>
/// </summary>
public static class GtaSpace
{
	/// <summary>1 metro en pulgadas (unidad de s&amp;box).</summary>
	public const float MetersToInches = 39.3701f;

	/// <summary>El espacio del juego es dextrógiro (X este, Y norte, Z arriba).</summary>
	public const bool RightHanded = true;

	/// <summary>Cara frontal de los triángulos del juego: antihoraria vista desde la normal.</summary>
	public const bool FrontFaceCounterClockwise = true;

	/// <summary>
	/// Cara frontal de los triángulos de COL: <b>horaria</b> vista desde el lado de la normal. El juego calcula el plano de
	/// cada triángulo con <c>(C − A) × (B − A)</c> (<c>CColTrianglePlane</c>) y esa normal apunta al lado sólido/transitable:
	/// <c>col-survey</c> midió 581 148 triángulos casi horizontales con esa normal hacia arriba contra 53 028 hacia abajo
	/// (suelos y calles contra techos). Al revés que los DFF (<see cref="FrontFaceCounterClockwise"/>).
	/// </summary>
	public const bool ColFrontFaceCounterClockwise = false;

	/// <summary>
	/// Paso de tiempo de la física del juego (<c>CTimer::ms_fTimeStep</c> = 1 a 50 cuadros por segundo): las velocidades del
	/// juego son metros por paso (<c>m_vecMoveSpeed</c>), así que 1 unidad de velocidad = 50 m/s, y la gravedad 0,008 m/paso² =
	/// 20 m/s². Las fuerzas e impulsos del juego (<c>ApplyMoveForce</c>, la "intensidad de daño" de un choque, el uproot limit
	/// de <c>object.dat</c>) son masa × velocidad del juego: kg·m/s ÷ 50 (tarea 02o).
	/// </summary>
	public const float TimeStepSeconds = 1f / 50f;
}
