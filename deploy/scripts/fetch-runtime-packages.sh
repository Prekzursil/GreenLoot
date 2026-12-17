#!/usr/bin/env bash
# Downloads the packages that Dockerfile.runtime-base installs, for hosts where
# the build containers have no (or too slow) access to the package repositories:
#
#   bash deploy/scripts/fetch-runtime-packages.sh [dotnet-runtime-version] [nginx-version] [libicu-version]
#
# With no arguments the newest published versions are taken. The result lands in
# deploy/.pkgs/:
#
#   aspnetcore-runtime-linux-x64.tar.gz    + aspnetcore-runtime.sha512
#   nginx-<version>-1.el9.ngx.x86_64.rpm   + nginx_signing.key
#   libicu.el9.x86_64.rpm
#
# The .NET tarball is verified against the SHA-512 published in Microsoft's
# release metadata and libicu against the checksum recorded below. The RPM
# signatures are checked in the image build itself (which has rpm). Files that already match are not downloaded again; a package
# that is replaced is moved aside (never deleted).
set -Eeuo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT="$HERE/../.pkgs"
DOTNET_CHANNEL="${DOTNET_CHANNEL:-10.0}"       # .NET major.minor
NGINX_REPO="https://nginx.org/packages/rhel/9/x86_64/RPMS"
OL9_BASEOS="https://yum.oracle.com/repo/OracleLinux/OL9/baseos/latest/x86_64"
# libicu 67.1-10.el9_6: SHA-256 of the package whose header signature rpm
# verified against "Oracle Linux (release key 1)", key ID 8d8b756f, in the
# mysql:8.4 base image. The image build repeats that signature check.
LIBICU_DEFAULT_VERSION="67.1-10.el9_6"
LIBICU_DEFAULT_SHA256="c72639c03977a17fdf590723d9f5e6d585c5e14805b4271475eb61cbbc53d9c0"

log() { printf '[fetch] %s\n' "$*"; }
die() { log "ERROR: $*"; exit 1; }

fetch() {  # $1 = url, $2 = destination
    curl -fsSL --retry 5 --retry-delay 5 --connect-timeout 30 -o "$2.part" "$1" && mv "$2.part" "$2"
}

hash_of() {  # $1 = algorithm, $2 = file (portable: no sha512sum on macOS)
    python -I - "$1" "$2" <<'PY'
import hashlib, sys
h = hashlib.new(sys.argv[1])
with open(sys.argv[2], "rb") as f:
    for chunk in iter(lambda: f.read(1 << 20), b""):
        h.update(chunk)
print(h.hexdigest())
PY
}

matches() {  # $1 = file, $2 = algorithm, $3 = expected digest
    [ -f "$1" ] && [ "$(hash_of "$2" "$1")" = "$3" ]
}

move_aside() {  # $1 = path inside $OUT
    [ -e "$1" ] || return 0
    local dest="$OUT/../.pkgs-prev/$(date +%Y%m%d-%H%M%S)"
    mkdir -p "$dest"
    mv "$1" "$dest/"
    log "moved an earlier file aside: $dest/$(basename "$1")"
}

mkdir -p "$OUT"
cd "$OUT"

# ------------------------------------------------------------------ .NET runtime
log "resolving the ASP.NET Core runtime for .NET $DOTNET_CHANNEL"
fetch "https://builds.dotnet.microsoft.com/dotnet/release-metadata/${DOTNET_CHANNEL}/releases.json" releases.json
line="$(python -I - releases.json "${1:-}" <<'PY'
import json, sys
d = json.load(open(sys.argv[1], encoding="utf-8"))
want = sys.argv[2] or d["latest-runtime"]
for r in d["releases"]:
    a = r.get("aspnetcore-runtime") or {}
    if a.get("version") != want:
        continue
    name = f"aspnetcore-runtime-{want}-linux-x64.tar.gz"
    for f in a["files"]:
        if f.get("rid") == "linux-x64" and f["url"].endswith("/" + name):
            print(a["version"], f["url"], f["hash"])
            sys.exit(0)
sys.exit(f"no linux-x64 ASP.NET Core runtime {want} in the release metadata")
PY
)"
read -r DOTNET_VERSION DOTNET_URL DOTNET_SHA512 <<< "$line"
TARBALL=aspnetcore-runtime-linux-x64.tar.gz
if matches "$TARBALL" sha512 "$DOTNET_SHA512"; then
    log "ASP.NET Core runtime $DOTNET_VERSION already present and verified"
else
    log "downloading ASP.NET Core runtime $DOTNET_VERSION"
    move_aside "$TARBALL"
    fetch "$DOTNET_URL" "$TARBALL"
fi
matches "$TARBALL" sha512 "$DOTNET_SHA512" || die "SHA-512 mismatch for $TARBALL"
printf '%s\n' "$DOTNET_SHA512" > aspnetcore-runtime.sha512
rm -f releases.json

# ------------------------------------------------------------------ nginx
log "resolving the nginx package"
fetch "$NGINX_REPO/" index.html     # read from a file: the listing is too long for an argument
line="$(python -I - index.html "${2:-}" <<'PY'
import re, sys
page = open(sys.argv[1], encoding="utf-8", errors="replace").read()
names = {tuple(int(x) for x in v.split(".")): v
         for v in re.findall(r'href="nginx-([0-9.]+)-1\.el9\.ngx\.x86_64\.rpm"', page)}
if not names:
    sys.exit("no nginx package listed at the repository URL")
if sys.argv[2]:
    want = tuple(int(x) for x in sys.argv[2].split("."))
    if want not in names:
        sys.exit(f"nginx {sys.argv[2]} is not listed (available: {', '.join(n for _, n in sorted(names.items()))})")
else:
    want = max(names)
print(names[want])
PY
)"
rm -f index.html
NGINX_VERSION="$line"
NGINX_RPM="nginx-${NGINX_VERSION}-1.el9.ngx.x86_64.rpm"
# RPM lead magic (ed ab ee db) tells a package apart from an HTML error page.
is_rpm() { [ "$(head -c 4 "$1" | od -An -tx1 | tr -d ' \n')" = "edabeedb" ]; }
if [ -f "$NGINX_RPM" ] && is_rpm "$NGINX_RPM"; then
    log "nginx $NGINX_VERSION already present"
else
    log "downloading nginx $NGINX_VERSION"
    fetch "$NGINX_REPO/$NGINX_RPM" "$NGINX_RPM"
fi
is_rpm "$NGINX_RPM" || die "$NGINX_RPM is not an RPM package"
for old in nginx-*.rpm; do          # exactly one package may match nginx-*.rpm in the Dockerfile
    [ "$old" = "$NGINX_RPM" ] || move_aside "$old"
done
fetch "https://nginx.org/keys/nginx_signing.key" nginx_signing.key
[ -s nginx_signing.key ] || die "the nginx signing key is empty"

# ------------------------------------------------------------------ libicu
LIBICU_VERSION="${3:-$LIBICU_DEFAULT_VERSION}"
LIBICU_RPM_SOURCE="libicu-${LIBICU_VERSION}.x86_64.rpm"
if [ "$LIBICU_VERSION" = "$LIBICU_DEFAULT_VERSION" ]; then
    LIBICU_SHA256="$LIBICU_DEFAULT_SHA256"
else
    LIBICU_SHA256="${LIBICU_SHA256:-}"    # expected SHA-256, when known
fi
if [ -n "$LIBICU_SHA256" ] && matches libicu.el9.x86_64.rpm sha256 "$LIBICU_SHA256"; then
    log "libicu $LIBICU_VERSION already present and verified"
else
    log "downloading libicu $LIBICU_VERSION"
    move_aside libicu.el9.x86_64.rpm
    fetch "$OL9_BASEOS/getPackage/$LIBICU_RPM_SOURCE" libicu.el9.x86_64.rpm
fi
is_rpm libicu.el9.x86_64.rpm || die "libicu.el9.x86_64.rpm is not an RPM package"
if [ -n "$LIBICU_SHA256" ]; then
    matches libicu.el9.x86_64.rpm sha256 "$LIBICU_SHA256" || die "SHA-256 mismatch for libicu.el9.x86_64.rpm"
fi

# ------------------------------------------------------------------ summary
if command -v gpg > /dev/null 2>&1; then       # information only: the signing key in use
    gpg --show-keys --with-fingerprint nginx_signing.key 2> /dev/null | grep -i -A1 '^pub' | sed 's/^/       /' || true
fi
log "done: ASP.NET Core $DOTNET_VERSION, nginx $NGINX_VERSION, libicu $LIBICU_VERSION"
cat <<'NEXT'

Build the runtime base, then the application image:

  docker build --pull=false --network=none -f deploy/Dockerfile.runtime-base \
      --build-arg DOTNET_SHA512="$(cat deploy/.pkgs/aspnetcore-runtime.sha512)" \
      -t greenloot-base:local deploy/.pkgs
  docker build --pull=false --network=none -f deploy/Dockerfile \
      --build-arg MYSQL_IMAGE=greenloot-base:local \
      --build-arg RUNTIME_BASE=greenloot-base:local -t greenloot .
NEXT
echo "SUCCESS:fetch-runtime-packages"
