#!/usr/bin/env bash
# GreenLoot all-in-one entrypoint: MySQL 8.4 + ASP.NET Core API + nginx in one
# container.
#
# Order: secrets -> MySQL (official entrypoint, initialises an empty datadir) ->
# one bootstrap start of the API in the Development environment (upstream applies
# the EF migrations and the demo data only there) -> the API in Production ->
# nginx on :8080.
#
# GREENLOOT_MODE=hardened   (default) bootstrap in Development, serve in Production
# GREENLOOT_MODE=development            serve in Development as well (API docs exist,
#                                       but are still blocked by nginx)
#
# Demo accounts (created by the bootstrap step): Demo__Seed=false starts without
# them; their password is Demo__Parola when set, otherwise generated at the
# first start and kept with the other secrets in <datadir>/greenloot-secrets.env
# (it is never written to the log).
#
# Any extra argument is passed to mysqld after the ones below, so it overrides
# them (for example --bind-address=0.0.0.0; the default is the loopback address).
set -Eeuo pipefail

MODE="${GREENLOOT_MODE:-hardened}"
DATADIR="${MYSQL_DATADIR:-/var/lib/mysql}"
SECRETS_FILE="$DATADIR/greenloot-secrets.env"
API_DIR="/app"
API_HOST="127.0.0.1"
API_PORT="${API_PORT:-5000}"
PUBLIC_PORT="${PUBLIC_PORT:-8080}"
DOTNET="${DOTNET_BIN:-/usr/bin/dotnet}"
APP_USER="${APP_USER:-app}"
MYSQL_ENTRYPOINT="${MYSQL_ENTRYPOINT:-/usr/local/bin/docker-entrypoint.sh}"

log() { printf '[greenloot] %s\n' "$*" >&2; }
die() { log "ERROR: $*"; exit 1; }

# State of a PID read from /proc (a zombie child still answers to `kill -0`).
is_alive() {
    [ -r "/proc/$1/stat" ] && [ "$(sed 's/.*) //' "/proc/$1/stat" | cut -c1)" != "Z" ]
}

[ "$(id -u)" -eq 0 ] || die "the container must start as root; the entrypoint drops privileges itself"
case "$MODE" in hardened|development) ;; *) die "GREENLOOT_MODE must be hardened or development" ;; esac
[ -x "$DOTNET" ] || DOTNET=/usr/share/dotnet/dotnet
[ -x "$DOTNET" ] || die "dotnet runtime not found"

# The nginx configuration is checked before anything long runs: a TRUSTED_PROXY_CIDRS value that
# is not a CIDR address, or any other refused setting, is reported at once instead of after
# minutes of bootstrap. The trusted proxies are one geo entry each (nginx-trusted-proxies.sh).
# A function on the left of `||` runs without `set -e`: a failed step does not stop it and its
# status is the one of the LAST command. So an invalid list was reported and the start went on
# (found by the image verification). Every step reports its own failure here.
render_nginx() {
    /usr/local/bin/greenloot-trusted-proxies.sh || return 1
    cp /etc/nginx/greenloot.conf.template /run/greenloot/nginx.conf || return 1
    # -e inside /run/greenloot (owned by the application user): /dev/stderr points to root's fd 2
    # and cannot be opened by gosu "$APP_USER", which makes nginx print an alert on every valid start
    local stare=0
    HOME=/var/lib/app gosu "$APP_USER" nginx -t -e /run/greenloot/nginx-test.log -c /run/greenloot/nginx.conf > /dev/null || stare=$?
    rm -f /run/greenloot/nginx-test.log
    return "$stare"
}
render_nginx || die "the nginx configuration was refused (see the lines above)"

# ---------------------------------------------------------------- 1. secrets
# Precedence: a database that already exists keeps the values stored next to it (same datadir
# volume) and ignores the environment; without one, the environment wins; what is still missing
# is generated.
rand() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }

rand_password() {  # D1a- + 16 random characters + ! : upper case, lower case, digit and symbol (the account password policy)
    local alphabet='ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789' byte out=""
    while [ "${#out}" -lt 16 ]; do
        byte="$(od -An -N1 -tu1 /dev/urandom | tr -d ' ')"
        # bytes above the last multiple of the alphabet size are dropped, so every character is equally likely
        if [ "$byte" -lt "$(( ${#alphabet} * 4 ))" ]; then out+="${alphabet:$((byte % ${#alphabet})):1}"; fi
    done
    printf 'D1a-%s!' "$out"
}

: "${MYSQL_DATABASE:=greenloot}"
: "${MYSQL_USER:=greenloot}"

if [ -d "$DATADIR/mysql" ] && [ -f "$SECRETS_FILE" ]; then
    # Existing database: the credentials it was initialised with are the only ones
    # that work, so they win over whatever the environment says now. A value that arrived
    # in the environment and differs is ignored, and it is said so, without the values: a
    # deployment that believes it changed them did not, and must not find out by surprise.
    ENV_MYSQL_ROOT_PASSWORD="${MYSQL_ROOT_PASSWORD:-}"
    ENV_MYSQL_PASSWORD="${MYSQL_PASSWORD:-}"
    ENV_Jwt__Cheie="${Jwt__Cheie:-}"
    set -a
    # shellcheck disable=SC1090
    . "$SECRETS_FILE"
    set +a
    for variabila in MYSQL_ROOT_PASSWORD MYSQL_PASSWORD Jwt__Cheie; do
        eval "din_mediu=\${ENV_${variabila}:-}"
        eval "pastrat=\${${variabila}:-}"
        if [ -n "$din_mediu" ] && [ "$din_mediu" != "$pastrat" ]; then
            log "WARNING: ${variabila} from the environment differs from the one kept with this database and is ignored: an existing database keeps the credentials and the signing key it started with."
        fi
    done
fi

[ -n "${MYSQL_ROOT_PASSWORD:-}" ] || MYSQL_ROOT_PASSWORD="$(rand 16)"
[ -n "${MYSQL_PASSWORD:-}" ]     || MYSQL_PASSWORD="$(rand 16)"
[ -n "${Jwt__Cheie:-}" ]         || Jwt__Cheie="${JWT_CHEIE:-$(rand 48)}"

# The demo password follows the same precedence. The seeder uses it when the
# database is created; on an existing database the accounts already have it.
Demo__Seed="${Demo__Seed:-true}"
if [ "$Demo__Seed" != "false" ] && [ -z "${Demo__Parola:-}" ]; then
    Demo__Parola="$(rand_password)"
    DEMO_PASSWORD_SOURCE="generated"
else
    DEMO_PASSWORD_SOURCE="configured"
fi

export MYSQL_ROOT_PASSWORD MYSQL_DATABASE MYSQL_USER MYSQL_PASSWORD Jwt__Cheie Demo__Seed
if [ -n "${Demo__Parola:-}" ]; then export Demo__Parola; fi
export ConnectionStrings__DefaultConnection="Server=${API_HOST};Port=3306;Database=${MYSQL_DATABASE};User=${MYSQL_USER};Password=${MYSQL_PASSWORD}"
export HOME=/root

# ------------------------------------------------------------------ 2. MySQL
# Only the API, on loopback, connects to this database, so by default mysqld listens on the
# loopback address alone (MYSQL_BIND_ADDRESS). The X protocol of MySQL (port 33060) is not
# started at all: nothing here uses it, and its listener has an address setting of its own, so
# --bind-address alone left it open on every interface of the container. Extra arguments come
# after these and override them.
MYSQL_BIND_ADDRESS="${MYSQL_BIND_ADDRESS:-127.0.0.1}"
log "starting MySQL on ${MYSQL_BIND_ADDRESS}:3306 (database '${MYSQL_DATABASE}')"
"$MYSQL_ENTRYPOINT" mysqld --bind-address="$MYSQL_BIND_ADDRESS" --mysqlx=OFF --log-bin-trust-function-creators=1 "$@" &
MYSQL_PID=$!

deadline=$((SECONDS + ${MYSQL_START_TIMEOUT:-180}))
# Passwordless on purpose: the answer only tells that the server is up (it is also "up" on
# "access denied"), and a password on a command line can be read by every process in the container.
until mysqladmin ping -h "$API_HOST" --silent > /dev/null 2>&1; do
    is_alive "$MYSQL_PID" || die "mysqld exited during start-up"
    [ "$SECONDS" -lt "$deadline" ] || die "MySQL did not become ready within ${MYSQL_START_TIMEOUT:-180}s"
    sleep 1
done
log "MySQL is ready"

# Now that the datadir is initialised it is safe to keep the credentials next to
# the data (a non-empty datadir would break `mysqld --initialize`).
(
    umask 077
    # Values are written in the shell's quoted form (%q): a quote or a space inside a password
    # that was configured by hand cannot break the file the next start reads back.
    printf "MYSQL_ROOT_PASSWORD=%q\nMYSQL_DATABASE=%q\nMYSQL_USER=%q\nMYSQL_PASSWORD=%q\nJwt__Cheie=%q\n" \
        "$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE" "$MYSQL_USER" "$MYSQL_PASSWORD" "$Jwt__Cheie" > "$SECRETS_FILE"
    if [ -n "${Demo__Parola:-}" ]; then printf "Demo__Parola=%q\n" "$Demo__Parola" >> "$SECRETS_FILE"; fi
)
# Read and written by root alone (the entrypoint reads it at every start): the file must not be
# writable by an account that a service of this container runs under.
chown root:root "$SECRETS_FILE"
chmod 600 "$SECRETS_FILE"
if [ "$Demo__Seed" != "false" ]; then
    log "demo accounts: ${DEMO_PASSWORD_SOURCE} password, kept in ${SECRETS_FILE} (never logged)"
fi

# -------------------------------------------------------------------- 3. API
start_api() {  # $1 = ASPNETCORE_ENVIRONMENT, $2 = purpose: bootstrap | serve
    local envs=("ASPNETCORE_ENVIRONMENT=$1" "HOME=/var/lib/app")
    if [ "$2" = "bootstrap" ]; then
        # Only this process prepares the database: migrations and demo data. The
        # application creates the demo data in the Development environment alone, and
        # that environment's log level would put every framework message into the
        # container log; warnings and errors still get through.
        envs+=("Demo__Seed=$Demo__Seed" "Logging__LogLevel__Default=Warning")
        if [ -n "${Demo__Parola:-}" ]; then envs+=("Demo__Parola=$Demo__Parola"); fi
    elif [ "$1" = "Production" ]; then
        # The serving process only serves: no schema change and no seeding from the
        # process that faces the requests.
        envs+=("Demo__Seed=false" "Database__MigreazaLaPornire=false")
    fi
    if [ "$2" = "serve" ] && [ "$1" = "Production" ]; then
        # The serving process never creates accounts, so it does not get the demo password.
        gosu "$APP_USER" env -u Demo__Parola "${envs[@]}" "$DOTNET" "$API_DIR/GreenLoot.Api.dll" &
    else
        gosu "$APP_USER" env "${envs[@]}" "$DOTNET" "$API_DIR/GreenLoot.Api.dll" &
    fi
    API_PID=$!
}

wait_api() {  # $1 = pid, $2 = seconds
    local deadline=$((SECONDS + $2))
    while [ "$SECONDS" -lt "$deadline" ]; do
        if curl -fsS -o /dev/null --max-time 5 "http://${API_HOST}:${API_PORT}/api/regiuni" 2> /dev/null; then
            return 0
        fi
        is_alive "$1" || { log "API process exited before becoming ready"; return 1; }
        sleep 2
    done
    log "API did not become ready within $2 s"
    return 1
}

stop_api() {  # $1 = pid
    kill -TERM "$1" 2> /dev/null || true
    is_alive "$1" && wait "$1" 2> /dev/null || true
}

if [ "$MODE" = "hardened" ]; then
    if [ "$Demo__Seed" != "false" ]; then
        log "bootstrap: applying migrations and demo data (Development environment, loopback only)"
    else
        log "bootstrap: applying migrations, no demo data (Development environment, loopback only)"
    fi
    start_api Development bootstrap
    if ! wait_api "$API_PID" "${BOOTSTRAP_TIMEOUT:-600}"; then
        stop_api "$API_PID"
        die "bootstrap failed"
    fi
    stop_api "$API_PID"
    log "bootstrap finished"
    FINAL_ENV=Production
else
    FINAL_ENV=Development
fi
start_api "$FINAL_ENV" serve
wait_api "$API_PID" "${BOOTSTRAP_TIMEOUT:-600}" || { stop_api "$API_PID"; die "API failed to start"; }
log "API is ready (${FINAL_ENV} environment, ${API_HOST}:${API_PORT})"

# ------------------------------------------------------------------ 4. nginx
# The configuration (with the trusted proxies of the login throttle) was rendered and checked
# at the start of this script, see render_nginx.
# nginx opens its error log by path before it reads the configuration, and the built-in default
# path belongs to root. -e names the application user's own file, the one the configuration names
# too, which is forwarded to the container's log; without it every start began with an alert that
# read like a failed start.
NGINX_LOG=/var/lib/app/nginx-error.log
install -o "$APP_USER" -g "$APP_USER" -m 644 /dev/null "$NGINX_LOG"
HOME=/var/lib/app gosu "$APP_USER" tail -n +1 -F "$NGINX_LOG" >&2 &
TAIL_PID=$!
HOME=/var/lib/app gosu "$APP_USER" nginx -e "$NGINX_LOG" -g 'daemon off;' -c /run/greenloot/nginx.conf &
NGINX_PID=$!
log "web front end listening on port ${PUBLIC_PORT}"

# ------------------------------------------------------------------ 5. wait
# The container is healthy only while all three services run; when one exits the
# others are stopped.
shutdown() {  # $1 = exit status
    trap - TERM INT
    log "stopping"
    kill -TERM "$NGINX_PID" "$API_PID" "$MYSQL_PID" "$TAIL_PID" 2> /dev/null || true
    wait
    exit "$1"
}
on_term() { log "signal received"; shutdown 0; }
trap on_term TERM INT

while is_alive "$MYSQL_PID" && is_alive "$API_PID" && is_alive "$NGINX_PID"; do
    sleep 2
done
log "a service exited"
shutdown 1
