"""Valida el lector del Breakable PLG (tarea 02o, DffBreakable) contra DragonFF (ExtensionBreakable de gtaLib/dff.py).

Por cada geometría con Breakable PLG de gta3.img y gta_int.img compara regla de posición, número de vértices, triángulos y
materiales, y MD5 de posiciones, UV, colores, triángulos (a, b, c, material), nombres de textura y máscara y colores de
material, con la salida de `GtaSaTool breakable-hash`.

Uso:  python -I _scripts/breakable_validate.py      Salidas en extracted/objects/ (no se versionan)."""
import hashlib, os, struct, subprocess, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# --tool fork: valida los lectores de la rama renderware (src/ForkHarness) en vez de los de GtaSaFormats (GtaSaTool)
FORK = False
if "--tool" in sys.argv:
    _i = sys.argv.index("--tool")
    FORK = sys.argv[_i + 1].lower() == "fork"
    del sys.argv[_i:_i + 2]
HARNESS = os.path.join(ROOT, "src", "ForkHarness", "bin", "Release", "net11.0", "ForkHarness.dll")
sys.path.insert(0, os.path.join(ROOT, "references", "formats", "DragonFF"))
from gtaLib import dff as ddff
GAME = r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"


def md5(b): return hashlib.md5(b).hexdigest()


def img_entries(img):
    with open(os.path.join(GAME, "models", img), "rb") as f:
        n = struct.unpack("<I", f.read(8)[4:])[0]
        dr = f.read(n * 32)
        for i in range(n):
            off, sz, _ = struct.unpack("<IHH", dr[i*32:i*32+8])
            name = dr[i*32+8:i*32+32].split(b"\0")[0].decode("ascii")
            if name.lower().endswith(".dff"):
                f.seek(off * 2048)
                yield name, f.read(sz * 2048)


def main():
    out = os.path.join(ROOT, "extracted", "objects")
    os.makedirs(out, exist_ok=True)
    tsv = os.path.join(out, "breakable.fork.tsv" if FORK else "breakable.tool.tsv")
    tool = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.dll")
    r = subprocess.run(["dotnet", tool, "breakable-hash", GAME, "--tsv", tsv], capture_output=True, text=True, encoding="utf-8", errors="replace")
    print(r.stdout.strip())
    if r.returncode != 0:
        print(r.stderr)
        raise SystemExit("la herramienta falló")
    with open(tsv, encoding="utf-8") as f:
        header = f.readline().rstrip("\n").split("\t")
        tool = {}
        for l in f:
            row = dict(zip(header, l.rstrip("\n").split("\t")))
            tool[(row["dff"].lower(), int(row["geom"]))] = row

    ref, seen, errors = {}, set(), 0
    for img in ("gta3.img", "gta_int.img"):
        for name, data in img_entries(img):
            if name.lower() in seen:
                continue
            seen.add(name.lower())
            try:
                d = ddff.dff(); d.load_memory(data)
            except Exception:
                errors += 1
                continue
            for c in d.clumps[:1]:
                for gi, g in enumerate(c.geometry_list):
                    b = g.extensions.get("breakable_model")
                    if b is None or b.magic == 0:
                        continue
                    pos = b"".join(struct.pack("<3f", *v) for v in b.positions)
                    uv = b"".join(struct.pack("<2f", *t) for t in b.uvs)
                    col = bytes(x for p in b.prelits for x in p)
                    tris = b"".join(struct.pack("<4i", t.a, t.b, t.c, t.material) for t in b.triangles)
                    mc = b"".join(struct.pack("<3f", *v) for v in b.ambient_colors)
                    ref[(name.lower(), gi)] = dict(rule=str(b.pos_rule), nv=str(len(b.positions)), nt=str(len(b.triangles)),
                                                   nm=str(len(b.texture_names)), pos=md5(pos), uv=md5(uv), col=md5(col),
                                                   tris=md5(tris), tex="|".join(b.texture_names), mask="|".join(b.texture_masks),
                                                   matcol=md5(mc))
    print(f"DragonFF: {len(seen)} DFF ({errors} que no abre), {len(ref)} geometrías con Breakable PLG")
    bad = 0
    for key in sorted(set(ref) | set(tool)):
        if key not in ref or key not in tool:
            bad += 1
            print(f"  {key}: solo en {'GtaSaTool' if key in tool else 'DragonFF'}")
            continue
        diffs = [k for k in ref[key] if ref[key][k] != tool[key][k]]
        if diffs:
            bad += 1
            if bad <= 20:
                print(f"  {key}: distintos {diffs}")
    print(f"{len(ref)} geometrías comparadas, {bad} distintas")
    print("OK" if bad == 0 else "DIFERENCIAS")
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
