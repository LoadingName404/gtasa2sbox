// Tarea 02a: texturas de TXD por mount://gtasa/txd/<txd>/<textura>.vtex. DXT1, DXT3, paletizada (D3D8 PAL8, TXD suelto),
// con mips, BGRX8888 y BGRA8888. Devuelve una línea por prueba; "FALLO" si alguna no carga.
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var pruebas = new (string ruta, string que)[]
{
	( "txd/radar02/radar02", "DXT1 128x128" ),
	( "txd/mp_ranchcut/btdeck256", "DXT1 con mips 256x256" ),
	( "txd/mp_ranchcut/cj_frame_glass", "DXT3 256x256" ),
	( "txd/outro/outro", "PAL8 D3D8 512x512 (models/txd/outro.txd suelto)" ),
	( "txd/misc/whee_rim64", "DXT1 D3D8 64x64 (models/misc.txd suelto)" ),
	( "txd/weemap/ws_oldwall1", "BGRX8888 128x128" ),
	( "txd/weemap/steel256128", "BGRA8888 128x128" ),
};
var sb = new System.Text.StringBuilder();
var fallos = 0;
foreach ( var (ruta, que) in pruebas )
{
	var tex = Texture.Load( $"mount://gtasa/{ruta}.vtex" );
	if ( tex == null || !tex.IsValid() ) { fallos++; sb.AppendLine( $"FALLO {ruta} ({que}): no cargó" ); continue; }
	sb.AppendLine( $"OK {ruta} ({que}): {tex.Width}x{tex.Height}" );
}
return (fallos == 0 ? "OK" : "FALLO") + $": {pruebas.Length - fallos}/{pruebas.Length} texturas\n" + sb;
