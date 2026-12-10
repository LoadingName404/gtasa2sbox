"""
Ghidra sin interfaz para gta_sa.exe 1.0 US (HOODLUM). Adaptado de nfsmw2s&box/tools/ghidra/ghidra_decomp.py y
nfsc2sbox/_scripts/ghidra/nfsc_decomp.py. Cerrar la interfaz de Ghidra antes (bloqueo del proyecto).

  python -I _scripts/ghidra/gtasa_decomp.py build
      Desde cero: genera ghidra/gtasa_symbols.tsv (PDB + gta-reversed), importa ghidra/bin/gta_sa.exe en
      ghidra/project/gtasa.gpr, aplica los nombres, analiza, propaga nombres de thunks y vuelca todo a
      re/gtasa_decomp/ + index.tsv. Lento (~10-20 min): correr en segundo plano.
  python -I _scripts/ghidra/gtasa_decomp.py export
      Solo vuelve a volcar re/gtasa_decomp/ desde el proyecto ya analizado (no lo modifica).
  python -I _scripts/ghidra/gtasa_decomp.py func <regex>
      Decompila las funciones cuyo nombre completo coincida (p. ej. "CStreaming::Init" o "FUN_005b8ad0") en
      re/decomp_tmp/ y las imprime.
  python -I _scripts/ghidra/gtasa_decomp.py disasm <regex>[~<regex>...]
      Desensamblado de las funciones cuyo nombre o dirección coincida, en re/decomp_tmp/disasm.txt.

Rutas: GHIDRA_HOME y JAVA_HOME (variables de entorno) o los valores por defecto de abajo (Ghidra 12.1.4 y JDK 25
portables del usuario). El exe y el pdb se copian a mano a ghidra/bin/ desde la copia con mods (ver docs/ghidra.md).
"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
EXT = r"E:\DriveClub-AssettoCorsa\herramientas_externas"
GHIDRA = os.environ.get("GHIDRA_HOME", os.path.join(EXT, "ghidra_12.1.4_PUBLIC"))
JAVA = os.environ.get("JAVA_HOME", os.path.join(EXT, "jdk-25"))

EXE = os.path.join(ROOT, "ghidra", "bin", "gta_sa.exe")
EXE_MD5 = "2b5066bd4097ac2944ce6a9cf8fe5677"
PROJ = os.path.join(ROOT, "ghidra", "project")
TSV = os.path.join(ROOT, "ghidra", "gtasa_symbols.tsv")
LOGS = os.path.join(ROOT, "ghidra", "logs")
RE = os.path.join(ROOT, "re")
OUT = os.path.join(RE, "gtasa_decomp")
TMP = os.path.join(RE, "decomp_tmp")


def short(path):
    """Ruta 8.3 de Windows: los .bat de Ghidra fallan con '&' o espacios."""
    import ctypes
    buf = ctypes.create_unicode_buffer(1024)
    n = ctypes.windll.kernel32.GetShortPathNameW(path, buf, 1024)
    return buf.value if n else path


def headless(args, log):
    env = dict(os.environ, JAVA_HOME=JAVA)
    env["PATH"] = os.path.join(JAVA, "bin") + os.pathsep + env.get("PATH", "")
    args = [short(a) if os.path.isabs(a) and os.path.exists(a) else a for a in args]
    cmd = [os.path.join(GHIDRA, "support", "analyzeHeadless.bat"), short(PROJ), "gtasa"] + args + [
        "-max-cpu", str(os.cpu_count() or 4), "-scriptPath", short(HERE),
        "-log", os.path.join(short(LOGS), log + "_log.txt"),
        "-scriptlog", os.path.join(short(LOGS), "script_" + log + "_log.txt")]
    print(" ".join(f'"{c}"' if " " in c else c for c in cmd), flush=True)
    return subprocess.call(cmd, env=env)


def check_exe():
    import hashlib
    if not os.path.exists(EXE):
        sys.exit(f"Falta {EXE}: copiar gta_sa.exe y gta_sa.pdb de la copia con mods (docs/ghidra.md).")
    md5 = hashlib.md5(open(EXE, "rb").read()).hexdigest()
    if md5 != EXE_MD5:
        sys.exit(f"{EXE} no es el 1.0 US HOODLUM esperado (md5 {md5}, se esperaba {EXE_MD5}).")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    mode = sys.argv[1]
    for d in (PROJ, LOGS, OUT, TMP):
        os.makedirs(d, exist_ok=True)  # GetShortPathName solo funciona con rutas que existen
    if mode == "build":
        check_exe()
        subprocess.check_call([sys.executable, "-I", os.path.join(HERE, "gtasa_symbols.py"), TSV])
        return headless(["-import", EXE, "-overwrite",
                         "-preScript", "ApplyGtaSymbols.java", TSV,
                         "-postScript", "PropagateThunkNames.java",
                         "-postScript", "ExportDecomp.java", OUT], "build")
    if mode == "export":
        return headless(["-process", "gta_sa.exe", "-noanalysis", "-readOnly",
                         "-postScript", "ExportDecomp.java", OUT], "export")
    if mode == "func" and len(sys.argv) > 2:
        idx = os.path.join(TMP, "index_parcial.tsv")
        if os.path.exists(idx):
            os.remove(idx)
        rc = headless(["-process", "gta_sa.exe", "-noanalysis", "-readOnly",
                       "-postScript", "ExportDecomp.java", TMP, sys.argv[2]], "func")
        if rc == 0 and os.path.exists(idx):
            for line in open(idx, encoding="utf-8").read().splitlines()[1:]:
                print("=" * 100)
                print(open(os.path.join(TMP, line.split("\t")[3]), encoding="utf-8").read())
        return rc
    if mode == "disasm" and len(sys.argv) > 2:
        out = os.path.join(TMP, "disasm.txt")
        rc = headless(["-process", "gta_sa.exe", "-noanalysis", "-readOnly",
                       "-postScript", "DumpDisasm.java", os.path.join(short(TMP), "disasm.txt"), sys.argv[2]],
                      "disasm")
        if rc == 0 and os.path.exists(out):
            print(open(out, encoding="utf-8").read())
        return rc
    print(__doc__)
    return 1


if __name__ == "__main__":
    sys.exit(main())
