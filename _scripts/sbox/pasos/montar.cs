// Paso obligatorio: monta `gtasa` y comprueba que quedó montado.
try
{
	await Sandbox.Mounting.Directory.Mount( "gtasa" );
}
catch ( System.Exception e )
{
	return "ERROR: Mount lanzó " + e.Message;
}
var m = Sandbox.Mounting.Directory.Get( "gtasa" );
if ( m == null ) return "FALLO: el mount gtasa no existe (¿junction sbox\\mounts\\gtasa?)";
return $"{(m.IsMounted ? "OK" : "FALLO")}: gtasa instalado={m.IsInstalled} montado={m.IsMounted}";
