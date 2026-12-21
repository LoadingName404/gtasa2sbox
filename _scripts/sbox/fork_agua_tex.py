"""03i: qué TXD aportan waterclear256 / water_old en el mount (editor abierto)."""
import os, sys, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import sbox_mcp as sm
ROOT = os.path.dirname(os.path.dirname(HERE))
PROJ = os.path.join(os.path.dirname(ROOT), "sbox-mounts", "RenderWare", ".sbproj")
CODE = r'''
await Sandbox.Mounting.Directory.Mount( "gtasa" );
var m = Sandbox.Mounting.Directory.Get( "gtasa" );
var sb = new System.Text.StringBuilder();
foreach ( var r in m.Resources.Where( r => ( r.Path.Contains( "waterclear", StringComparison.OrdinalIgnoreCase ) || r.Path.Contains( "water_old", StringComparison.OrdinalIgnoreCase ) ) ) )
	sb.AppendLine( r.Path );
return sb.ToString();
'''
p = os.path.join(HERE, "tmp_tex.cs"); open(p, "w").write(CODE)
log = open(os.path.join(HERE, "logs", "fork_agua_tex.log"), "w")
mcp = sm.Mcp(["--project", PROJ], log)
try:
    print(mcp.tool("run_csharp", {"path": p.replace("\\", "/")}))
finally:
    mcp.close()
