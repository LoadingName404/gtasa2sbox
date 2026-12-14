#!/usr/bin/env bash
# Clona las referencias de la comunidad en references/ (sin versionar; ver docs/referencias.md).
# Clones superficiales, sin submódulos. Volver a correrlo salta lo que ya existe.
# Uso (Git Bash, desde cualquier carpeta):  bash _scripts/clone_all.sh
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOG="$ROOT/_scripts/clone_log.txt"
: > "$LOG"

clone() {  # clone <carpeta destino relativa a references/> <url>
  local dest="$ROOT/references/$1"
  if [ -d "$dest/.git" ]; then echo "ya está: $1" | tee -a "$LOG"; return; fi
  mkdir -p "$(dirname "$dest")"
  if git clone --depth 1 --no-recurse-submodules "$2" "$dest" >>"$LOG" 2>&1; then
    echo "ok: $1 @ $(git -C "$dest" rev-parse --short HEAD)" | tee -a "$LOG"
  else
    echo "FALLÓ: $1 ($2)" | tee -a "$LOG"
  fi
}

# Ingeniería inversa del ejecutable (direcciones de 1.0 US)
clone re/gta-reversed          https://github.com/gta-reversed/gta-reversed
clone re/plugin-sdk            https://github.com/DK22Pac/plugin-sdk

# Reimplementaciones del motor (lógica y formatos)
clone engine/SanAndreasUnity   https://github.com/in0finite/SanAndreasUnity
clone engine/librw             https://github.com/aap/librw
clone engine/openrw            https://github.com/rwengine/openrw
# re3 (GTA III) y reVC (Vice City): el original (GTAmodding/re3) está bloqueado por DMCA; espejo aprobado por el usuario.
clone_branch() {  # clone_branch <destino> <url> <rama>
  local dest="$ROOT/references/$1"
  if [ -d "$dest/.git" ]; then echo "ya está: $1" | tee -a "$LOG"; return; fi
  mkdir -p "$(dirname "$dest")"
  if git clone --depth 1 --no-recurse-submodules -b "$3" "$2" "$dest" >>"$LOG" 2>&1; then
    echo "ok: $1 @ $(git -C "$dest" rev-parse --short HEAD)" | tee -a "$LOG"
  else
    echo "FALLÓ: $1 ($2 $3)" | tee -a "$LOG"
  fi
}
clone_branch engine/re3        https://github.com/Cai1Hsu/re3 main
clone_branch engine/reVC       https://github.com/Cai1Hsu/re3 miami

# Lectores de formatos para validar
clone formats/DragonFF         https://github.com/Parik27/DragonFF
clone formats/io_scene_gta_ifp https://github.com/Psycrow101/io_scene_gta_ifp
clone formats/RWKit            https://github.com/DepsCian/RWKit

# Correcciones del juego original (saber qué bugs tiene el original y cuáles no portar)
clone misc/SilentPatch         https://github.com/CookiePLMonster/SilentPatch
clone_branch misc/sbox-mounts-renderware https://github.com/Facepunch/sbox-mounts renderware

echo "Log: $LOG"
