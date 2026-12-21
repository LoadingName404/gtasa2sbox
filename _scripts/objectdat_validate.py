"""Valida el lector de object.dat (tarea 02o) contra el sscanf real de la CRT de Microsoft.

Repite CObjectData::Initialise (0x5B5360, gta-reversed ObjectData.cpp): entradas 0-4 por defecto, CFileLoader::LoadLine
(control y comas -> espacio, sin blanco inicial), salta ';' y vacías, corta en '*', memset + sscanf con el formato del
juego, busca el modelo en los IDE (lectura propia de default.dat/gta.dat y sus IDE, todas las secciones) y deduplica las
entradas con el mismo operator== (atajos 0-3 incluidos). Compara campo a campo, el número de campos, si el modelo existe y
el índice final con `GtaSaTool objects --tsv`.

Uso:  python -I _scripts/objectdat_validate.py [carpeta del juego]
Salidas en extracted/objects/ (no se versionan)."""
import ctypes
import math
import os
import struct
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
GAME = next((a for a in sys.argv[1:] if not a.startswith("--")),
            r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas")

FORMAT = b"%s %f %f %f %f %f %f %f %d %d %d %d %d %f %f %f %s %f %f %f %f %f %d %d"
KINDS = "sfffffffdddddfffsfffffdd"
assert len(KINDS) == 24 and FORMAT.count(b"%") == 24


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def ide_names():
    """Nombres de modelo de todos los IDE de default.dat y gta.dat (cualquier sección con id y nombre)."""
    names = set()
    for dat in ("data/default.dat", "data/gta.dat"):
        with open(os.path.join(GAME, dat), "rb") as f:
            for raw in f.read().decode("latin-1").splitlines():
                parts = raw.strip().split(None, 1)
                if len(parts) == 2 and parts[0].upper() == "IDE":
                    path = os.path.join(GAME, parts[1].strip().replace("\\", os.sep))
                    if not os.path.exists(path):
                        continue
                    section = None
                    with open(path, "rb") as g:
                        for line in g.read().decode("latin-1").splitlines():
                            line = line.replace(",", " ").strip()
                            if not line or line.startswith("#"):
                                continue
                            word = line.split()[0].lower()
                            if section is None:
                                section = word
                                continue
                            if word == "end":
                                section = None
                                continue
                            if section in ("objs", "tobj", "anim", "cars", "peds", "weap", "hier"):
                                fields = line.split()
                                if len(fields) > 1:
                                    names.add(fields[1].lower())
    return names


def initialise(names):
    crt = ctypes.cdll.msvcrt
    crt.sscanf.restype = ctypes.c_int
    default0 = dict(mass=f32(99999.0), turn=f32(99999.0), air=f32(0.99), elast=f32(0.1), buoy=f32(1599.9841), uproot=0.0,
                    dammult=1.0, effect=0, special=0, cam=2, explode=0, fx=0, fxx=0.0, fxy=0.0, fxz=0.0, fxname=None,
                    smash=0.0, bvx=0.0, bvy=0.0, bvz=0.0, bvr=0.0, gun=0, sparks=0)
    infos = [dict(default0), dict(default0, cam=0), dict(default0, special=4), dict(default0, cam=0, special=4),
             dict(default0, special=5)]
    keys = [k for k in default0]
    rows = []
    with open(os.path.join(GAME, "data", "object.dat"), "rb") as f:
        lines = f.read().split(b"\n")
    for number, raw in enumerate(lines, 1):
        line = bytes(32 if (c < 32 or c == 44) else c for c in raw).lstrip(b" ")
        if not line or line[0] == 0x3B:  # ';'
            continue
        if line[0] == 0x2A:  # '*'
            break
        slots = []
        for k in KINDS:
            slots.append(ctypes.create_string_buffer(256) if k == "s" else ctypes.c_int(0) if k == "d" else ctypes.c_float(0.0))
        n = crt.sscanf(line, FORMAT, *[s if isinstance(s, ctypes.Array) else ctypes.byref(s) for s in slots])
        v = [s.value for s in slots]
        model = v[0].decode("latin-1")
        mass = v[1]
        percent = v[5]
        buoy = f32(f32(100.0 / percent) * f32(mass / 125.0)) if percent != 0 else math.inf
        info = dict(mass=v[1], turn=v[2], air=v[3], elast=v[4], buoy=buoy, uproot=v[6], dammult=v[7],
                    effect=v[8] & 0xFF, special=v[9] & 0xFF, cam=v[10] & 0xFF, explode=1 if (v[11] & 0xFF) else 0,
                    fx=v[12] & 0xFF, fxx=v[13], fxy=v[14], fxz=v[15],
                    fxname=(v[16].decode("latin-1") if v[12] > 0 else None), smash=v[17], bvx=v[18], bvy=v[19], bvz=v[20],
                    bvr=v[21], gun=v[22] & 0xFFFFFFFF, sparks=v[23] & 0xFFFFFFFF)
        found = model.lower() in names
        index = -1
        if found:
            d0 = infos[0]
            if info["mass"] == d0["mass"] and info["dammult"] == d0["dammult"] and info["effect"] == d0["effect"] \
                    and info["special"] in (0, 4):
                index = (0 if info["cam"] == 0 else 1) if info["special"] == 0 else (2 if info["cam"] == 0 else 3)
            else:
                def same(a, b):
                    return all((a[k] == b[k]) if k != "fxname" else ((a[k] or "").lower() == (b[k] or "").lower()) for k in keys)
                index = next((i for i, x in enumerate(infos) if same(x, info)), -1)
                if index < 0:
                    index = len(infos)
                    infos.append(info)
        rows.append((number, model, max(n, 0), percent, info, found, index))
    return rows, infos


def main():
    out = os.path.join(ROOT, "extracted", "objects")
    os.makedirs(out, exist_ok=True)
    tsv = os.path.join(out, "object.dat.fork.tsv" if FORK else "object.dat.tool.tsv")
    tool = os.path.join(ROOT, "src", "GtaSaTool")
    cmd = ["dotnet", HARNESS] if FORK else ["dotnet", "run", "--project", tool, "-c", "Release", "--"]
    r = subprocess.run(cmd + ["objects", GAME, "--tsv", tsv], capture_output=True, text=True, encoding="utf-8")
    if r.returncode != 0:
        print(r.stdout, r.stderr)
        raise SystemExit("la herramienta falló")
    with open(tsv, encoding="utf-8") as f:
        header = f.readline().rstrip("\n").split("\t")
        tool_rows = [dict(zip(header, l.rstrip("\n").split("\t"))) for l in f]

    rows, infos = initialise(ide_names())
    print(f"sscanf de msvcrt: {len(rows)} líneas de datos, {sum(1 for x in rows if x[5])} con modelo, {len(infos)} entradas")
    print(f"GtaSaTool:        {len(tool_rows)} líneas de datos, {sum(1 for x in tool_rows if x['found'] == '1')} con modelo, "
          f"{max(int(x['index']) for x in tool_rows) + 1} entradas")
    bad = 0
    if len(rows) != len(tool_rows):
        bad += 1
        print("  distinto número de líneas")
    fields = ["mass", "turn", "air", "elast", "uproot", "dammult", "effect", "special", "cam", "explode", "fx", "fxx", "fxy", "fxz",
              "smash", "bvx", "bvy", "bvz", "bvr", "gun", "sparks"]
    compared = 0
    for (number, model, n, percent, info, found, index), t in zip(rows, tool_rows):
        diffs = []
        if int(t["line"]) != number or t["model"] != model:
            diffs.append(f"línea/modelo {t['line']} {t['model']}")
        if int(t["n"]) != n:
            diffs.append(f"campos {t['n']} != {n}")
        if f32(float(t["submerged"])) != percent:
            diffs.append(f"sumergido {t['submerged']} != {percent!r}")
        for k in fields:
            mine = float(t[k]) if k in ("mass", "turn", "air", "elast", "uproot", "dammult", "fxx", "fxy", "fxz", "smash", "bvx", "bvy", "bvz", "bvr") else int(t[k])
            ref = info[k]
            if isinstance(mine, float):
                mine = f32(mine)
            compared += 1
            if mine != ref:
                diffs.append(f"{k} {t[k]} != {ref!r}")
        if (t["fxname"] or None) != info["fxname"]:
            diffs.append(f"fxname {t['fxname']!r} != {info['fxname']!r}")
        if (t["found"] == "1") != found:
            diffs.append(f"modelo encontrado {t['found']} != {found}")
        if int(t["index"]) != index:
            diffs.append(f"índice {t['index']} != {index}")
        if diffs:
            bad += 1
            if bad <= 20:
                print(f"  línea {number} {model}: " + "; ".join(diffs))
    print(f"{len(rows)} líneas, {compared} valores comparados, {bad} líneas distintas")
    print("OK" if bad == 0 else "DIFERENCIAS")
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
