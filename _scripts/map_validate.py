"""Valida los lectores de gta.dat / IDE / IPL (GtaSaTool map-hash) contra DragonFF (references/formats/DragonFF).
Uso: python -I _scripts/map_validate.py   (tras compilar GtaSaTool)
Por archivo compara: IPL inst = nº y MD5 de (id, tipo/interior, pos, rot, lod) leídos por DragonFF (texto y binario);
IDE objs/tobj/anim = nº y MD5 de "id|modelo|txd". El resto de secciones (zone, cull, occl, grge, enex, pick, jump, cars,
tcyc, auzo, txdp, 2dfx) se compara con un contador independiente de líneas entre la cabecera y 'end' (DragonFF no sirve:
mezcla occl con tcyc). Diferencias esperadas y explicadas: los garajes sin nombre (el juego los descarta) cuentan aquí como
fila y en la herramienta como 'descartada'."""
import hashlib, io, os, struct, subprocess, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# --tool fork: valida los lectores de la rama renderware (src/ForkHarness) en vez de los de GtaSaFormats (GtaSaTool)
FORK = False
if "--tool" in sys.argv:
    _i = sys.argv.index("--tool")
    FORK = sys.argv[_i + 1].lower() == "fork"
    del sys.argv[_i:_i + 2]
HARNESS = os.path.join(ROOT, "src", "ForkHarness", "bin", "Release", "net11.0", "ForkHarness.dll")
sys.path.insert(0, os.path.join(ROOT, "references", "formats", "DragonFF"))
from gtaLib.map import MapDataUtility as U
from gtaLib.data import map_data
TOOL = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.dll")
GAME = r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"
S = map_data.data[map_data.game_version.SA]
STRUCT, ALIAS = S["structures"], S["IPL_aliases"] if "IPL_aliases" in S else {}

def md5(b): return hashlib.md5(b).hexdigest()

def img_entries():
    out = {}
    for img in ("gta3.img", "gta_int.img"):
        with open(os.path.join(GAME, "models", img), "rb") as f:
            n = struct.unpack("<I", f.read(8)[4:])[0]
            dr = f.read(n * 32)
            for i in range(n):
                off, sz, sz2 = struct.unpack("<IHH", dr[i*32:i*32+8])
                name = dr[i*32+8:i*32+32].split(b"\0")[0].decode("ascii")
                f.seek(off * 2048); data = f.read((sz or sz2) * 2048)
                out.setdefault(name.lower(), data)
    return out

def clean(text):
    """DragonFF se detiene en la primera línea vacía y no salta comentarios: se le pasa el texto sin ellos (misma semántica)."""
    return "\n".join(l.strip() for l in text.split("\n") if l.strip() and not l.strip().startswith("#")) + "\n"

def count_sections(text):
    """Cuenta líneas por sección entre cabecera y 'end' (independiente de DragonFF)."""
    counts, cur = {}, None
    for line in text.split("\n"):
        t = line.strip()
        if not t or t.startswith("#"): continue
        if cur is None:
            cur = t.split()[0].lower(); counts.setdefault(cur, 0)
        elif t.lower().startswith("end"): cur = None
        else:
            if cur == "path": break  # el juego deja de leer tras la primera línea de path (IPL)
            counts[cur] += 1
    return counts

def main():
    rows = subprocess.run(["dotnet", TOOL, "map-hash"], capture_output=True, text=True, check=True).stdout.splitlines()
    imgs = img_entries()
    ours = {}
    for r in rows:
        name, sec, cnt, h = r.split("\t")
        ours.setdefault(name, {})[sec] = (int(cnt), h)
    bad = tot = 0
    for name, secs in ours.items():
        tot += 1
        low = name.lower()
        is_img = "/" not in name
        data = imgs[low] if is_img else open(os.path.join(GAME, name.replace("/", os.sep)), "rb").read() if os.path.exists(os.path.join(GAME, name.replace("/", os.sep))) else None
        if data is None:
            # el juego abre en minúsculas / mayúsculas indistintas; buscar sin importar caja
            d = os.path.dirname(os.path.join(GAME, name.replace("/", os.sep)))
            for fn in os.listdir(d):
                if fn.lower() == os.path.basename(name).lower(): data = open(os.path.join(d, fn), "rb").read()
        errs = []
        if low.endswith(".ide"):
            text = data.decode("latin-1")
            st = io.StringIO(clean(text)); st.name = name
            sec = U.read_text_file_from_stream(st, STRUCT, S["IDE_aliases"] if "IDE_aliases" in S else {})
            for k in ("objs", "tobj", "anim"):
                ents = sec.get(k, [])
                h = md5("\n".join(f"{e.id}|{e.modelName}|{getattr(e, 'txdName', None) or getattr(e, 'textureName', '')}" for e in ents).encode())
                if (len(ents), h) != (ours[name][k][0], ours[name][k][1]): errs.append(f"{k}: DragonFF {len(ents)} {h[:8]} vs nuestro {ours[name][k][0]} {ours[name][k][1][:8]}")
            c = count_sections(text)
            for k in ("txdp", "2dfx"):
                if c.get(k, 0) != ours[name][k][0]: errs.append(f"{k}: {c.get(k,0)} vs {ours[name][k][0]}")
        else:
            if data[:4] == b"bnry":
                sec = U.read_binary_ipl_from_stream(io.BufferedReader(io.BytesIO(data)), STRUCT)
                text = ""
            else:
                text = data.decode("latin-1")
                st = io.StringIO(clean(text)); st.name = name
                sec = U.read_text_file_from_stream(st, STRUCT, S["IPL_aliases"] if "IPL_aliases" in S else {})
            insts = sec.get("inst", [])
            b = b"".join(struct.pack("<iI7fi", int(e.id), int(e.interior), float(e.posX), float(e.posY), float(e.posZ),
                                     float(e.rotX), float(e.rotY), float(e.rotZ), float(e.rotW), int(e.lod)) for e in insts)
            if (len(insts), md5(b)) != (ours[name]["inst"][0], ours[name]["inst"][1]):
                errs.append(f"inst: DragonFF {len(insts)} {md5(b)[:8]} vs nuestro {ours[name]['inst'][0]} {ours[name]['inst'][1][:8]}")
            if data[:4] == b"bnry":
                ncar = struct.unpack("<I", data[20:24])[0]
                if ncar != ours[name]["cars"][0]: errs.append(f"cars binario: {ncar} vs {ours[name]['cars'][0]}")
            else:
                c = count_sections(text)
                for k, kk in (("zone", "zone"), ("cull", "cull"), ("occl", "occ"), ("grge", "grge"), ("enex", "enex"), ("pick", "pick"),
                              ("jump", "jump"), ("cars", "cars"), ("tcyc", "tcyc"), ("auzo", "auzo")):
                    if c.get(k, 0) != ours[name][kk][0]: errs.append(f"{k}: {c.get(k,0)} vs {ours[name][kk][0]}")
        if errs:
            bad += 1; print(name, "->", "; ".join(errs))
    print(f"{tot} archivos comparados, {bad} con diferencias")
    return 1 if bad else 0

sys.exit(main())
