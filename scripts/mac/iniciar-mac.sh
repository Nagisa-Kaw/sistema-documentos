#!/bin/bash
# Arranca la API y la web de SistemaDocumentos en macOS (perfil http de Development).
#   sistemadocs                      (atajo que deja instalar-mac.sh)
#   bash scripts/mac/iniciar-mac.sh  (desde el repo)
# Ctrl + C apaga las dos. El registro de la API queda en $TMPDIR/sistemadocs-api.log.

set -euo pipefail
REPO="${SD_REPO:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
cd "$REPO"
[ -d "$HOME/.dotnet" ] && export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"

API_URL="http://localhost:5139"
WEB_URL="http://localhost:5161"
LOG="${TMPDIR:-/tmp}/sistemadocs-api.log"

for puerto in 5139 5161; do
    if lsof -nP -iTCP:"$puerto" -sTCP:LISTEN >/dev/null 2>&1; then
        echo "El puerto $puerto ya está en uso: ¿hay otra copia corriendo? Ciérrala primero." >&2; exit 1
    fi
done

echo "==> Compilando..."
dotnet build SistemaDocumentos.slnx -v quiet -nologo

echo "==> Arrancando la API (registro: $LOG)"
dotnet run --no-build --project backend/SistemaDocumentos.Api --launch-profile http >"$LOG" 2>&1 &
API_PID=$!
trap 'echo; echo "==> Apagando..."; kill "$API_PID" 2>/dev/null || true; wait "$API_PID" 2>/dev/null || true' EXIT INT TERM

for _ in $(seq 1 90); do
    curl -fs "$API_URL/health/live" >/dev/null 2>&1 && break
    kill -0 "$API_PID" 2>/dev/null || { echo "La API se detuvo. Últimas líneas del registro:" >&2; tail -20 "$LOG" >&2; exit 1; }
    sleep 1
done
curl -fs "$API_URL/health/live" >/dev/null 2>&1 || { echo "La API no respondió en 90 s. Revisa $LOG" >&2; exit 1; }
for _ in $(seq 1 30); do curl -fs "$API_URL/health/ready" >/dev/null 2>&1 && break; sleep 1; done
if curl -fs "$API_URL/health/ready" >/dev/null 2>&1; then
    echo "    API lista ($API_URL)"
else
    echo "    ! La API arrancó pero no está 'ready' (¿base de datos o Chromium?). Revisa $LOG"
fi

echo "==> Arrancando la web: $WEB_URL  (Ctrl + C para apagar todo)"
( for _ in $(seq 1 60); do curl -fs -o /dev/null "$WEB_URL" && { command -v open >/dev/null && open "$WEB_URL"; break; }; sleep 1; done ) &
dotnet run --no-build --project web/SistemaDocumentos.Web --launch-profile http
