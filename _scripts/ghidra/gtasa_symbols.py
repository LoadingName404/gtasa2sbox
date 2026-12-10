"""
Tabla de símbolos para gta_sa.exe 1.0 US (HOODLUM, 14 383 616 B) a partir de dos fuentes:

  1. ghidra/bin/gta_sa.pdb: PDB de solo símbolos públicos (S_PUB32), generado desde una base de IDA de la comunidad
     (no es de Rockstar; viene con el mod CrashInfo). Sus secciones son idénticas a las del exe HOODLUM.
     Nombres mezclados: Itanium (`_ZN10CStreaming4InitEv`, sacados de la versión móvil), MSVC (`?f@C@@...`) y C.
  2. references/re/gta-reversed/source: macros RH_Scoped*Install(nombre, 0xDIRECCIÓN) dentro de su clase
     (RH_ScopedClass / RH_ScopedVirtualClass / RH_ScopedNamespace). Son los nombres del código que portamos, así que
     ganan: el nombre del PDB queda como etiqueta secundaria si es distinto.

Salida (TSV con cabecera): direccion, es_funcion (1/0), namespace ("A::B" o vacío), nombre, fuente (gtar|pdb),
alternativo (nombre del PDB cuando gta-reversed lo sustituye). Los nombres MSVC se dejan mangled: los demanglea el
analizador de Ghidra. Los Itanium se demanglean aquí (casos simples; si no se entiende, queda mangled).

Uso: python -I _scripts/ghidra/gtasa_symbols.py [salida.tsv]   (por defecto ghidra/gtasa_symbols.tsv)
"""
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
PDB = os.path.join(ROOT, "ghidra", "bin", "gta_sa.pdb")
GTAR = os.path.join(ROOT, "references", "re", "gta-reversed", "source")
OUT = os.path.join(ROOT, "ghidra", "gtasa_symbols.tsv")
IMAGE_BASE = 0x400000
CODE = ((0x401000, 0x857000), (0xCB1000, 0x12FB000))  # las dos .text del exe HOODLUM
CLASS_SEP = re.compile(r"^_?([A-Z][A-Za-z0-9]*)__([A-Za-z_~][A-Za-z0-9_]*)$")  # IDA: "CStreaming__RemoveEntity"

IDA_DEFAULT = re.compile(r"^(j_)?(sub|loc|unk|off|byte|word|dword|qword|flt|dbl|stru|asc|algn|locret|nullsub|"
                         r"unknown_libname|def|jpt|seg)_[0-9A-Fa-f]+(_\d+)?$")
BAD = re.compile(r"[^A-Za-z0-9_~.$<>,=+\-*/&|!\[\]@?]")


# ---------------------------------------------------------------- PDB (MSF 7.00)
def read_pdb(path):
    b = open(path, "rb").read()
    if not b.startswith(b"Microsoft C/C++ MSF 7.00"):
        raise ValueError("no es un PDB MSF 7.00")
    bs, _, _, ndir, _, bmap = struct.unpack_from("<6I", b, 32)
    nblk = (ndir + bs - 1) // bs
    d = b"".join(b[x * bs:(x + 1) * bs] for x in struct.unpack_from("<%dI" % nblk, b, bmap * bs))[:ndir]
    ns = struct.unpack_from("<I", d, 0)[0]
    sizes = struct.unpack_from("<%dI" % ns, d, 4)
    p, streams = 4 + 4 * ns, []
    for s in sizes:
        s = 0 if s == 0xFFFFFFFF else s
        n = (s + bs - 1) // bs
        bl = struct.unpack_from("<%dI" % n, d, p)
        p += 4 * n
        streams.append(b"".join(b[x * bs:(x + 1) * bs] for x in bl)[:s])
    dbi = streams[3]
    srs = struct.unpack_from("<H", dbi, 20)[0]
    modsz, secconsz, secmapsz, srcsz, tsmsz, _, dbgsz, ecsz = struct.unpack_from("<8i", dbi, 24)
    dbg = struct.unpack_from("<11H", dbi, 64 + modsz + secconsz + secmapsz + srcsz + tsmsz + ecsz)
    sh = streams[dbg[5]]  # cabeceras de sección
    secs = [struct.unpack_from("<I", sh, i * 40 + 12)[0] for i in range(len(sh) // 40)]
    sym, p, pubs = streams[srs], 0, {}
    while p + 4 <= len(sym):
        ln, kind = struct.unpack_from("<HH", sym, p)
        if kind == 0x110E:  # S_PUB32
            flags, off, seg = struct.unpack_from("<IIH", sym, p + 4)
            name = sym[p + 14:sym.index(b"\0", p + 14)].decode("latin1")
            if 1 <= seg <= len(secs):
                pubs[IMAGE_BASE + secs[seg - 1] + off] = (1 if flags & 2 else 0, name)
        p += 2 + ln
    return pubs


# ---------------------------------------------------------------- Itanium (casos simples)
def demangle_itanium(s):
    """_ZN10CStreaming4InitEv -> ("CStreaming", "Init"); _Z14GetGTA3ImgSizev -> ("", "GetGTA3ImgSize")."""
    if not s.startswith("_Z"):
        return None
    i, parts = 2, []

    def ident(i):
        m = re.match(r"\d+", s[i:])
        n = int(m.group())
        i += len(m.group())
        return s[i:i + n], i + n

    def skip_template(i):  # s[i] == 'I'; salta hasta su 'E' (aproximado: I, N, X, L abren)
        depth = 0
        while i < len(s):
            c = s[i]
            if c in "INXL":
                depth += 1
            elif c == "E":
                depth -= 1
                if depth == 0:
                    return i + 1
            elif c.isdigit():
                _, i = ident(i)
                continue
            i += 1
        raise ValueError

    try:
        if s[i] == "N":
            i += 1
            while s[i] in "rVKRO":
                i += 1
            while s[i] != "E":
                c = s[i]
                if c.isdigit():
                    name, i = ident(i)
                    parts.append(name)
                elif s.startswith("St", i):
                    parts.append("std")
                    i += 2
                elif c == "C" and s[i + 1] in "123":
                    parts.append(parts[-1])
                    i += 2
                elif c == "D" and s[i + 1] in "012":
                    parts.append("~" + parts[-1])
                    i += 2
                elif c == "I":
                    i = skip_template(i)
                elif c.islower() and s[i + 1].isalpha():
                    parts.append("operator_" + s[i:i + 2])
                    i += 2
                else:
                    return None
        elif s[i].isdigit():
            name, i = ident(i)
            parts.append(name)
        else:
            return None
    except (ValueError, IndexError, AttributeError):
        return None
    if not parts:
        return None
    return "::".join(parts[:-1]), parts[-1]


# ---------------------------------------------------------------- gta-reversed
SCOPE = re.compile(r"RH_Scoped(Class|VirtualClass|NamedClass|Namespace|NamespaceName)\(\s*\"?([A-Za-z_][\w:<>, ]*?)\"?\s*[,)]")
INSTALL = re.compile(r"RH_Scoped(Install|GlobalInstall|OverloadedInstall|GlobalOverloadedInstall|NamedInstall|"
                     r"NamedGlobalInstall|VMTInstall|NamedVMTInstall|VMTOverloadedInstall|VirtualInstall|"
                     r"VirtualOverloadedInstall|ConstructorInstall|DestructorInstall|VMTDestructorInstall)\(([^;]*)")
HEX = re.compile(r"0x[0-9A-Fa-f]{6,8}")


def read_gta_reversed(root):
    found = {}
    for dp, _, files in os.walk(root):
        for fn in files:
            if not fn.endswith((".cpp", ".h", ".hpp")):
                continue
            text = open(os.path.join(dp, fn), encoding="utf-8", errors="replace").read()
            if "RH_Scoped" not in text:
                continue
            header = os.path.join(dp, os.path.splitext(fn)[0] + ".h")
            header = open(header, encoding="utf-8", errors="replace").read() if os.path.exists(header) else ""
            # Ámbito por llaves: RH_ScopedClass vale hasta que se cierra el bloque donde aparece.
            depth_at = [0] * (len(text) + 1)
            depth = 0
            for k, ch in enumerate(text):
                depth_at[k] = depth
                depth += (ch == "{") - (ch == "}")
            stack = []  # (profundidad, ns)
            events = sorted([(m.start(), "s", m) for m in SCOPE.finditer(text)] +
                            [(m.start(), "i", m) for m in INSTALL.finditer(text)], key=lambda e: e[0])
            for pos, kind, m in events:
                line_start = text.rfind("\n", 0, m.start()) + 1
                if text[line_start:m.start()].lstrip().startswith(("#define", "//", "/*")) and kind == "s":
                    continue
                if text[line_start:m.start()].lstrip().startswith("#define"):
                    continue
                d = depth_at[pos]
                while stack and stack[-1][0] > d:
                    stack.pop()
                if kind == "s":
                    while stack and stack[-1][0] >= d:
                        stack.pop()
                    stack.append((d, "" if m.group(1) == "NamespaceName" else m.group(2).strip()))
                    continue
                ns = stack[-1][1] if stack else ""
                inj = None
                for im in re.finditer(r"\b([A-Za-z_]\w*)::InjectHooks\s*\(", text[:pos]):
                    inj = im.group(1)
                macro, args = m.group(1), m.group(2)
                addr = HEX.search(args)
                if not addr:
                    continue
                a = int(addr.group(), 16)
                first = args.split(",")[0].strip()
                if macro == "ConstructorInstall":
                    if not ns:
                        continue
                    space, name = ns, ns.split("::")[-1].split("<")[0]
                elif macro in ("DestructorInstall", "VMTDestructorInstall"):
                    if not ns:
                        continue
                    space, name = ns, "~" + ns.split("::")[-1].split("<")[0]
                elif macro == "NamedGlobalInstall":
                    space, name = "", first.lstrip(":")
                    if not re.fullmatch(r"[A-Za-z_]\w*", name):
                        continue
                elif "Global" in macro:
                    # Dentro de X::InjectHooks, `&fn` sin calificar encuentra antes un miembro estático de X.
                    space, name = "", first
                    if inj and re.search(r"\b" + re.escape(first) + r"\s*\(", header):
                        space = inj
                else:
                    space, name = ns, first
                if name == "Constructor" and space:
                    name = space.split("::")[-1].split("<")[0]
                elif name == "Destructor" and space:
                    name = "~" + space.split("::")[-1].split("<")[0]
                if not re.fullmatch(r"[A-Za-z_~][\w]*|operator.*", name):
                    continue
                if not any(lo <= a < hi for lo, hi in CODE):
                    continue
                found.setdefault(a, (space, BAD.sub("_", name.replace(" ", "_")),
                                     os.path.relpath(os.path.join(dp, fn), root).replace("\\", "/")))
    return found


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    pubs = read_pdb(PDB)
    gtar = read_gta_reversed(GTAR) if os.path.isdir(GTAR) else {}
    rows, stats = {}, dict(pdb=0, pdb_named=0, itanium_ok=0, itanium_fail=0, ida_class=0, gtar=0, gtar_new=0, gtar_differs=0)
    for a, (is_func, raw) in pubs.items():
        stats["pdb"] += 1
        if IDA_DEFAULT.match(raw):
            rows[a] = [is_func, "", "", "pdb", ""]
            continue
        stats["pdb_named"] += 1
        ns, name = "", raw
        if raw.startswith("_Z"):
            dm = demangle_itanium(raw)
            if dm:
                ns, name = dm
                stats["itanium_ok"] += 1
            else:
                stats["itanium_fail"] += 1
        elif "::" in raw and not raw.startswith("?") and "(" not in raw:
            ns, _, name = raw.rpartition("::")
            ns = "::".join(BAD.sub("_", p) for p in ns.split("::") if p)
            stats["ida_class"] += 1
        elif CLASS_SEP.match(raw):
            ns, name = CLASS_SEP.match(raw).groups()
            stats["ida_class"] += 1
        rows[a] = [is_func, ns, BAD.sub("_", name), "pdb", ""]
    for a, (ns, name, src) in gtar.items():
        stats["gtar"] += 1
        old = rows.get(a)
        if old is None:
            stats["gtar_new"] += 1
            rows[a] = [1, ns, name, "gtar", ""]
            continue
        prev = (old[1] + "::" if old[1] else "") + old[2]
        cur = (ns + "::" if ns else "") + name
        alt = ""
        if old[2] and prev != cur:
            stats["gtar_differs"] += 1
            alt = old[2] if not old[1] else prev
        rows[a] = [1, ns, name, "gtar", alt]
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write("direccion\tes_funcion\tnamespace\tnombre\tfuente\talternativo\n")
        for a in sorted(rows):
            r = rows[a]
            f.write(f"{a:08X}\t{r[0]}\t{r[1]}\t{r[2]}\t{r[3]}\t{BAD.sub('_', r[4])}\n")
    print(f"{len(rows)} símbolos -> {out}")
    print(" ".join(f"{k}={v}" for k, v in stats.items()))


if __name__ == "__main__":
    main()
