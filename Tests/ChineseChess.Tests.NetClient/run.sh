#!/usr/bin/env bash
# End-to-end checks of the Chinese-Chess-v3 client network layer (Net-Client + Network) against a
# real Chinese-Chess-v3-Server: builds the server, runs it on a copy of the tracked test database
# (server/db/chess.db is never touched) with a fresh dev certificate on 127.0.0.1:18180 (its own
# port), starts the rules host built from rules/, runs the headless C# checks (Program.cs) with
# the client's endpoint overrides pointing at it, then stops it. No GUI. Needs Go, dotnet, openssl.
# Set E2E_VERBOSE=1 to print every received event (and the server log).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../../.." && pwd)/Chinese-Chess-v3-Server"
PORT=18180
WORK="$(mktemp -d)"
PID=""
trap 'if [[ -n "$PID" ]]; then kill "$PID" 2>/dev/null || true; fi; rm -rf "$WORK"' EXIT

cp "$REPO/server/db/chess.db" "$WORK/e2e.db"
"$HERE/../../../ai-agent-taki/custom_tools/chinese-chess-server-dev-cert/make-dev-cert.sh" "$WORK/cert" > /dev/null
(cd "$REPO" && go build -o "$WORK/chess-server" .)
dotnet build "$REPO/rules/RulesHost/ChineseChess.RulesHost.csproj" -c Release -o "$WORK/rules" > /dev/null
dotnet build "$HERE/ChineseChess.Tests.NetClient.csproj" > /dev/null
# exec: $! is then the server itself, so the trap stops it.
(cd "$WORK" && exec env JWT_SECRET=e2e-secret CHESS_TLS_CERT="$WORK/cert/cert.pem" CHESS_TLS_KEY="$WORK/cert/key.pem" CHESS_DB_PATH="$WORK/e2e.db" CHESS_LISTEN_ADDR=127.0.0.1:$PORT CHESS_RULES_PATH="$WORK/rules/ChineseChess.RulesHost.dll" ./chess-server > server.log 2>&1) &
PID=$!
sleep 3

# The client finds the server only through its endpoint overrides; the macOS TLS switch must come
# from the tool's runtimeconfig.json, never from the environment.
unset DOTNET_SYSTEM_NET_SECURITY_USENETWORKFRAMEWORK
export CHESS_SERVER_HOST=127.0.0.1
export CHESS_SERVER_PORT=$PORT
CHESS_SERVER_CERT_SHA256="$(openssl x509 -in "$WORK/cert/cert.pem" -noout -fingerprint -sha256 | cut -d= -f2)"
export CHESS_SERVER_CERT_SHA256

status=0
dotnet test "$HERE/ChineseChess.Tests.NetClient.csproj" --no-build "$@" || status=$?
if [[ "$status" != 0 || "${E2E_VERBOSE:-}" == 1 ]]; then
  echo "--- server log"
  sed 's/\x1b\[[0-9;]*m//g' "$WORK/server.log"
fi
exit "$status"
