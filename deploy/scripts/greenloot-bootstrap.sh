#!/usr/bin/env bash
# One-off bootstrap of the multi-service topology (deploy/compose.yml, service
# `bootstrap`): the API is started once in the Development environment, which is
# the only one in which the application applies the migrations and creates the
# demo data, and is stopped again as soon as it answers the complete health
# check. The `api` service then serves in Production with both switched off.
set -euo pipefail

PORT="${ASPNETCORE_HTTP_PORTS:-8080}"
HEALTH="http://127.0.0.1:${PORT}/api/health?complet=true"
DEADLINE=$((SECONDS + ${BOOTSTRAP_TIMEOUT:-600}))

log() { printf '[bootstrap] %s\n' "$*"; }
dotnet /app/GreenLoot.Api.dll &
PID=$!
trap 'kill -TERM "$PID" 2> /dev/null || true' EXIT

until curl -fsS -o /dev/null --max-time 5 "$HEALTH" 2> /dev/null; do
    if ! kill -0 "$PID" 2> /dev/null; then
        log "the API exited before it became ready"
        exit 1
    fi
    if [ "$SECONDS" -ge "$DEADLINE" ]; then
        log "the API did not become ready within ${BOOTSTRAP_TIMEOUT:-600} s"
        exit 1
    fi
    sleep 2
done

log "database prepared; stopping the bootstrap API"
kill -TERM "$PID"
wait "$PID" || true
trap - EXIT
log "finished"
