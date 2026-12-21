"""Cliente MCP por stdio con sbox-cli (una línea JSON-RPC por mensaje). Adaptado de la clase Mcp de
nfsmw2s&box/tools/sbox/publish_cars.py (el original no se modifica). Ver LECCIONES_NFSMW.md §4."""
import json
import os
import subprocess
import time

CLI = os.path.join(os.environ.get("FACEPUNCH_ENGINE", r"C:\Program Files (x86)\Steam\steamapps\common\sbox"),
                   "bin", "managed", "sbox-cli.exe")


def list_editors():
    """Editores abiertos (sbox-cli --list) como lista de dicts; [] si no hay o falla."""
    r = subprocess.run([CLI, "--list"], capture_output=True, text=True, encoding="utf-8")
    try:
        return json.loads(r.stdout)
    except ValueError:
        return []


class Mcp:
    """Si ya hay un editor abierto con ese proyecto, `--project` se conecta a ese en vez de abrir otro."""

    def __init__(self, args, log, request_timeout=600):
        self.log = log
        self.p = subprocess.Popen([CLI, *args, "--startup-timeout", "600", "--request-timeout", str(request_timeout),
                                   "--idle-timeout", "3600"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                  stderr=log, text=True, encoding="utf-8")
        self.n = 0
        self.request("initialize", {"protocolVersion": "2024-11-05", "capabilities": {},
                                    "clientInfo": {"name": "gtasa_smoke", "version": "1"}})
        self.send({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def send(self, msg):
        self.p.stdin.write(json.dumps(msg) + "\n")
        self.p.stdin.flush()

    def request(self, method, params):
        self.n += 1
        self.send({"jsonrpc": "2.0", "id": self.n, "method": method, "params": params})
        while True:
            line = self.p.stdout.readline()
            if not line:
                raise RuntimeError("sbox-cli se cerró (ver el log)")
            try:
                msg = json.loads(line)
            except ValueError:
                continue
            if msg.get("id") == self.n:
                if "error" in msg:
                    raise RuntimeError(f"{method}: {msg['error']}")
                return msg.get("result")

    def tool(self, name, args=None):
        res = self.request("tools/call", {"name": name, "arguments": args or {}})
        text = "\n".join(c.get("text", "") for c in (res or {}).get("content", []) if c.get("type") == "text")
        if (res or {}).get("isError"):
            raise RuntimeError(f"{name}: {text}")
        return text

    def close(self):
        try:
            self.p.stdin.close()
        except OSError:
            pass
        try:
            self.p.wait(timeout=120)
        except subprocess.TimeoutExpired:
            self.p.kill()


def wait_compiled(mcp, log, timeout=900):
    t0 = time.time()
    while True:
        st = json.loads(mcp.tool("editor_status") or "{}")
        if not st.get("IsCompiling"):
            if not st.get("LastCompileSucceeded", True):
                log.write(f"aviso: la última compilación tuvo {st.get('LastCompileErrors')} errores\n")
            return st
        if time.time() - t0 > timeout:
            raise RuntimeError(f"el editor sigue compilando después de {timeout} s")
        time.sleep(3)
