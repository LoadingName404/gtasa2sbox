"""Valida el lector de TXD (GtaSaTool txd-hash) contra DragonFF (references/formats/DragonFF).
Uso: python -I _scripts/txd_validate.py [N_TXD_por_formato]
Compara el MD5 del RGBA de cada mip de una muestra de TXD (todos los formatos distintos que hay en la instalación)."""
import hashlib, subprocess, sys, os, struct
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# --tool fork: valida los lectores de la rama renderware (src/ForkHarness) en vez de los de GtaSaFormats (GtaSaTool)
FORK = False
if "--tool" in sys.argv:
    _i = sys.argv.index("--tool")
    FORK = sys.argv[_i + 1].lower() == "fork"
    del sys.argv[_i:_i + 2]
HARNESS = os.path.join(ROOT, "src", "ForkHarness", "bin", "Release", "net11.0", "ForkHarness.dll")
sys.path.insert(0, os.path.join(ROOT, "references", "formats", "DragonFF"))
from gtaLib import txd as dtxd
TOOL = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.dll")
GAME = r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"
PER = int(sys.argv[1]) if len(sys.argv) > 1 else 4

def run(*a):
    r = subprocess.run(["dotnet", TOOL, *a], capture_output=True, text=True, encoding="utf-8")
    return r.stdout

def img_entries(img):
    d = open(os.path.join(GAME, "models", img), "rb").read(8)
    n = struct.unpack("<I", d[4:])[0]
    with open(os.path.join(GAME, "models", img), "rb") as f:
        f.seek(8); dr = f.read(n * 32)
        for i in range(n):
            off, sz, _ = struct.unpack("<IHH", dr[i*32:i*32+8])
            name = dr[i*32+8:i*32+32].split(b"\0")[0].decode("ascii")
            if name.lower().endswith(".txd"): yield img, name, off * 2048, sz * 2048

# 1) elige TXD por formato con el propio survey (txd-hash de todos sería enorme): usa una muestra espaciada
ents = [e for im in ("gta3.img", "gta_int.img", "player.img") for e in img_entries(im)]
step = max(1, len(ents) // 120)
sample = ents[::step]
args = ["img:" + e[1] for e in sample]
mine = {}
for line in run("txd-hash", *args).splitlines():
    t = line.split("\t")
    if len(t) == 5: mine[(t[0].lower(), t[1].lower(), int(t[2]))] = (t[3], t[4])
print(f"{len(sample)} TXD, {len(mine)} mips de mi lector")

bad = 0; ok = 0; skipped = 0; kinds = {}
for img, name, off, sz in sample:
    with open(os.path.join(GAME, "models", img), "rb") as f:
        f.seek(off); data = f.read(sz)
    t = dtxd.txd(); t.load_memory(data)
    for tex in t.native_textures:
        for lvl in range(len(tex.pixels)):
            key = (name.lower(), tex.name.lower(), lvl)
            if key not in mine: continue   # mips de tamaño 0 que mi lector descarta
            fmt, mh = mine[key]
            # DragonFF escribe mal los bloques DXT de mips con ancho o alto < 4 (pisa filas): no es comparable.
            if fmt.startswith("Dxt") and (tex.get_width(lvl) < 4 or tex.get_height(lvl) < 4):
                skipped += 1; continue
            h = hashlib.md5(bytes(tex.to_rgba(lvl))).hexdigest()
            kinds.setdefault(fmt, [0, 0])
            if h == mh: ok += 1; kinds[fmt][0] += 1
            else:
                bad += 1; kinds[fmt][1] += 1
                if bad <= 8: print("DIFIERE", key, fmt)
# archivos sueltos con los formatos raros (D3D8 DXT1 y D3D8 PAL8)
for rel in (r"models\misc.txd", r"models\txd\outro.txd"):
    path = os.path.join(GAME, rel)
    mm = {}
    for line in run("txd-hash", path).splitlines():
        t = line.split("\t")
        if len(t) == 5: mm[(t[1].lower(), int(t[2]))] = (t[3], t[4])
    d = dtxd.txd(); d.load_memory(open(path, "rb").read())
    for tex in d.native_textures:
        for lvl in range(len(tex.pixels)):
            if (tex.name.lower(), lvl) not in mm: continue
            fmt, mh = mm[(tex.name.lower(), lvl)]
            if fmt.startswith("Dxt") and (tex.get_width(lvl) < 4 or tex.get_height(lvl) < 4): skipped += 1; continue
            kinds.setdefault("D3D8 " + fmt, [0, 0])
            if hashlib.md5(bytes(tex.to_rgba(lvl))).hexdigest() == mh: ok += 1; kinds["D3D8 " + fmt][0] += 1
            else: bad += 1; kinds["D3D8 " + fmt][1] += 1; print("DIFIERE", rel, tex.name, lvl)
print("iguales", ok, "distintos", bad, "omitidos (DXT <4 px)", skipped)
for k, v in kinds.items(): print(f"  {k:10} iguales={v[0]} distintos={v[1]}")
