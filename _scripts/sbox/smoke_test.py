"""Prueba de humo del mount gtasa (tarea 01e). Correrla tras cada update de s&box (LECCIONES_NFSC.md §8.14).

Se conecta al editor ya abierto con sbox/sbox_project_base o abre uno (sbox-cli --project). Monta `gtasa`, comprueba
el log y junta los avisos. NO entra en Play salvo con --play. Si el editor es del usuario, no cierra nada.

Uso:  python -I _scripts/sbox/smoke_test.py [--play] [--solo paso1,paso2] [--lista]
Pasos (puntos de extensión): cada uno es pasos/<nombre>.cs, cuerpo de un método async de run_csharp que devuelve un
texto; si empieza por "PENDIENTE" no cuenta como fallo. Para activar uno, reemplazar su .cs cuando exista la
tarea (textura 02a, modelo 02b, shader 02f, cielo 02g, colisión 02c, zona 02e, captura de cámara).
Log: _scripts/sbox/logs/smoke_test.log"""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sbox_mcp as sm  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
PROJ = os.path.join(ROOT, "sbox", "sbox_project_base")
PASOS_DIR = os.path.join(HERE, "pasos")
# (nombre, tarea que lo rellena). El orden es el de ejecución; "montar" es obligatorio y va primero.
PASOS = [("montar", "01e"), ("textura", "02a"), ("modelo", "02b"), ("shader", "02f"), ("cielo", "02g"), ("colision", "02c"),
         ("zona_mapa", "02e"), ("captura", "camara")]
CLAVES_AVISO = ("gtasa", "GtaSa", "Exception", "rror", "nstruction")

if "--lista" in sys.argv:
    for n, t in PASOS:
        print(f"{n:10} tarea {t}  pasos/{n}.cs")
    raise SystemExit
solo = None
if "--solo" in sys.argv:
    solo = sys.argv[sys.argv.index("--solo") + 1].split(",")

os.makedirs(os.path.join(HERE, "logs"), exist_ok=True)
log = open(os.path.join(HERE, "logs", "smoke_test.log"), "w", encoding="utf-8")


def out(s):
    print(s, flush=True)
    log.write(s + "\n")
    log.flush()


def avisos(mcp):
    w = mcp.tool("read_console", {"minimumLevel": "Warn"})
    return [l for l in w.splitlines() if any(k in l for k in CLAVES_AVISO)]


fallos = 0
mcp = None
try:
    abiertos = [e for e in sm.list_editors() if os.path.normcase(e.get("project", "")).startswith(os.path.normcase(PROJ))]
    out("editor: " + ("conectando al abierto (pid %s)" % abiertos[0]["pid"] if abiertos else "abriendo uno nuevo"))
    mcp = sm.Mcp(["--project", os.path.join(PROJ, "sbox_project_base.sbproj")], log)
    st = sm.wait_compiled(mcp, log)
    out("status: " + json.dumps({k: st.get(k) for k in ("EngineVersion", "LastCompileSucceeded", "LastCompileErrors", "IsPlaying")}))
    if st.get("LastCompileSucceeded") is False:
        fallos += 1
        out("FALLO: la última compilación falló")
    if "--play" in sys.argv and not st.get("IsPlaying"):
        out(mcp.tool("play_start"))
        time.sleep(10)
    for nombre, tarea in PASOS:
        if solo and nombre not in solo:
            continue
        ruta = os.path.join(PASOS_DIR, nombre + ".cs")
        if not os.path.isfile(ruta):
            out(f"[{nombre}] sin archivo (tarea {tarea})")
            continue
        try:
            r = mcp.tool("run_csharp", {"path": ruta.replace("\\", "/")}).strip()
        except Exception as e:  # noqa: BLE001
            r = "ERROR: " + str(e)
        out(f"[{nombre}] {r}")
        if r.startswith(("ERROR", "FALLO")):
            fallos += 1
    av = avisos(mcp)
    out(f"avisos ({len(av)}):")
    for l in av[-60:]:
        out("  " + l)
    if "--play" in sys.argv:
        out(mcp.tool("play_stop"))
except Exception as e:  # noqa: BLE001
    fallos += 1
    out("ERROR: " + repr(e))
finally:
    if mcp:
        mcp.close()
out("RESULTADO: " + ("FALLO" if fallos else "OK"))
sys.exit(1 if fallos else 0)
