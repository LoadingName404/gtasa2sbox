// Tarea 02f: shader del mundo. Compila gtasa_world.shader (fuente incrustada o de Assets) y comprueba que los modelos lo
// usan con el modo de alfa y las caras del juego: edificio opaco, reja DrawLast (mezcla, ref 100), árbol con hojas que
// mezclan y sin culling (flag DisableBackfaceCulling del IDE). El nombre del material lleva el modo: o = opaco,
// t<ref> = mezcla con recorte, tz = sin profundidad, 2s = dos caras (ModelMaterials).
// Sufijo de modo del nombre del material: "_o0", "_t100", "_t100_2s"…
static string Sufijo( string n ) { var i = n.LastIndexOf( '_' ); if ( n.EndsWith( "_2s" ) ) i = n.LastIndexOf( '_', i - 1 ); return n.Substring( i ); }
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var sw = System.Diagnostics.Stopwatch.StartNew();
var shader = await GtaSa.Mount.WorldShader.LoadAsync();
if ( shader == null ) return "FALLO: gtasa_world.shader no compiló (ver la consola)";
var sb = new System.Text.StringBuilder( $"shader {shader.ResourcePath} en {sw.ElapsedMilliseconds} ms\n" );
var pruebas = new (string modelo, string[] esperado)[]
{
	( "skyscrapper_sfs", new[] { "_o0" } ),
	( "alpha_fence", new[] { "_t100" } ),
	( "tree_hipoly10", new[] { "_o0_2s", "_t100_2s" } ),
};
var fallos = 0;
foreach ( var (modelo, esperado) in pruebas )
{
	var m = await Model.LoadAsync( $"mount://gtasa/models/{modelo}.vmdl" );
	if ( m == null || m.IsError ) { fallos++; sb.AppendLine( $"FALLO {modelo}: no cargó" ); continue; }
	var mats = m.Materials.ToList();
	var otroShader = mats.Where( x => x.Shader != shader ).Select( x => x.Name ).ToList();
	var faltan = esperado.Where( e => !mats.Any( x => x.Name.EndsWith( e ) ) ).ToList();
	var ok = otroShader.Count == 0 && faltan.Count == 0;
	if ( !ok ) fallos++;
	sb.AppendLine( $"{(ok ? "OK" : "FALLO")} {modelo}: {string.Join( " ", mats.Select( x => Sufijo( x.Name ) ) )}" +
		(otroShader.Count > 0 ? $" | sin el shader del mundo: {string.Join( ", ", otroShader )}" : "") +
		(faltan.Count > 0 ? $" | falta {string.Join( ", ", faltan )}" : "") );
}
return (fallos == 0 ? "OK" : "FALLO") + $": {pruebas.Length - fallos}/{pruebas.Length} modelos con el shader del mundo\n" + sb;
