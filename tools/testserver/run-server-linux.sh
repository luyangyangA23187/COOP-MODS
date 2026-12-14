#!/usr/bin/env bash
# Cross-platform Linux container runner for Bannerlord Coop Dedicated Server (macOS / Linux).
# Stages an isolated copy of CoopData + 8 built mods + CKE server assets, then launches linux/amd64 container.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$SCRIPT_DIR/../.." && pwd)"
WS="$(cd "$REPO/.." && pwd)"
ROOT="$(cd "$REPO/../.." && pwd)"

pick_dir() {
  if [[ -d "$1" ]]; then printf '%s' "$1"; else printf '%s' "$2"; fi
}

ENGINE_DIR="${COOP_SERVER_ENGINE:-$(pick_dir "$WS/server-engine" "$ROOT/server-engine")}"
TRANSFER_DATA="${COOP_SERVER_DATA:-$(pick_dir "$WS/server-transfer/CoopData" "$ROOT/server-transfer/CoopData")}"
CKE_ASSETS="${COOP_CKE_ASSETS:-$(pick_dir "$WS/coop-assets/CalradiaKingdomExpansion" "$ROOT/coop-assets/CalradiaKingdomExpansion")}"
COOP_MOD_DIR="${COOP_MOD_DIR:-$(pick_dir "$WS/tools/coop-v0.1.9/Coop" "$ROOT/tools/coop-v0.1.9/Coop")}"
RUN_DIR="$REPO/_build/testserver/linux-run"
IMAGE_NAME="coop-mods-ds:ubuntu24-amd64"

CHECK_ONLY=0
KEEP_DATA=0
PORT=4300

while [[ $# -gt 0 ]]; do
  case "$1" in
    --check) CHECK_ONLY=1; shift ;;
    --keep-data) KEEP_DATA=1; shift ;;
    --port) [[ $# -ge 2 ]] || { echo "[error] --port needs a value" >&2; exit 2; }; PORT="$2"; shift 2 ;;
    --engine) [[ $# -ge 2 ]] || { echo "[error] --engine needs a value" >&2; exit 2; }; ENGINE_DIR="$2"; shift 2 ;;
    -h|--help)
      cat <<EOF
Usage: run-server-linux.sh [--check] [--port 4300] [--keep-data] [--engine <dir>]

Environment variables:
  COOP_SERVER_ENGINE  Linux DedicatedServer engine dir (default: parent or workspace server-engine)
  COOP_SERVER_DATA    Transfer CoopData dir (default: parent or workspace server-transfer/CoopData)
  COOP_CKE_ASSETS     CKE server assets dir (default: parent or workspace coop-assets/CalradiaKingdomExpansion)
  COOP_MOD_DIR        Coop v0.1.9 mod dir (default: tools/coop-v0.1.9/Coop)
EOF
      exit 0
      ;;
    *) echo "[error] unknown arg: $1" >&2; exit 2 ;;
  esac
done

if [[ ! "$PORT" =~ ^[0-9]+$ ]]; then
  echo "[error] --port must be a number: $PORT" >&2
  exit 2
fi

MODS=(
  MultipleFix
  CoopFamily
  LivingCharacters
  AffixLoot
  CoopBattleImmersion
  HOI
  CalradiaKingdomExpansion
  CoopRtsCamera
)

MISSING=0
check_item() {
  local label="$1" ok="$2" detail="$3"
  if [[ "$ok" == "1" ]]; then
    printf "  [READY]   %-24s %s\n" "$label" "$detail"
  else
    printf "  [MISSING] %-24s %s\n" "$label" "$detail"
    MISSING=$((MISSING + 1))
  fi
}

echo "Bannerlord Coop Linux Testserver Preflight"
echo "------------------------------------------"

DOCKER_BIN="$(command -v docker || true)"
check_item "docker / OrbStack" "$([[ -n "$DOCKER_BIN" ]] && echo 1 || echo 0)" "${DOCKER_BIN:-install OrbStack or Colima}"

HAS_ENGINE=0
SERVER_BIN=""
SERVER_EXEC=""
if [[ -f "$ENGINE_DIR/BannerlordCoopServer" ]]; then
  HAS_ENGINE=1
  SERVER_BIN="BannerlordCoopServer"
  SERVER_EXEC="./BannerlordCoopServer"
elif [[ -f "$ENGINE_DIR/engine/bin/Linux64_Shipping_Server/TaleWorlds.Starter.DotNetCore.dll" ]]; then
  HAS_ENGINE=1
  SERVER_BIN="engine/bin/Linux64_Shipping_Server/TaleWorlds.Starter.DotNetCore.dll"
  SERVER_EXEC="dotnet $SERVER_BIN"
fi
check_item "Linux server engine" "$HAS_ENGINE" "$ENGINE_DIR (need Linux64_Shipping_Server + Native/SandBox/NavalDLC)"

HAS_COOP=$([[ -f "$COOP_MOD_DIR/SubModule.xml" ]] && echo 1 || echo 0)
check_item "Coop v0.1.9 mod" "$HAS_COOP" "$COOP_MOD_DIR"

HAS_SAVE=$([[ -f "$TRANSFER_DATA/DedicatedServer/Game Saves/BanGDream.sav" && -f "$TRANSFER_DATA/DedicatedServer/mod-config.json" && -f "$TRANSFER_DATA/DedicatedServer/server-config.json" ]] && echo 1 || echo 0)
check_item "BanGDream save + cfg" "$HAS_SAVE" "$TRANSFER_DATA/DedicatedServer"

HAS_CKE=$([[ -d "$CKE_ASSETS/ModuleData/DistanceCaches" && -d "$CKE_ASSETS/SceneObj/Main_map_ds" ]] && echo 1 || echo 0)
check_item "CKE server assets" "$HAS_CKE" "$CKE_ASSETS"

STAGED_OK=1
for m in "${MODS[@]}"; do
  if [[ ! -d "$REPO/mods/$m/stage/$m" ]]; then
    STAGED_OK=0
    break
  fi
done
check_item "8 built mod stages" "$STAGED_OK" "$REPO/mods/*/stage/* (run ./coop build)"

if [[ "$CHECK_ONLY" == "1" ]]; then
  echo ""
  if [[ "$MISSING" -eq 0 ]]; then
    echo "All prerequisites READY. Run \`./coop server\` to launch."
    exit 0
  else
    echo "$MISSING prerequisite(s) missing."
    exit 1
  fi
fi

if [[ "$MISSING" -gt 0 ]]; then
  echo ""
  echo "[error] $MISSING prerequisite(s) missing. Fix the [MISSING] items above, then re-run \`./coop server\`." >&2
  exit 1
fi

# Prepare isolated data-dir and mod overlay so neither server-engine nor server-transfer is mutated.
mkdir -p "$RUN_DIR/modules"
if [[ "$KEEP_DATA" == "0" || ! -d "$RUN_DIR/CoopData" ]]; then
  rm -rf "$RUN_DIR/CoopData"
  cp -R "$TRANSFER_DATA" "$RUN_DIR/CoopData"
fi

rm -rf "$RUN_DIR/modules"
mkdir -p "$RUN_DIR/modules"
for m in "${MODS[@]}"; do
  cp -R "$REPO/mods/$m/stage/$m" "$RUN_DIR/modules/$m"
done

# Inject CKE server assets (DistanceCaches + Main_map_ds -> Main_map).
mkdir -p "$RUN_DIR/modules/CalradiaKingdomExpansion/ModuleData/DistanceCaches"
mkdir -p "$RUN_DIR/modules/CalradiaKingdomExpansion/SceneObj/Main_map"
cp -R "$CKE_ASSETS/ModuleData/DistanceCaches/." "$RUN_DIR/modules/CalradiaKingdomExpansion/ModuleData/DistanceCaches/"
cp -R "$CKE_ASSETS/SceneObj/Main_map_ds/." "$RUN_DIR/modules/CalradiaKingdomExpansion/SceneObj/Main_map/"

# The server reads its UDP port from server-config.json, not the Docker publish flag.
SERVER_CONFIG="$RUN_DIR/CoopData/DedicatedServer/server-config.json"
if ! grep -Eq '"port"[[:space:]]*:[[:space:]]*[0-9]+' "$SERVER_CONFIG"; then
  echo "[error] no numeric port in $SERVER_CONFIG" >&2
  exit 1
fi
sed -E 's/("port"[[:space:]]*:[[:space:]]*)[0-9]+/\1'"$PORT"'/' "$SERVER_CONFIG" > "$SERVER_CONFIG.tmp"
mv "$SERVER_CONFIG.tmp" "$SERVER_CONFIG"

# Build minimal ubuntu24 amd64 runtime image once.
if ! "$DOCKER_BIN" image inspect "$IMAGE_NAME" >/dev/null 2>&1; then
  echo "[info] building runtime image $IMAGE_NAME ..."
  "$DOCKER_BIN" build --platform linux/amd64 -t "$IMAGE_NAME" -f "$SCRIPT_DIR/Dockerfile.linux" "$SCRIPT_DIR"
fi

DOCKER_MOUNTS=(
  -v "$ENGINE_DIR:/server:ro"
  -v "$COOP_MOD_DIR:/server/engine/Modules/Coop:ro"
  -v "$RUN_DIR/CoopData:/data"
)
for m in "${MODS[@]}"; do
  DOCKER_MOUNTS+=(-v "$RUN_DIR/modules/$m:/server/engine/Modules/$m:ro")
done

echo "[info] launching Bannerlord Coop Dedicated Server (UDP :$PORT) ..."
echo "[info] console log: $RUN_DIR/console.log"
"$DOCKER_BIN" run --rm --platform linux/amd64 \
  -p "${PORT}:${PORT}/udp" \
  -e "COOP_DATA_DIR=/data/DedicatedServer" \
  "${DOCKER_MOUNTS[@]}" \
  "$IMAGE_NAME" \
  bash -lc "cd /server && $SERVER_EXEC --data-dir /data/DedicatedServer" \
  2>&1 | tee "$RUN_DIR/console.log"
