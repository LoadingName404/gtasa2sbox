// Aplica ghidra/gtasa_symbols.tsv (_scripts/ghidra/gtasa_symbols.py) antes del autoanálisis: desensambla y crea
// funciones en las direcciones conocidas y pone los nombres (gta-reversed primero; el del PDB queda como etiqueta
// secundaria). Los nombres MSVC (?f@C@@...) se dejan mangled: los demanglea luego el analizador de Ghidra.
// Además apaga los analizadores de PDB: el gta_sa.pdb ya está dentro de la tabla y no queremos nombres duplicados.
// Uso (preScript): ApplyGtaSymbols.java <ruta a gtasa_symbols.tsv>
// @category GTASA

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.FileInputStream;
import java.nio.charset.StandardCharsets;

import ghidra.app.script.GhidraScript;
import ghidra.app.util.NamespaceUtils;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.mem.MemoryBlock;
import ghidra.program.model.symbol.Namespace;
import ghidra.program.model.symbol.SourceType;
import ghidra.program.model.symbol.Symbol;
import ghidra.program.model.symbol.SymbolTable;

public class ApplyGtaSymbols extends GhidraScript {
	@Override
	protected void run() throws Exception {
		for (String opt : new String[] { "PDB Universal", "PDB MSDIA" }) {
			try {
				setAnalysisOption(currentProgram, opt, "false");
			}
			catch (Exception e) {
				// no existe en esta versión
			}
		}
		String path = getScriptArgs().length > 0 ? getScriptArgs()[0] : askFile("gtasa_symbols.tsv", "OK").getAbsolutePath();
		SymbolTable st = currentProgram.getSymbolTable();
		int funcs = 0, names = 0, alts = 0, fails = 0;
		try (BufferedReader r = new BufferedReader(new InputStreamReader(new FileInputStream(path), StandardCharsets.UTF_8))) {
			String line = r.readLine(); // cabecera
			while ((line = r.readLine()) != null) {
				if (monitor.isCancelled()) break;
				String[] c = line.split("\t", -1);
				if (c.length < 6) continue;
				try {
					Address a = toAddr(Long.parseLong(c[0], 16));
					MemoryBlock blk = currentProgram.getMemory().getBlock(a);
					if (blk == null) { fails++; continue; }
					boolean isFunc = c[1].equals("1") && blk.isExecute();
					String ns = c[2], name = c[3], alt = c[5];
					if (isFunc && getFunctionAt(a) == null) {
						if (getInstructionAt(a) == null) disassemble(a);
						if (createFunction(a, null) != null) funcs++;
					}
					if (!name.isEmpty()) {
						Namespace parent = ns.isEmpty() ? currentProgram.getGlobalNamespace()
							: NamespaceUtils.createNamespaceHierarchy(ns, null, currentProgram, SourceType.IMPORTED);
						Function f = getFunctionAt(a);
						if (f != null) {
							f.setParentNamespace(parent);
							f.setName(name, SourceType.IMPORTED);
						}
						else {
							Symbol s = st.createLabel(a, name, parent, SourceType.IMPORTED);
							s.setPrimary();
						}
						names++;
					}
					if (!alt.isEmpty()) {
						st.createLabel(a, alt, currentProgram.getGlobalNamespace(), SourceType.IMPORTED);
						alts++;
					}
				}
				catch (Exception e) {
					fails++;
				}
			}
		}
		println("ApplyGtaSymbols: " + funcs + " funciones creadas, " + names + " nombres, " + alts + " alternativos, " + fails + " fallos");
	}
}
