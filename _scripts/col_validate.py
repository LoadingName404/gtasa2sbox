"""Valida el lector de COL (GtaSaTool col-hash) contra DragonFF (references/formats/DragonFF).
Uso: python -I _scripts/col_validate.py
Recorre todos los .col de los IMG de la instalación y de models/ (menos peds.col, que no es colisión). Por modelo compara:
versión, nº de esferas, cajas, vértices, triángulos, grupos de caras, vértices y triángulos de sombra, flags, y el MD5 de
esferas, cajas, vértices, triángulos, vértices de sombra y triángulos de sombra."""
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
from gtaLib import col as dcol
TOOL = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.dll")
GAME = r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"
IMGS = ("gta3.img", "gta_int.img", "player.img", "cutscene.img")

def md5(b): return hashlib.md5(b).hexdigest() if b else "-"

def img_cols(img):
    with open(os.path.join(GAME, "models", img), "rb") as f:
        n = struct.unpack("<I", f.read(8)[4:])[0]
        dr = f.read(n * 32)
        for i in range(n):
            off, sz, sz2 = struct.unpack("<IHH", dr[i*32:i*32+8])
            name = dr[i*32+8:i*32+32].split(b"\0")[0].decode("ascii")
            if name.lower().endswith(".col"):
                f.seek(off * 2048)
                yield "img:" + name, f.read((sz or sz2) * 2048)

def loose_cols():
    for dp, _, fs in os.walk(os.path.join(GAME, "models")):
        for fn in fs:
            if fn.lower().endswith(".col") and fn.lower() != "peds.col":
                p = os.path.join(dp, fn)
                yield p, open(p, "rb").read()

def v3b(vs): return b"".join(struct.pack("<3f", *v) for v in vs)

def tri_bytes(faces, legacy):
    out = b""
    for f in faces:
        if legacy: out += struct.pack("<5i", f.a, f.b, f.c, f.surface.material, f.surface.light)
        else: out += struct.pack("<5i", f.a, f.b, f.c, f.material, f.light)
    return out

def dragon_rows(data):
    c = dcol.coll(); c.load_memory(data)
    rows = []
    for m in c.models:
        legacy = m.version == 1
        sph = b""
        for s in m.spheres:
            sph += v3b([s.center]) + struct.pack("<f", s.radius) + bytes([s.surface.material, s.surface.flags, s.surface.brightness, s.surface.light])
        box = b""
        for b in m.boxes:
            box += v3b([b.min, b.max]) + bytes([b.surface.material, b.surface.flags, b.surface.brightness, b.surface.light])
        flags = m.flags
        if legacy and (m.spheres or m.boxes or m.mesh_faces): flags = 2
        rows.append([m.model_name, str(m.version), str(len(m.spheres)), str(len(m.boxes)), str(len(m.mesh_verts)), str(len(m.mesh_faces)),
                     str(len(m.face_groups)), str(len(m.shadow_verts)), str(len(m.shadow_faces)), str(flags),
                     md5(sph), md5(box), md5(v3b(m.mesh_verts)), md5(tri_bytes(m.mesh_faces, legacy)),
                     md5(v3b(m.shadow_verts)), md5(tri_bytes(m.shadow_faces, False))])
    return rows

import tempfile
files = list(loose_cols())
for im in IMGS:
    p = os.path.join(GAME, "models", im)
    if os.path.exists(p): files += [(n, d) for n, d in img_cols(im)]

total = bad = 0
tmp = tempfile.mkdtemp()
for label, data in files:
    # GtaSaTool lee "img:nombre" o una ruta; para los de IMG se escribe el archivo temporal y se le pasa la ruta.
    path = label if not label.startswith("img:") else os.path.join(tmp, label[4:])
    if label.startswith("img:"): open(path, "wb").write(data)
    out = subprocess.run(["dotnet", TOOL, "col-hash", path], capture_output=True, text=True, encoding="utf-8").stdout
    mine = []
    for line in out.splitlines():
        t = line.split("\t")
        if t[1] == "MODEL": mine.append([t[3], {"1": "1", "2": "2", "3": "3", "4": "4"}[t[4]], *t[5:11], t[11], t[12], *t[13:]])
        elif t[1] == "ERROR": print("ERROR", label, t[2]); bad += 1
    EMPTY = "d41d8cd98f00b204e9800998ecf8427e"  # MD5 de cero bytes: DragonFF usa "-" para "nada"
    mine = [[("-" if x == EMPTY else x) for x in r] for r in mine]
    theirs = dragon_rows(data)
    if len(mine) != len(theirs):
        print(f"DISTINTO {label}: {len(mine)} modelos míos, {len(theirs)} de DragonFF"); bad += 1; continue
    for a, b in zip(mine, theirs):
        total += 1
        # mis columnas: nombre, versión, esf, cajas, vért, tri, grupos, vért sombra, tri sombra, flags, 6 MD5
        if a != b:
            bad += 1
            names = "nombre versión esferas cajas vértices tri grupos vsombra tsombra flags md5esf md5caja md5vert md5tri md5vsombra md5tsombra".split()
            diff = [f"{n}: {x} ≠ {y}" for n, x, y in zip(names, a, b) if x != y]
            if bad <= 15: print(f"DISTINTO {label}:{a[0]}: " + "; ".join(diff))
print(f"{total} modelos comparados, {bad} distintos")
sys.exit(1 if bad else 0)
