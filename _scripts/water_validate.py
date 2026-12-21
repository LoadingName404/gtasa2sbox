"""Validación de water.dat (tarea 02h): lectura independiente en Python contra el volcado de GtaSaTool.

Ninguna herramienta de la comunidad lee water.dat (solo gta-reversed: CWaterLevel::WaterLevelInitialise, que se portó), así que la
comparación es contra esta lectura aparte: mismos polígonos, mismos vértices únicos (dedupe por x,y,z como el juego), orden
v0..v3 por (y, x), conteos de los arreglos del juego (1021 vértices, 301 cuadriláteros, 6 triángulos) y cobertura del mapa.

Uso:  python -I _scripts/water_validate.py [carpeta del juego]
Requiere antes:  GtaSaTool water-dump --tsv extracted/water/water.tsv   (si falta, solo se valida la lectura)."""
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
GAME = sys.argv[1] if len(sys.argv) > 1 else r"E:\SteamLibrary\steamapps\common\Grand Theft Auto San Andreas"
TSV = os.path.join(ROOT, "extracted", "water", "water.fork.tsv" if FORK else "water.tsv")
TOOL = HARNESS if FORK else os.path.join(ROOT, "src", "GtaSaTool", "bin", "Release", "net10.0", "GtaSaTool.exe")
if FORK:   # el arnés vuelca el TSV con los datos que leyó el fork
    os.makedirs(os.path.dirname(TSV), exist_ok=True)
    subprocess.run(["dotnet", HARNESS, "water-dump", GAME, "--tsv", TSV], capture_output=True, text=True, encoding="utf-8", errors="replace")
fallos = 0


def check(ok, texto):
    global fallos
    print(("OK    " if ok else "FALLO ") + texto)
    if not ok:
        fallos += 1


def clave(v):
    return (round(v[0], 3), round(v[1], 3), round(v[2], 2))


# ---- lectura independiente de water.dat
polys = []  # (lineas, [(x,y,z,flowx,flowy,big,small)], flags)
with open(os.path.join(GAME, "data", "water.dat"), encoding="latin-1") as f:
    for n, linea in enumerate(f, 1):
        linea = linea.split(";")[0].split("#")[0].strip()
        if not linea or linea.lower() == "processed":
            continue
        t = linea.replace(",", " ").split()
        try:
            nums = [float(x) for x in t]
        except ValueError:
            continue
        nv = 4 if len(nums) >= 29 else 3
        verts = [tuple(nums[i * 7:i * 7 + 7]) for i in range(nv)]
        flags = int(nums[nv * 7]) if len(nums) > nv * 7 else 1
        polys.append((n, verts, flags))
quads = [p for p in polys if len(p[1]) == 4]
tris = [p for p in polys if len(p[1]) == 3]
print(f"water.dat: {len(polys)} polígonos, {len(quads)} cuadriláteros, {len(tris)} triángulos")
check(len(quads) == 301 and len(tris) == 6, "301 cuadriláteros y 6 triángulos (la instalación de Steam)")
unicos = {}
for _, vs, _ in polys:
    for v in vs:
        unicos.setdefault(clave(v), v)
check(len(unicos) == 1021, f"{len(unicos)} vértices únicos por (x,y,z) (arreglo del juego: 1021)")
check(all(v[3] == 0 and v[4] == 0 for v in unicos.values()), "flujo 0 en todos los vértices (por eso no se portó FindNearestWaterAndItsFlow)")
check(all(int(p[2]) in (0, 1, 3) for p in polys), f"flags en {{0,1,3}}: {sorted(set(int(p[2]) for p in polys))}")


def vis(p):
    return (int(p[2]) & 1) != 0


# ---- comparación con el volcado de la biblioteca
if os.path.exists(TSV):
    V, Q, T = {}, [], []
    for linea in open(TSV, encoding="utf-8"):
        c = linea.rstrip("\n").split("\t")
        if c[0] == "V":
            V[int(c[1])] = tuple(float(x) for x in c[2:])  # x y z big small flowx flowy
        elif c[0] == "Q":
            Q.append((int(c[1]), [int(i) for i in c[2].split(",")], int(c[3]), int(c[4])))
        elif c[0] == "T":
            T.append((int(c[1]), [int(i) for i in c[2].split(",")], int(c[3]), int(c[4])))
    check(len(V) == len(unicos), f"vértices del volcado: {len(V)} = {len(unicos)}")
    check(len(Q) == len(quads) and len(T) == len(tris), f"polígonos del volcado: {len(Q)} cuadriláteros y {len(T)} triángulos")
    malos = 0
    for lista, orig in ((Q, quads), (T, tris)):
        por_linea = {p[0]: p for p in orig}
        for linea, idx, inv, lim in lista:
            p = por_linea.get(linea)
            if p is None:
                malos += 1
                continue
            esperado = sorted(clave(v) for v in p[1])
            obtenido = sorted(clave(V[i]) for i in idx)
            if esperado != obtenido or inv != (0 if vis(p) else 1) or lim != (1 if int(p[2]) & 2 else 0):
                malos += 1
            # valores por vértice (olas) iguales a los del archivo
            for i in idx:
                x, y, z, big, small = V[i][:5]
                o = unicos[clave((x, y, z))]
                if abs(o[5] - big) > 1e-4 or abs(o[6] - small) > 1e-4:
                    malos += 1
            # orden: v0 = (minX, minY), v1 = (maxX, minY) (mismo y), v2 = (minX, maxY) en cuadriláteros
            if len(idx) == 4:
                a, b, c, d = (V[i] for i in idx)
                if not (a[1] == b[1] and a[0] < b[0] and c[1] == d[1] and c[0] < d[0] and a[1] <= c[1]):
                    malos += 1
    check(malos == 0, f"cada polígono del volcado = el de water.dat (vértices, flags, olas, orden por (y,x)): {malos} diferencias")
else:
    print("sin extracted/water/water.tsv: se omite la comparación (corre GtaSaTool water-dump --tsv extracted/water/water.tsv)")

# ---- cobertura del mapa (cada 20 m, a z = 0): contiene el punto algún polígono visible (cuadriláteros y triángulos)
def dentro_quad(p, x, y, estricto):
    xs = [v[0] for v in p[1]]
    ys = [v[1] for v in p[1]]
    if estricto:
        return min(xs) < x < max(xs) and min(ys) < y < max(ys)
    return min(xs) <= x <= max(xs) and min(ys) <= y <= max(ys)


def dentro_tri(p, x, y, estricto):
    (x0, y0), (x1, y1), (x2, y2) = [(v[0], v[1]) for v in p[1]]
    d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
    if d == 0:
        return False
    a = ((y1 - y2) * (x - x2) + (x2 - x1) * (y - y2)) / d
    b = ((y2 - y0) * (x - x2) + (x0 - x2) * (y - y2)) / d
    c = 1 - a - b
    return min(a, b, c) > 0 if estricto else min(a, b, c) >= 0


visibles_q = [p for p in quads if vis(p)]
visibles_t = [p for p in tris if vis(p)]
total = est = lax = 0
for y in range(-2990, 3000, 20):
    for x in range(-2990, 3000, 20):
        total += 1
        if any(dentro_quad(p, x, y, True) for p in visibles_q) or any(dentro_tri(p, x, y, True) for p in visibles_t):
            est += 1
        if any(dentro_quad(p, x, y, False) for p in visibles_q) or any(dentro_tri(p, x, y, False) for p in visibles_t):
            lax += 1
print(f"cobertura cada 20 m: {est}..{lax} de {total} puntos (estricto..con bordes)")
if os.path.exists(TOOL):
    r = subprocess.run((["dotnet", TOOL] if FORK else [TOOL]) + ["water-dump", GAME], capture_output=True, text=True, encoding="utf-8", errors="replace")
    linea = next((l for l in r.stdout.splitlines() if "con agua (a z" in l), "")
    print(linea.strip())
    try:
        n = int(linea.split(":")[1].split("/")[0].split()[-1])
        check(est <= n <= lax, f"la cobertura de GtaSaTool ({n}) cae entre la estricta ({est}) y la de bordes ({lax})")
    except (IndexError, ValueError):
        check(False, "no se pudo leer la cobertura de GtaSaTool")
print("\nTODO OK" if fallos == 0 else f"\n{fallos} FALLO(S)")
sys.exit(1 if fallos else 0)
