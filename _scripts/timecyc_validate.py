"""Valida el lector de timecyc.dat (tarea 02g) contra el sscanf real de la CRT de Microsoft.

Repite lo que hace CTimeCycle::Initialise (0x5BBAC0): CFileLoader::LoadLine (control y comas -> espacio, sin espacios
iniciales), salta líneas vacías o que empiezan por '/', y lee cada fila con el mismo formato de sscanf sobre las
MISMAS variables (los campos que una línea no trae conservan el valor anterior). Compara los 52 valores y el número de
campos con la salida de `GtaSaTool timecyc-dump --tsv`.

Uso:  python -I _scripts/timecyc_validate.py [carpeta del juego] [--archivo timecycp.dat]
Salidas en extracted/timecyc/ (no se versionan)."""
import ctypes
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# --tool fork: valida los lectores de la rama renderware (src/ForkHarness) en vez de los de GtaSaFormats (GtaSaTool)
FORK = False
if "--tool" in sys.argv:
    _i = sys.argv.index("--tool")
    FORK = sys.argv[_i + 1].lower() == "fork"
    del sys.argv[_i:_i + 2]
HARNESS = os.path.join(ROOT, "src", "ForkHarness", "bin", "Release", "net11.0", "ForkHarness.dll")
GAME = next((a for a in sys.argv[1:] if not a.startswith("--") and not a.endswith(".dat")),
            r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas")
NAME = sys.argv[sys.argv.index("--archivo") + 1] if "--archivo" in sys.argv else "timecyc.dat"

# Formato literal de gta-reversed (TimeCycle.cpp, Initialise), una letra por campo.
FORMAT = (b"%d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d %d "
          b"%f %f %f %d %d %d %f %f %f %d %d %d %d %d %d %f %f %f %f %f %f %f %f %f %f %f %f %f %d %d %f")
KINDS = "d" * 21 + "fff" + "ddd" + "fff" + "ddd" + "ddd" + "f" * 13 + "dd" + "f"
assert len(KINDS) == 52 and FORMAT.count(b"%") == 52


def scan_file(path):
    crt = ctypes.cdll.msvcrt
    crt.sscanf.restype = ctypes.c_int
    slots = [ctypes.c_int(0) if k == "d" else ctypes.c_float(0.0) for k in KINDS]
    ptrs = [ctypes.byref(s) for s in slots]
    with open(path, "rb") as f:
        lines = f.read().split(b"\n")
    rows, i = [], 0
    for _ in range(23 * 8):
        while True:
            if i >= len(lines):
                raise SystemExit(f"{path}: se acabó el archivo en la fila {len(rows)}")
            raw = lines[i]
            i += 1
            line = bytes(32 if (c < 32 or c == 44) else c for c in raw).lstrip(b" ")
            if line and line[0] != 0x2F:
                break
        n = crt.sscanf(line, FORMAT, *ptrs)
        rows.append((i, n, [s.value for s in slots]))
    return rows


def main():
    path = os.path.join(GAME, "data", NAME)
    out = os.path.join(ROOT, "extracted", "timecyc")
    os.makedirs(out, exist_ok=True)
    tsv = os.path.join(out, NAME + (".fork.tsv" if FORK else ".tool.tsv"))
    tool = os.path.join(ROOT, "src", "GtaSaTool")
    cmd = ["dotnet", HARNESS] if FORK else ["dotnet", "run", "--project", tool, "-c", "Release", "--"]
    r = subprocess.run(cmd + ["timecyc-dump", GAME, "--archivo", NAME, "--tsv", tsv], capture_output=True, text=True, encoding="utf-8")
    if r.returncode != 0:
        print(r.stdout, r.stderr)
        raise SystemExit("la herramienta falló")
    print(r.stdout)

    crt_rows = scan_file(path)
    tool_rows = []
    with open(tsv, encoding="utf-8") as f:
        for l in f:
            p = l.rstrip("\n").split("\t")
            tool_rows.append((int(p[0]), int(p[1]), int(p[2]), int(p[3]), [float(x) for x in p[4:]]))
    assert len(tool_rows) == len(crt_rows) == 184, (len(tool_rows), len(crt_rows))

    diffs = 0
    counts = {}
    for k, ((w, h, line, n, vals), (cline, cn, cvals)) in enumerate(zip(tool_rows, crt_rows)):
        assert k == w * 8 + h
        cn = max(cn, 0)
        counts[cn] = counts.get(cn, 0) + 1
        bad = [j for j in range(52) if float(ctypes.c_float(vals[j]).value) != float(ctypes.c_float(cvals[j]).value)]
        if line != cline or n != cn or bad:
            diffs += 1
            if diffs <= 20:
                print(f"DIFERENCIA clima {w} hora {h}: línea {line}/{cline}, campos {n}/{cn}, "
                      + ", ".join(f"[{j}] {vals[j]} vs {cvals[j]}" for j in bad[:8]))
    print(f"{NAME}: 184 filas, campos leídos por fila (CRT): {dict(sorted(counts.items()))}")
    print("OK: lector == sscanf de la CRT en las 184 filas" if diffs == 0 else f"FALLO: {diffs} filas distintas")
    return 1 if diffs else 0


if __name__ == "__main__":
    sys.exit(main())
