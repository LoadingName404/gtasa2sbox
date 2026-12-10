// En gta_sa.exe HOODLUM ~700 funciones con nombre son solo un `jmp` (thunk) a otro sitio. ExportDecomp no vuelca
// thunks, así que este script pasa el nombre (y el namespace) del thunk a su destino cuando el destino no tiene
// nombre propio (FUN_xxxxxxxx). Escribe en el proyecto.
// Uso (postScript): PropagateThunkNames.java
// @category GTASA

import ghidra.app.script.GhidraScript;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.SourceType;

public class PropagateThunkNames extends GhidraScript {
	@Override
	protected void run() throws Exception {
		int renamed = 0, kept = 0;
		for (Function thunk : currentProgram.getFunctionManager().getFunctions(true)) {
			if (!thunk.isThunk() || thunk.isExternal()) continue;
			if (thunk.getSymbol().getSource() == SourceType.DEFAULT) continue;
			Function target = thunk.getThunkedFunction(true);
			if (target == null || target.isExternal()) continue;
			if (target.getSymbol().getSource() != SourceType.DEFAULT) { kept++; continue; }
			try {
				target.setParentNamespace(thunk.getParentNamespace());
				target.setName(thunk.getName(), SourceType.IMPORTED);
				target.setComment("Nombre tomado del thunk en " + thunk.getEntryPoint());
				renamed++;
			}
			catch (Exception e) {
				println("PropagateThunkNames: no se pudo renombrar " + target.getEntryPoint() + ": " + e.getMessage());
			}
		}
		println("PropagateThunkNames: " + renamed + " destinos renombrados, " + kept + " ya tenían nombre");
	}
}
