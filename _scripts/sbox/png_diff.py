"""Compara capturas PNG seguidas de la misma vista (parpadeo): cuántos píxeles cambian entre cada par y en qué zona.
Lector PNG en Python puro (8 bits, RGB o RGBA, sin entrelazado; lo que guarda s&box), sin PIL.

Uso:  python -I _scripts/sbox/png_diff.py a.png b.png [c.png ...] [--umbral 24] [--alto 0.55]
  --alto  compara solo la parte de arriba (fracción de la altura): deja fuera el arma del jugador, que se mece"""
import struct, sys, zlib


def leer_png(ruta):
    d = open(ruta, "rb").read()
    if d[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{ruta}: no es PNG")
    i, idat, ancho, alto, tipo = 8, b"", 0, 0, 0
    while i < len(d):
        n, = struct.unpack(">I", d[i:i + 4])
        t = d[i + 4:i + 8]
        c = d[i + 8:i + 8 + n]
        if t == b"IHDR":
            ancho, alto, prof, tipo, _, _, inter = struct.unpack(">IIBBBBB", c)
            if prof != 8 or tipo not in (2, 6) or inter:
                raise ValueError(f"{ruta}: formato no soportado (prof {prof}, tipo {tipo}, entrelazado {inter})")
        elif t == b"IDAT":
            idat += c
        i += 12 + n
    bpp = 3 if tipo == 2 else 4
    raw = zlib.decompress(idat)
    fila = ancho * bpp
    out = bytearray(alto * fila)
    prev = bytearray(fila)
    p = 0
    for y in range(alto):
        f = raw[p]
        cur = bytearray(raw[p + 1:p + 1 + fila])
        p += 1 + fila
        if f == 1:
            for x in range(bpp, fila):
                cur[x] = (cur[x] + cur[x - bpp]) & 255
        elif f == 2:
            for x in range(fila):
                cur[x] = (cur[x] + prev[x]) & 255
        elif f == 3:
            for x in range(fila):
                a = cur[x - bpp] if x >= bpp else 0
                cur[x] = (cur[x] + ((a + prev[x]) >> 1)) & 255
        elif f == 4:
            for x in range(fila):
                a = cur[x - bpp] if x >= bpp else 0
                b = prev[x]
                c = prev[x - bpp] if x >= bpp else 0
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                cur[x] = (cur[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        out[y * fila:(y + 1) * fila] = cur
        prev = cur
    return ancho, alto, bpp, out


def comparar(a, b, umbral, alto=1.0):
    wa, ha, ba, pa = a
    wb, hb, bb, pb = b
    if (wa, ha) != (wb, hb):
        return "tamaños distintos"
    n = 0
    x0, y0, x1, y1 = wa, ha, -1, -1
    for y in range(int(ha * alto)):
        oa, ob = y * wa * ba, y * wb * bb
        for x in range(wa):
            ia, ib = oa + x * ba, ob + x * bb
            if abs(pa[ia] - pb[ib]) + abs(pa[ia + 1] - pb[ib + 1]) + abs(pa[ia + 2] - pb[ib + 2]) > umbral:
                n += 1
                x0, y0, x1, y1 = min(x0, x), min(y0, y), max(x1, x), max(y1, y)
    total = wa * int(ha * alto)
    zona = f" en x {x0}-{x1}, y {y0}-{y1}" if n else ""
    return f"{n} píxeles distintos ({100.0 * n / total:.3f} %){zona}"


if __name__ == "__main__":
    opc = {}
    args = []
    it = iter(sys.argv[1:])
    for a in it:
        if a.startswith("--"):
            opc[a] = next(it)
        else:
            args.append(a)
    umbral = int(opc.get("--umbral", 24))
    alto = float(opc.get("--alto", 1.0))
    imgs = [(r, leer_png(r)) for r in args]
    for (ra, a), (rb, b) in zip(imgs, imgs[1:]):
        print(f"{ra.split(chr(92))[-1]} -> {rb.split(chr(92))[-1]}: {comparar(a, b, umbral, alto)}")
