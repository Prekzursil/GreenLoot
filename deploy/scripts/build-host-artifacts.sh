#!/usr/bin/env bash
# Builds the Angular client and the .NET API on the HOST instead of inside the
# build containers (for constrained networks), and lays the results out as
# BuildKit build-context folders that replace the in-container stages:
#
#   bash deploy/scripts/build-host-artifacts.sh
#   docker build -f deploy/Dockerfile \
#     --build-context client-build=deploy/.build/client-ctx \
#     --build-context api-publish=deploy/.build/api-ctx .
#
# Works from fresh copies, so the source tree keeps no build output. A previous
# run is moved to deploy/.build/trash/ (never deleted) before rebuilding.
set -Eeuo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"          # repository root
OUT="$REPO/deploy/.build"

retire() {  # $1 = dir: move an earlier run out of the way
    [ -d "$1" ] || return 0
    mkdir -p "$OUT/trash"
    mv "$1" "$OUT/trash/$(basename "$1")-$(date +%Y%m%d-%H%M%S)"
}

mkdir -p "$OUT"
retire "$OUT/client-ctx"
retire "$OUT/server"
retire "$OUT/api-ctx"

echo "=== [1/2] Angular client (npm ci + production build) ==="
mkdir -p "$OUT/client-ctx/src"
( cd "$REPO/client" && tar --exclude=node_modules --exclude=dist --exclude=.angular -cf - . ) \
    | ( cd "$OUT/client-ctx/src" && tar -xf - )
( cd "$OUT/client-ctx/src" && npm ci --no-audit --no-fund && npm run build -- --configuration production )
INDEX="$(find "$OUT/client-ctx/src/dist" -name index.html -print -quit)"
[ -n "$INDEX" ] || { echo "Angular build produced no index.html" >&2; exit 1; }
echo "client output: $(dirname "$INDEX")"

echo "=== [2/2] .NET API (dotnet publish, framework-dependent) ==="
mkdir -p "$OUT/server" "$OUT/api-ctx/out"
( cd "$REPO/server" && tar --exclude=bin --exclude=obj -cf - . ) | ( cd "$OUT/server" && tar -xf - )
dotnet publish "$OUT/server/GreenLoot.Api/GreenLoot.Api.csproj" \
    -c Release -o "$OUT/api-ctx/out" -p:UseAppHost=false
# Development settings (the local connection string) never ship in an image: the Dockerfile's
# own publish stage removes the same file.
rm -f "$OUT/api-ctx/out/appsettings.Development.json"
test -f "$OUT/api-ctx/out/GreenLoot.Api.dll" || { echo "publish produced no GreenLoot.Api.dll" >&2; exit 1; }
echo "api output: $OUT/api-ctx/out ($(find "$OUT/api-ctx/out" -type f | wc -l) files)"

echo "SUCCESS:host-artifacts"
