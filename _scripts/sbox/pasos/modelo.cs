// Tarea 02b: modelos de DFF por mount://gtasa/models/<modelo>.vmdl. Un edificio (con prelight de día y de noche), un
// objeto con alfa y un árbol. Comprueba que cargan, cuenta mallas y que los límites tienen el tamaño del juego
// (metros → pulgadas). Devuelve una línea por prueba; "FALLO" si alguna no carga o el tamaño no cuadra.
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var pruebas = new (string modelo, string que, int mallas, Vector3 tamGta)[]
{
	// tamaño de la caja en metros, de GtaSaTool dff-dump
	( "skyscrapper_sfs", "edificio, 8 materiales", 8, new Vector3( 120.0001f, 115.8002f, 124.6412f ) ),
	( "alpha_fence", "objeto con alfa (creme128)", 1, new Vector3( 6.0025f, 12.9217f, 4.7170f ) ),
	( "tree_hipoly10", "árbol: corteza + hojas con alfa", 2, new Vector3( 11.8806f, 13.3535f, 20.6460f ) ),
};
var sb = new System.Text.StringBuilder();
var fallos = 0;
foreach ( var (modelo, que, mallas, tamGta) in pruebas )
{
	var m = Model.Load( $"mount://gtasa/models/{modelo}.vmdl" );
	if ( m == null || m.IsError ) { fallos++; sb.AppendLine( $"FALLO {modelo} ({que}): no cargó" ); continue; }
	var tam = m.Bounds.Size;
	var esperado = tamGta * 39.3701f;
	var okTam = (tam - esperado).Length < 1f;
	var okMallas = m.MeshCount == mallas;
	if ( !okTam || !okMallas ) fallos++;
	sb.AppendLine( $"{(okTam && okMallas ? "OK" : "FALLO")} {modelo} ({que}): {m.MeshCount} mallas (esperadas {mallas}), caja {tam} (esperada {esperado})" );
}
return (fallos == 0 ? "OK" : "FALLO") + $": {pruebas.Length - fallos}/{pruebas.Length} modelos\n" + sb;
