#!/usr/bin/env bash
# End-to-end protocol check of Chinese-Chess-v3-Server: builds the server, runs it on a copy of the
# tracked test database (server/db/chess.db is never touched) on 127.0.0.1:18080, runs e2e.py
# (login, failure replies, chat relay with the server-side sender id, unsupported packets, server
# heartbeat, custom rooms, a game, the clocks incl. a 2 s step time-up, disconnects (seat kept, away, 15 s Disconnect, 1 s silence detection), a client that does not read (closed, others unaffected), a second login from the same IP replacing the first, resuming a game after a reconnect, remembered logins (login token, rotation, logout), the 5 s waiting-room seat grace, TLS 1.3 only; the server also starts the rules host built from rules/), then stops it. Needs Go,
# dotnet and python3.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../../.." && pwd)/Chinese-Chess-v3-Server"
WORK="$(mktemp -d)"
trap 'kill "$PID" 2>/dev/null || true; rm -rf "$WORK"' EXIT

cp "$REPO/server/db/chess.db" "$WORK/e2e.db"
"$HERE/../../../ai-agent-taki/custom_tools/chinese-chess-server-dev-cert/make-dev-cert.sh" "$WORK/cert" > /dev/null
export E2E_CERT="$WORK/cert/cert.pem"
export E2E_DB="$WORK/e2e.db"
(cd "$REPO" && go build -o "$WORK/chess-server" .)
dotnet build "$REPO/rules/RulesHost/ChineseChess.RulesHost.csproj" -c Release -o "$WORK/rules" > /dev/null
# exec: $! is then the server itself, so the trap stops it.
(cd "$WORK" && exec env JWT_SECRET=e2e-secret CHESS_TLS_CERT="$WORK/cert/cert.pem" CHESS_TLS_KEY="$WORK/cert/key.pem" CHESS_DB_PATH="$WORK/e2e.db" CHESS_LISTEN_ADDR=127.0.0.1:18080 CHESS_RULES_PATH="$WORK/rules/ChineseChess.RulesHost.dll" ./chess-server > server.log 2>&1) &
PID=$!
sleep 3
# The server log is shown even when the test script fails.
status=0
python3 "$HERE/e2e.py" || status=$?
echo "--- server log"
sed 's/\x1b\[[0-9;]*m//g' "$WORK/server.log"
exit "$status"
