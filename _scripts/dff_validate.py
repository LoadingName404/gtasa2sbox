"""Valida el lector de DFF (GtaSaTool dff-hash) contra DragonFF (references/formats/DragonFF).
Uso: python -I _scripts/dff_validate.py [N_muestra]
Por geometría compara: nº de vértices, triángulos y materiales, MD5 de posiciones, normales, prelight, UV 0, prelight
nocturno, triángulos del Struct y triángulos del Bin Mesh (sin degenerados, rotados y ordenados), texturas y colores de
material. Por archivo: frames (nombres), atómicos (frame/geometría) y 2DFX (cantidad y MD5 de posiciones)."""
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
TOOL = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.dll")
GAME = r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"
N = int(sys.argv[1]) if len(sys.argv) > 1 else 400
IMGS = ("gta3.img", "gta_int.img", "player.img", "cutscene.img")
# Casos especiales elegidos del dff-survey: ADC (bloodrb), luces/2DFX, UV anim, colisión incrustada, dos clumps,
# 3 juegos UV, cartel, escalera mecánica, entradas a interiores, skin.
SPECIAL = ["bloodrb.dff", "cj_bag_reclaim.dff", "sfw_waterfall.dff", "admiral.dff", "afro.dff", "int_boxing07.dff",
           "sw_bit_05.dff", "escl_la.dff", "box_hse_09_sfxrf.dff", "andre.dff", "bnt_b_sc_m.dff", "nightlights01_sfse.dff"]

def md5(b): return hashlib.md5(b).hexdigest() if b is not None else "-"

def img_entries(img):
    with open(os.path.join(GAME, "models", img), "rb") as f:
        n = struct.unpack("<I", f.read(8)[4:])[0]
        dr = f.read(n * 32)
    for i in range(n):
        off, sz, _ = struct.unpack("<IHH", dr[i*32:i*32+8])
        name = dr[i*32+8:i*32+32].split(b"\0")[0].decode("ascii")
        if name.lower().endswith(".dff"): yield img, name, off * 2048, sz * 2048

def norm(tris):
    out = []
    for a, b, c, m in tris:
        if a == b or b == c or a == c: continue
        if b < a and b < c: a, b, c = b, c, a
        elif c < a and c < b: a, b, c = c, a, b
        out.append((a, b, c, m))
    out.sort()
    return out

def pack_tris(ts): return b"".join(struct.pack("<4i", *t) for t in ts)

def dragon(data):
    d = ddff.dff(); d.load_memory(data)
    c = d.clumps[0]
    frames = "|".join("" if f.name == "unnamed" else f.name for f in c.frame_list)
    fx = c.ext_2dfx.entries
    fxpos = b"".join(struct.pack("<3f", e.loc.x, e.loc.y, e.loc.z) for e in fx)
    atoms = ",".join(f"{a.frame}/{a.geometry}" for a in c.atomic_list)
    rows = {"FILE": [str(len(c.frame_list)), str(len(c.geometry_list)), str(len(c.atomic_list)), frames, str(len(fx)), md5(fxpos), atoms]}
    for i, g in enumerate(c.geometry_list):
        pos = b"".join(struct.pack("<3f", *v) for v in g.vertices)
        nrm = b"".join(struct.pack("<3f", *v) for v in g.normals) if g.has_normals else None
        pre = bytes(x for col in g.prelit_colors for x in col) if g.prelit_colors else None
        uv0 = b"".join(struct.pack("<2f", *t) for t in g.uv_layers[0]) if g.uv_layers else None
        evc = g.extensions.get("extra_vert_color")
        night = bytes(x for col in evc.colors for x in col) if evc else None
        st = pack_tris([(t.a, t.b, t.c, t.material) for t in g.triangles])
        rt = pack_tris(norm([(t.a, t.b, t.c, t.material) for t in g.extensions.get("mat_split", [])]))
        mats = "|".join(f"{m.textures[0].name if m.textures else ''}:{m.color.r},{m.color.g},{m.color.b},{m.color.a}" for m in g.materials)
        rows[f"GEOM{i}"] = [str(len(g.vertices)), str(g._num_triangles), str(len(g.materials)), md5(pos), md5(nrm), md5(pre),
                            md5(uv0), md5(night), md5(st), md5(rt), mats]
    return rows

ents = [e for im in IMGS for e in img_entries(im)]
step = max(1, len(ents) // N)
sample = ents[::step]
names = {e[1].lower() for e in sample}
for s in SPECIAL:
    if s not in names:
        sample += [e for e in ents if e[1].lower() == s][:1]

mine = {}
args = ["img:" + e[1] for e in sample]
for k in range(0, len(args), 200):
    out = subprocess.run(["dotnet", TOOL, "dff-hash", *args[k:k+200]], capture_output=True, text=True, encoding="utf-8").stdout
    for line in out.splitlines():
        t = line.split("\t")
        if t[1] == "FILE": mine[(t[0].lower(), "FILE")] = t[2:]
        elif t[1] == "GEOM": mine[(t[0].lower(), f"GEOM{t[2]}")] = t[3:]
        else: mine[(t[0].lower(), t[1])] = t[2:]

FIELDS = {"FILE": ["frames", "geometrías", "atómicos", "nombres", "2dfx", "pos 2dfx", "atómico→frame/geom"],
          "GEOM": ["vértices", "triángulos", "materiales", "posiciones", "normales", "prelight", "uv0", "noche", "tri struct", "tri binmesh", "materiales (tex:color)"]}
ok = bad = 0; diffs = {}
for img, name, off, sz in sample:
    with open(os.path.join(GAME, "models", img), "rb") as f:
        f.seek(off); data = f.read(sz)
    try: theirs = dragon(data)
    except Exception as e:
        print("DragonFF falla en", name, type(e).__name__, e); continue
    for key, vals in theirs.items():
        m = mine.get((name.lower(), key))
        if m is None: bad += 1; print("FALTA", name, key); continue
        labels = FIELDS["FILE" if key == "FILE" else "GEOM"]
        for lab, a, b in zip(labels, m, vals):
            if FORK and lab == "tri struct": continue   # el fork no guarda los triángulos del Struct (arma los suyos del Bin Mesh)
            if a == b: ok += 1
            else:
                bad += 1; diffs[lab] = diffs.get(lab, 0) + 1
                if diffs[lab] <= 3: print(f"DIFIERE {name} {key} {lab}: mío={a[:80]} dragonff={b[:80]}")
print(f"{len(sample)} DFF: {ok} campos iguales, {bad} distintos")
for k, v in sorted(diffs.items()): print(f"  {k}: {v} distintos")
