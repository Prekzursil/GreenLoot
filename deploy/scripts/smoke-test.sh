#!/usr/bin/env bash
# Black-box smoke + runtime security checks for a GreenLoot front end (the
# all-in-one image, the compose stack, or a public URL).
#
#   smoke-test.sh <base-url> [wait-seconds] [container-name]
#
#   base-url        e.g. http://127.0.0.1:18080 or https://<host>
#   wait-seconds    how long to wait for the app to come up (default 420)
#   container-name  optional: adds in-container checks through `docker exec`, and
#                   lets the script read the demo password from the container
#
# Environment:
#   DEMO_PASSWORD       password of the seeded demo accounts. There is no default:
#                       give it, or give the container name and the script reads it
#                       from greenloot-secrets.env inside the container
#   NO_DOCKER=1         skip the in-container checks
#   LEGACY_DEV_JWT_KEY  the JWT key that upstream commit 9965a5c shipped in
#                       appsettings.Development.json (read from the git history
#                       when unset and this repository is available)
#
# Prints one PASS / FAIL / INFO line per check. Exit 1 when any PASS/FAIL check
# fails. Uses only the documented demo accounts; it never prints a token,
# password or key.
#
# Runs on Linux and from Git Bash on Windows, so it uses no temporary file and no
# long command-line argument: secrets (the demo password, the tokens, the signing
# keys) travel through pipes and through the standard input only, where no other
# process of the host can read them. A program given to the interpreter as an
# argument uses double quotes only: with single quotes inside, such a program did
# not compile with Python 3.14 for Windows, although it arrived intact.
# Needs curl and Python 3 (python or python3) on the host.
set -uo pipefail

BASE="${1:?usage: smoke-test.sh <base-url> [wait-seconds] [container-name]}"
WAIT="${2:-420}"
CT="${3:-}"
DEMO_PASSWORD="${DEMO_PASSWORD:-}"
# SHA-256 fingerprint of the password that the upstream README published until 2026-12-16 (SEC-02).
# The value itself is not written here. The configured demo password must not have this fingerprint:
# the application refuses it when the demo accounts are created, so an instance that uses it has
# not been created by this image.
UPSTREAM_DEMO_PASSWORD_SHA256='7dbb7f051b44d7d54584a7bc6c32f00da5a3b5e6973485b9fb176fe56346b3e3'
# Python 3 is called python on Windows and python3 on most Linux distributions.
PYTHON="$(command -v python || command -v python3)" || { printf 'FAILED:smoke Python 3 is needed on this host (python or python3)\n'; exit 2; }
sha256_stdin() { "$PYTHON" -I -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest())'; }
VOL="voluntar@greenloot.test"; COORD="coordonator@greenloot.test"; ADMIN="admin@greenloot.test"
PASS=0; FAIL=0
ok()   { PASS=$((PASS + 1)); printf 'PASS  %s\n' "$1"; }
bad()  { FAIL=$((FAIL + 1)); printf 'FAIL  %s\n' "$1"; }
info() { printf 'INFO  %s\n' "$1"; }
IN_CONTAINER=0; [ -n "$CT" ] && [ -z "${NO_DOCKER:-}" ] && IN_CONTAINER=1

j() {  # $1 = what to read from the JSON answer that arrives on standard input: len | token | title | adminid | aid
    "$PYTHON" -I -c '
import sys, json
d = json.load(sys.stdin)
ce = sys.argv[1]
if ce == "len": print(len(d))
elif ce == "token": print(d.get("token") or d.get("Token") or "")
elif ce == "title": print(str(d.get("title") or d.get("detail") or "no token in the answer")[:80])
elif ce == "adminid": print((d.get("utilizator") or {}).get("id") or "00000000-0000-0000-0000-000000000000")
elif ce == "aid": print(next((a.get("id") or a.get("Id") for a in d if (a.get("status") or a.get("Status")) == "DESFASURATA"), ""))
' "$1" 2>/dev/null
}
# code: the status code of a GET. When a request gets no answer in time (curl's exit status 28:
# its 30-second limit was reached; 52 or 56: the connection closed before the answer), the request
# is sent once more, with a longer limit. On a loaded machine that happened once to the first call
# of a cold endpoint, between checks that passed. A refused connection (the service is not
# listening yet) is not sent again, and an answer is never asked for twice. The readiness loop asks
# `code_once`: while the service starts, a closed connection is what it expects, and the loop asks
# again by itself (a starting container answered five pairs of "sent once more" otherwise).
code_once() { curl -s -m 30 -o /dev/null -w '%{http_code}' "$@"; }
code() {
    local c rc
    c="$(code_once "$@")"; rc=$?
    case "$rc" in 28 | 52 | 56) ;; *) printf '%s' "$c"; return 0 ;; esac
    printf 'INFO  no answer in time from %s (curl exit status %s): sent once more\n' "$*" "$rc" >&2
    c="$(curl -s -m 90 -o /dev/null -w '%{http_code}' "$@")"; rc=$?
    [ "$c" != "000" ] || printf 'INFO  still no answer from %s (curl exit status %s)\n' "$*" "$rc" >&2
    printf '%s' "$c"
}

# ---------------------------------------------------------------- readiness
deadline=$((SECONDS + WAIT))
until [ "$(code_once "$BASE/api/regiuni")" = "200" ]; do
    [ "$SECONDS" -lt "$deadline" ] || { printf 'FAILED:smoke app not ready after %ss (%s)\n' "$WAIT" "$(code_once "$BASE/api/regiuni")"; exit 1; }
    sleep 5
done
ok "app ready at $BASE after ~$((SECONDS - (deadline - WAIT)))s wait"

c="$(code "$BASE/api/health")"; [ "$c" = "200" ] && ok "GET /api/health -> 200" || bad "GET /api/health -> $c"
c="$(code "$BASE/api/health?complet=true")"; [ "$c" = "200" ] && ok "GET /api/health?complet=true -> 200 (database answers)" || bad "GET /api/health?complet=true -> $c"

# ---------------------------------------------------------------- static front + headers
REG="$(curl -s -m 30 "$BASE/api/regiuni")"
[ "$(j len <<< "$REG")" -ge 4 ] 2>/dev/null && ok "GET /api/regiuni returns $(j len <<< "$REG") regions" || bad "GET /api/regiuni did not return the 4 regions"

for path in / /harta /inregistrare /a/orice /coordonator /containerul-meu /autentificare; do
    c="$(code "$BASE$path")"; [ "$c" = "200" ] && ok "SPA route $path -> 200" || bad "SPA route $path -> $c"
done
c="$(code "$BASE/harta/regiuni.geojson")"; [ "$c" = "200" ] && ok "static asset /harta/regiuni.geojson -> 200" || bad "static asset /harta/regiuni.geojson -> $c"
for path in /scalar/v1 /openapi/v1.json /swagger; do
    c="$(code "$BASE$path")"; [ "$c" = "404" ] && ok "API docs $path -> 404 (blocked)" || bad "API docs $path -> $c"
done

H="$(curl -s -m 30 -D - -o /dev/null "$BASE/")"
for h in "content-security-policy:" "x-content-type-options: nosniff" "x-frame-options: DENY" "referrer-policy:" "strict-transport-security:"; do
    printf '%s' "$H" | tr -d '\r' | grep -qi -F "$h" && ok "response header: $h" || bad "missing response header: $h"
done
printf '%s' "$H" | tr -d '\r' | grep -qi '^server: *nginx/[0-9]' && bad "server version disclosed in Server header" || ok "Server header hides the version"

# The policy has script-src 'self': an inline script or style in the page would be blocked by the
# browser and, with Angular's critical-CSS inlining, the stylesheet would never activate.
INDEX="$(curl -s -m 30 "$BASE/")"
INDEX_BYTES="$(printf '%s' "$INDEX" | wc -c)"
INLINE="$(printf '%s' "$INDEX" | grep -o -i '<script[^>]*>' | grep -v -c -i 'src=')"
STYLES="$(printf '%s' "$INDEX" | grep -c -i '<style')"
[ "$INDEX_BYTES" -gt 200 ] && [ "$INLINE" = "0" ] && [ "$STYLES" = "0" ] && ok "index.html has no inline script or style ($INDEX_BYTES bytes)" \
    || bad "index.html: $INDEX_BYTES bytes, $INLINE inline script tag(s), $STYLES style tag(s) (an empty page, an inline script or an inline style fails)"
printf '%s' "$INDEX" | grep -q -i 'fonts.googleapis\|fonts.gstatic' && bad "index.html references Google Fonts" || ok "index.html references no third-party font host"

# A body over the limit is refused before it reaches the application. The body is longer than a
# command-line argument may be on any system, so the interpreter sends it.
c="$("$PYTHON" -I - "$BASE" <<'PY'
import sys, urllib.request, urllib.error
req = urllib.request.Request(sys.argv[1] + "/api/actiuni", data=b'{"titlu":"' + b"a" * 1200000 + b'"}',
                             headers={"Content-Type": "application/json"}, method="POST")
try:
    with urllib.request.urlopen(req, timeout=60) as r:
        r.read(); print(r.status)
except urllib.error.HTTPError as e:
    print(e.code)
except Exception:
    print(0)
PY
)"
[ "$c" = "413" ] && ok "request body over the limit -> 413" || bad "request body over the limit -> $c"

# ---------------------------------------------------------------- auth
if [ -z "$DEMO_PASSWORD" ] && [ "$IN_CONTAINER" = "1" ]; then
    DEMO_PASSWORD="$(MSYS_NO_PATHCONV=1 timeout 60 docker exec "$CT" sh -c '. /var/lib/mysql/greenloot-secrets.env && printf %s "$Demo__Parola"' 2> /dev/null || true)"
    [ -n "$DEMO_PASSWORD" ] && info "demo password read from greenloot-secrets.env inside the container"
fi
[ -n "$DEMO_PASSWORD" ] || { printf 'FAILED:smoke DEMO_PASSWORD is not set (or pass a container name so it is read from greenloot-secrets.env)\n'; exit 2; }

login() {  # $1 = e-mail, $2 = password; the body, with the password in it, goes from the interpreter to curl through a pipe
    { printf '%s' "$2" | "$PYTHON" -I -c 'import json,sys; print(json.dumps({"email":sys.argv[1],"parola":sys.stdin.buffer.read().decode("utf-8")}))' "$1"; } \
        | curl -s -m 30 -X POST "$BASE/api/auth/autentificare" -H 'Content-Type: application/json' --data-binary @-
}
TV="$(login "$VOL" "$DEMO_PASSWORD")"
TC="$(login "$COORD" "$DEMO_PASSWORD")"
TA="$(login "$ADMIN" "$DEMO_PASSWORD")"
ktv="$(j token <<< "$TV")"; ktc="$(j token <<< "$TC")"; kta="$(j token <<< "$TA")"
[ -n "$ktv" ] && [ "$ktv" != "None" ] && ok "demo volunteer login works (token length ${#ktv})" || bad "demo volunteer login failed: $(j title <<< "$TV")"
[ -n "$ktc" ] && [ "$ktc" != "None" ] && ok "demo coordinator login works" || bad "demo coordinator login failed: $(j title <<< "$TC")"
[ -n "$kta" ] && [ "$kta" != "None" ] && ok "demo admin login works with the given demo password" || bad "demo admin login failed: $(j title <<< "$TA")"
# with_token: $1 = token, the rest are curl's arguments. The authorization header reaches curl on the
# standard input (-H @-), so the token is on no command line; a request made this way carries its
# body as an argument, never on the standard input.
with_token() { printf 'Authorization: Bearer %s\n' "$1" | curl -s -m 30 -H @- "${@:2}"; }
# code_auth: the status code of a GET made with the token ($1), read as `code` reads it. A request
# that gets no answer at all (000) is sent once more, as `code` sends one that got no answer in time.
code_auth() {
    local c
    c="$(with_token "$1" -o /dev/null -w '%{http_code}' "$2")"
    [ "$c" != "000" ] && { printf '%s' "$c"; return 0; }
    printf 'INFO  no answer from %s: sent once more\n' "$2" >&2
    with_token "$1" -o /dev/null -w '%{http_code}' "$2"
}

FP="$(printf '%s' "$DEMO_PASSWORD" | sha256_stdin)"
if [ -z "$FP" ]; then
    bad "the fingerprint of the demo password could not be computed (SEC-02 not checked)"
elif [ "$FP" != "$UPSTREAM_DEMO_PASSWORD_SHA256" ]; then
    ok "the demo password is not the one the upstream README published (SEC-02)"
else
    bad "DEMO_PASSWORD is the password the upstream README published (SEC-02): every account opened with it is known to everybody"
fi

c="$(code_auth "$ktv" "$BASE/api/eu/progres")"; [ "$c" = "200" ] && ok "GET /api/eu/progres (volunteer) -> 200" || bad "GET /api/eu/progres (volunteer) -> $c"
c="$(code_auth "$ktv" "$BASE/api/clasamente/regiuni")"; [ "$c" = "200" ] && ok "GET /api/clasamente/regiuni -> 200" || bad "GET /api/clasamente/regiuni -> $c"
c="$(code_auth "$ktv" "$BASE/api/clasamente/liga")"; [ "$c" = "200" ] && ok "GET /api/clasamente/liga -> 200" || bad "GET /api/clasamente/liga -> $c"
c="$(code_auth "$ktv" "$BASE/api/eu/istoric")"; [ "$c" = "200" ] && ok "GET /api/eu/istoric (volunteer) -> 200" || bad "GET /api/eu/istoric (volunteer) -> $c"
c="$(code "$BASE/api/eu/istoric")"; [ "$c" = "401" ] && ok "personal data without token -> 401" || bad "personal data without token -> $c"

c="$(code "$BASE/api/admin/cereri-coordonator")"; [ "$c" = "401" ] && ok "admin endpoint without token -> 401" || bad "admin endpoint without token -> $c"
c="$(code_auth "$ktv" "$BASE/api/admin/cereri-coordonator")"; [ "$c" = "403" ] && ok "admin endpoint as volunteer -> 403" || bad "admin endpoint as volunteer -> $c"

# Token forged with the JWT key that upstream shipped in appsettings.Development.json
# (it stays public in the git history): the instance must reject it. The token carries exactly
# the claims the application issues for the administrator (sub, email, role), so that the
# signature is the only reason to refuse it; when the instance's own key can be read, the same
# claims signed with it must be accepted (the positive control).
mkjwt() {  # $1 = sub, $2 = email, $3 = role; the key arrives on standard input, the token goes to standard output
    "$PYTHON" -I -c '
import sys, hmac, hashlib, base64, json, time
key = sys.stdin.read()
if not key:
    sys.exit(0)
def b64(x): return base64.urlsafe_b64encode(x).rstrip(b"=").decode()
hdr = b64(json.dumps({"alg": "HS256", "typ": "JWT"}, separators=(",", ":")).encode())
now = int(time.time())
pl = b64(json.dumps({"sub": sys.argv[1], "email": sys.argv[2], "role": sys.argv[3],
                     "iss": "GreenLoot", "aud": "GreenLoot", "iat": now, "nbf": now, "exp": now + 3600},
                    separators=(",", ":")).encode())
sig = b64(hmac.new(key.encode(), f"{hdr}.{pl}".encode(), hashlib.sha256).digest())
print(f"{hdr}.{pl}.{sig}")
' "$1" "$2" "$3"
}
DEVKEY="${LEGACY_DEV_JWT_KEY:-$(git show 9965a5c:server/GreenLoot.Api/appsettings.Development.json 2> /dev/null | sed -n 's/.*"Cheie": *"\([^"]*\)".*/\1/p' | head -1)}"
INSTKEY=""
[ "$IN_CONTAINER" = "1" ] && INSTKEY="$(MSYS_NO_PATHCONV=1 timeout 60 docker exec "$CT" sh -c '. /var/lib/mysql/greenloot-secrets.env && printf %s "$Jwt__Cheie"' 2> /dev/null || true)"
ADMIN_ID="$(j adminid <<< "$TA")"
FORGED="$(printf '%s' "$DEVKEY" | mkjwt "$ADMIN_ID" "$ADMIN" ADMIN)"
OWN="$(printf '%s' "$INSTKEY" | mkjwt "$ADMIN_ID" "$ADMIN" ADMIN)"
if [ -z "$DEVKEY" ]; then
    info "forged-token check skipped (LEGACY_DEV_JWT_KEY unset, upstream history not available)"
else
    # the refusal says something only for a well-formed token that carries the administrator's id
    if [ "$(printf '%s' "$FORGED" | grep -c -E '^[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+$')" = "1" ] \
            && [ -n "$ADMIN_ID" ] && [ "$ADMIN_ID" != "00000000-0000-0000-0000-000000000000" ]; then
        c="$(code_auth "$FORGED" "$BASE/api/admin/cereri-coordonator")"
        [ "$c" = "401" ] && ok "token forged with the public dev JWT key -> $c (this instance uses its own key)" || bad "token forged with the public dev JWT key -> $c (SEC-01 exploitable here)"
    else
        bad "the forged-token check could not be built (no administrator id, or no token from the key): the refusal was not tested"
    fi
fi
if [ -n "$OWN" ]; then
    c="$(code_auth "$OWN" "$BASE/api/admin/cereri-coordonator")"
    [ "$c" = "200" ] && ok "positive control: the same claims signed with the instance's key -> 200" || bad "positive control failed: a token signed with the instance's own key -> $c"
else
    info "positive control skipped (the instance's key could not be read; no container name or NO_DOCKER=1)"
fi

# Wrong password: the application's message, no stack trace.
R="$(curl -s -m 30 -w '\n%{http_code}' -X POST "$BASE/api/auth/autentificare" -H 'Content-Type: application/json' -d "{\"email\":\"$VOL\",\"parola\":\"gresita\"}")"
HC="$(printf '%s' "$R" | tail -1)"; BODY="$(printf '%s' "$R" | sed '$d')"
[ "$HC" = "401" ] || [ "$HC" = "400" ] && ok "wrong password -> $HC" || bad "wrong password -> $HC (expected 401 or 400)"
printf '%s' "$BODY" | grep -qi -E "GreenLoot\.|Exception|   at " && bad "wrong password leaks exception details" || ok "wrong password -> generic error ($(printf '%s' "$BODY" | cut -c1-80))"

# Null list in the body (CR-1.4): a 400 from the model, never a 500.
if [ -n "$ktc" ] && [ "$ktc" != "None" ]; then
    PANEL="$(with_token "$ktc" "$BASE/api/coordonator/actiuni")"
    AID="$(j aid <<< "$PANEL")"
    if [ -n "$AID" ]; then
        R="$(with_token "$ktc" -w '\n%{http_code}' -X POST "$BASE/api/actiuni/$AID/validare" -H 'Content-Type: application/json' -d '{"decizii":null}')"
        hc="$(printf '%s' "$R" | tail -1)"
        [ "$hc" = "400" ] && ok "null list in a validation request -> 400" || bad "null list in a validation request -> $hc (expected 400)"
        printf '%s' "$R" | grep -qi -E "   at |Exception:" && bad "null list body -> stack trace in the answer" || true
    else
        info "no DESFASURATA action for the demo coordinator; null-list check skipped"
    fi
fi

# Pagination bounds (SEC-19): outside 1..100000 the answer is 400.
for qs in "pagina=0" "pagina=2147483647" "dimensiunePagina=0" "dimensiunePagina=101"; do
    c="$(code "$BASE/api/actiuni?$qs")"; [ "$c" = "400" ] && ok "GET /api/actiuni?$qs -> 400" || bad "GET /api/actiuni?$qs -> $c (expected 400)"
done

# ---------------------------------------------------------------- in-container checks
if [ "$IN_CONTAINER" = "1" ]; then
    # Every command writes its result in its output. Its exit status inside the container says
    # nothing about the check: a `for` loop ends with the status of its last test, so the status
    # depended on which process had the last PID, and a failed check was reported as a failed
    # round trip (found by the review). Only a failed round trip counts here: the statuses 124 and
    # (R-53) The script that runs in the container is quoted so that the host expands nothing in
    # it: in a double-quoted one the host read `$?` and `$stare` itself, so under `set -u` every
    # first attempt died with "unbound variable" and the second ran with constants in place of
    # the status logic.
    # above are the ones of timeout and of docker itself. The captured output is not repeated in
    # the failure line: one of the commands prints a command line that may carry a password.
    ex() {  # $1 = command -> its output, or a line that starts with EXEC-FAILED
        local out stare i
        for i in 1 2; do
            out="$(MSYS_NO_PATHCONV=1 timeout 120 docker exec "$CT" bash -c '{
'"$1"'
}; stare=$?; [ "$stare" -lt 124 ] && exit 0; exit "$stare"' 2>&1)" && { printf '%s' "$out"; return 0; }
            stare=$?
            sleep 3
        done
        printf 'EXEC-FAILED after two attempts (docker exec exit status %s)' "$stare"
    }
    U="$(ex 'for p in /proc/[0-9]*; do n=$(cat $p/comm 2>/dev/null); case "$n" in mysqld|dotnet|nginx) printf "%s=%s " "$n" "$(awk "/^Uid:/{print \$2}" $p/status)";; esac; done')"
    case "$U" in
        EXEC-FAILED*) bad "$U" ;;
        *) printf '%s' "$U" | grep -q "mysqld=999" && printf '%s' "$U" | grep -q "dotnet=1654" && printf '%s' "$U" | grep -q "nginx=1654" \
            && ok "processes run unprivileged ($U)" || bad "unexpected process identities ($U)" ;;
    esac
    L="$(ex 'cat /proc/net/tcp /proc/net/tcp6 2>/dev/null | awk "NR>1 && \$4==\"0A\" {print \$2}" | sort -u | tr "\n" " "')"
    case "$L" in
        EXEC-FAILED*) bad "$L" ;;
        *)
            printf '%s' "$L" | grep -q -i -E "00000000:1F90|\[::\]:1F90|00000000000000000000000000000000:1F90" && ok "nginx listens on :8080 ($L)" || bad "nginx not listening on 8080 ($L)"
            printf '%s' "$L" | grep -q -i "0100007F:1388" && ok "API bound to 127.0.0.1:5000 (loopback only)" || bad "API not bound to loopback ($L)"
            ;;
    esac
    E="$(ex 'for p in /proc/[0-9]*; do [ "$(cat $p/comm 2>/dev/null)" = dotnet ] && gosu app cat $p/environ | tr "\0" "\n" | grep ^ASPNETCORE_ENVIRONMENT=; done | sort -u | tr "\n" " "')"
    case "$E" in EXEC-FAILED*) bad "$E" ;; *) [ "$E" = "ASPNETCORE_ENVIRONMENT=Production " ] && ok "serving API environment: Production" || info "serving API environment: ${E:-unknown}" ;; esac
    S="$(ex 'for p in /proc/[0-9]*; do [ "$(cat $p/comm 2>/dev/null)" = dotnet ] && gosu app cat $p/environ | tr "\0" "\n" | grep -c ^Demo__Parola=; done | sort -u | tr "\n" " "')"
    case "$S" in EXEC-FAILED*) bad "$S" ;; *) [ "$S" = "0 " ] && ok "the serving API process does not carry the demo password" || bad "the serving API process carries the demo password in its environment" ;; esac
    D="$(ex 'curl -s -o /dev/null -w %{http_code} http://127.0.0.1:5000/scalar/v1')"
    case "$D" in EXEC-FAILED*) bad "$D" ;; *) [ "$D" = "404" ] && ok "API docs absent on the API itself (direct :5000 -> 404)" || bad "API docs reachable directly on :5000 -> $D" ;; esac
    S="$(ex 'stat -c "%a %U:%G" /var/lib/mysql/greenloot-secrets.env 2>&1')"
    case "$S" in EXEC-FAILED*) bad "$S" ;; *) [ "$S" = "600 root:root" ] && ok "credentials file is 600 root:root" || bad "credentials file is $S (expected 600 root:root)" ;; esac
    case "$L" in
        EXEC-FAILED*) ;;
        *) printf '%s' "$L" | grep -q -i "0100007F:0CEA" && ! printf '%s' "$L" | grep -q -i -E "00000000:0CEA|\[::\]:0CEA|00000000000000000000000000000000:0CEA" \
            && ok "MySQL listens on 127.0.0.1:3306 only" || bad "MySQL does not listen on the loopback address alone ($L)"
            # 33060 (0x8124): MySQL's X protocol, which nothing uses here; its listener has an address setting
            # of its own and stays open on every interface when only --bind-address is given
            ! printf '%s' "$L" | grep -q -i ":8124 " && ok "MySQL X protocol not started (no listener on 33060)" || bad "something listens on 33060, the port of MySQL's X protocol ($L)" ;;
    esac
    S="$(ex 'test ! -e /app/appsettings.Development.json && echo absent')"
    case "$S" in EXEC-FAILED*) bad "$S" ;; *) [ "$S" = "absent" ] && ok "no appsettings.Development.json in the image" || bad "appsettings.Development.json is present in /app" ;; esac
    C="$(ex 'for p in /proc/[0-9]*; do [ "$(cat $p/comm 2>/dev/null)" = mysqld ] && tr "\0" "\n" < $p/cmdline; done')"
    case "$C" in
        EXEC-FAILED*) bad "$C" ;;
        *)
            printf '%s' "$C" | grep -q -x -- "--bind-address=127.0.0.1" \
                && ok "mysqld started with --bind-address=127.0.0.1" || bad "mysqld was not started with the loopback bind address"
            ! printf '%s' "$C" | grep -q -i "password" && ok "no password on the mysqld command line" || bad "the mysqld command line carries a password"
            ;;
    esac
    G="$(ex 'cat /etc/nginx/conf.d/greenloot-trusted-proxies.inc 2>&1')"
    case "$G" in
        EXEC-FAILED*) bad "$G" ;;
        *) G="$(printf '%s' "$G" | tr '\n' ' ')"
           [ "$G" = "0.0.0.0/32 1; " ] && ok "the login throttle trusts no front proxy unless one is configured" \
            || info "trusted front proxies of the login throttle: ${G%"${G##*[! ]}"}" ;;
    esac
fi

# ---------------------------------------------------------------- login throttle (last: the address is limited for a minute)
# An address without an account is used, so that no demo account is locked by this check.
# One interpreter for all the requests: a shell loop would spawn a process per request.
# The path with a trailing slash goes first and on its own (R-14): the throttle has to count it
# before the other path has used up the allowance.
read -r c429s c429 c40x <<< "$("$PYTHON" -I - "$BASE" <<'PY'
import sys, json, urllib.request, urllib.error, collections
base, c = sys.argv[1], collections.Counter()
def trimite(cale):
    body = json.dumps({"email": "smoke-nobody@greenloot.test", "parola": "gresita"}).encode()
    req = urllib.request.Request(base + cale, data=body, headers={'Content-Type': 'application/json'}, method='POST')
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            return r.status
    except urllib.error.HTTPError as e:
        return e.code
    except Exception:
        return 0
for _ in range(35):
    c['slash', trimite('/api/auth/autentificare/')] += 1
for _ in range(25):
    c['plain', trimite('/api/auth/autentificare')] += 1
print(c['slash', 429], c['plain', 429], c['slash', 400] + c['slash', 401] + c['plain', 400] + c['plain', 401])
PY
)"
[ "$c429s" -gt 0 ] && ok "login throttle on the path with a trailing slash: $c429s/35 rapid bad logins answered 429" || bad "login throttle: no 429 in 35 rapid bad logins on the path with a trailing slash (R-14)"
[ "$c429" -gt 0 ] && ok "login throttle: $c429/25 rapid bad logins answered 429" || bad "login throttle: no 429 in 25 rapid bad logins ($c40x credential errors)"

printf '\nSUMMARY pass=%d fail=%d\n' "$PASS" "$FAIL"
[ "$FAIL" -eq 0 ] && printf 'SUCCESS:smoke %s\n' "$BASE" || printf 'FAILED:smoke %s (%d checks failed)\n' "$BASE" "$FAIL"
[ "$FAIL" -eq 0 ]
