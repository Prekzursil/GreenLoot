#!/usr/bin/env bash
# Runs the API scenario suites of tests/ against an API image: what CI does with them, and what a
# developer runs instead of tests/sp2-toate.ps1 when the Visual Studio set-up is not at hand.
#
#   bash tests/run-suites.sh <api-image>
#
# with the image of the API target of deploy/Dockerfile, for example after
#   docker build -f deploy/Dockerfile --target api -t greenloot-api:local .
#
# Needs bash, Docker, Node (24 in CI) and curl. The script starts a throw-away stack, runs every
# suite of tests/ and removes the stack when it ends, also after a failure:
#
#   - MySQL 8.4, published on 127.0.0.1:3307 only. The suites find the database by exactly that
#     mapping (gasesteContainer()), so the checks that go through SQL run too.
#   - the API image in the Development environment (migrations and demo data at start-up), with
#     a JWT key, a database password and a demo password drawn from /dev/urandom at every run.
#     The values travel in the environment of the processes that need them: they go to no file,
#     to no command line and to no output.
#
# Order of the run. Every group gets a fresh database, because the suites change the demo data in
# ways that conflict:
#   1. the groups of tests/sp2-toate.ps1, in its order (keep the two lists in step);
#   2. the suites that runner does not cover, each on a database of its own (docs/testing.md),
#      the last of them tests/audit-remediere.mjs, which has to stay the last of its group;
#   3. a restart of the API, whose start-up job sends the reminders, then the second half of the
#      audit suite: audit-remediere.mjs reamintire.
#
# Environment of the suites: BASE_URL, PAROLA_DEMO, PAROLA_BD, CHEIE_API (the key of this
# instance) and STARE (the file that keeps the state of the reminder step). CHEIE_VECHE stays
# unset, so the forged-token check with the old key is skipped, as it is in the smoke test.
#
# Settings, in the environment of the script: API_PORT (host port of the API, 7080 by default),
# DB_START_TIMEOUT (600), API_START_TIMEOUT (420) and SUITE_TIMEOUT (900), in seconds.
#
# The exit status is 0 only when every suite ended with 0 and printed no FAIL line. A suite that
# cannot run (its file is missing, a container does not come up) is an error, never a skip.
set -Eeuo pipefail
# A trace (bash -x) would print the generated values next to the commands that use them.
set +x

usage() {
    printf '%s\n' 'usage: bash tests/run-suites.sh <api-image>' \
        '' '    the image of the API (the target "api" of deploy/Dockerfile), for example greenloot-api:ci'
}
if [ "${1:-}" = -h ] || [ "${1:-}" = --help ]; then usage; exit 0; fi
if [ "$#" -ne 1 ]; then usage >&2; exit 2; fi
API_IMAGE="$1"

TESTS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
API_PORT="${API_PORT:-7080}"
DB_START_TIMEOUT="${DB_START_TIMEOUT:-600}"     # the first start of MySQL initialises its data directory
API_START_TIMEOUT="${API_START_TIMEOUT:-420}"   # migrations and demo data on an empty database
SUITE_TIMEOUT="${SUITE_TIMEOUT:-900}"           # audit-remediere.mjs takes about three minutes
case "$API_PORT$DB_START_TIMEOUT$API_START_TIMEOUT$SUITE_TIMEOUT" in
    *[!0-9]*) printf '[suites] ERROR: API_PORT and the three timeouts are whole numbers\n' >&2; exit 2 ;;
esac
NET=greenloot-suites
DB=greenloot-suites-db
API=greenloot-suites-api

# The groups of tests/sp2-toate.ps1, in its order. Every group runs on a fresh database.
GRUPE=(
    "api-smoke.mjs sp2-progres.mjs sp2-moderare.mjs"
    "sp2-panou-coordonator.mjs sp2-flux.mjs"
    "admin-conturi.mjs"
    "admin-moderare.mjs"
)
# The suites that runner does not cover, each on a database of its own. The audit suite is last:
# it replays demo scenarios that need the two actions still waiting for validation, and it ends
# by using up the per-address limits for a minute.
SINGURE=(
    "cont-setari.mjs"
    "sp3-clasamente.mjs"
    "sp3-feedback.mjs"
    "sp3-harta-actiuni.mjs"
    "sp3-harta-regiuni.mjs"
    "sp3-istoric-boost.mjs"
    "sp3-scor-coordonator.mjs"
    "audit-remediere.mjs"
)

# Git Bash on Windows rewrites arguments that look like paths on their way to a native program
# (docker.exe, node.exe): switch that off, and give node the one path it gets in its own form.
if command -v cygpath > /dev/null 2>&1; then
    export MSYS_NO_PATHCONV=1
    native_path() { cygpath -m "$1"; }
else
    native_path() { printf '%s' "$1"; }
fi

log() { printf '[suites] %s\n' "$*"; }
problem() {  # an error that is neither a failed check nor a failed suite: it is listed in the summary
    printf '[suites] ERROR: %s\n' "$*" >&2
    MESSAGES+=("$*")
}
random_hex() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }
# shellcheck disable=SC2329  # called by api_ready
http_code() {  # the status code of a GET on $1; 000 when nothing answered
    local out
    out="$(curl -s -m 10 -w '\n%{http_code}' "$1" 2> /dev/null)" || true
    printf '%s' "${out##*$'\n'}"
}

for tool in docker node curl; do
    if ! command -v "$tool" > /dev/null 2>&1; then
        printf '[suites] ERROR: %s is needed on PATH\n' "$tool" >&2
        exit 2
    fi
done
if ! docker info > /dev/null 2>&1; then
    printf '[suites] ERROR: Docker does not answer: is the daemon running?\n' >&2
    exit 2
fi
if ! docker image inspect "$API_IMAGE" > /dev/null 2>&1; then
    printf '[suites] ERROR: no image "%s" on this host. Build it first:\n' "$API_IMAGE" >&2
    printf '    docker build -f deploy/Dockerfile --target api -t %s .\n' "$API_IMAGE" >&2
    exit 2
fi

RESULTS=()
MESSAGES=()
# Every suite of tests/ is in exactly one group, and every suite of the groups is a file: a suite
# that is in no group would never run here, and nobody would notice.
LISTED=" ${GRUPE[*]} ${SINGURE[*]} "
# shellcheck disable=SC2048,SC2086  # the groups are lists of suite names separated by spaces
for name in ${GRUPE[*]} ${SINGURE[*]}; do
    if [ ! -f "$TESTS/$name" ]; then
        problem "tests/$name is in a group of tests/run-suites.sh, but the file is missing"
    else
        rest="${LISTED/ $name / }"
        case "$rest" in *" $name "*) problem "tests/$name is in two groups of tests/run-suites.sh" ;; esac
    fi
done
for file in "$TESTS"/*.mjs; do
    name="${file##*/}"
    case "$LISTED" in *" $name "*) ;; *) problem "tests/$name is in no group of tests/run-suites.sh" ;; esac
done

WORK="$(mktemp -d)"
STARE="$WORK/audit-remediere.json"
CHEIE="$(random_hex 32)"              # 64 characters: the least the API accepts for Jwt:Cheie
PAROLA_BD="$(random_hex 16)"          # the password of the application's MySQL account, greenloot
MYSQL_ROOT_PASSWORD="$(random_hex 16)"
# The password of the demo accounts follows the policy of the application (a capital letter, a
# small one, a digit and a symbol): the fixed start gives the four kinds, the rest is random.
PAROLA_DEMO="Aa1!$(random_hex 12)"
BASE="http://127.0.0.1:${API_PORT}"

# shellcheck disable=SC2329  # runs from the EXIT trap
cleanup() {
    local status=$?
    trap - EXIT
    docker rm -f "$API" "$DB" > /dev/null 2>&1 || true
    docker network rm "$NET" > /dev/null 2>&1 || true
    rm -rf "$WORK"
    exit "$status"
}
trap cleanup EXIT
trap 'exit 129' HUP
trap 'exit 130' INT
trap 'exit 143' TERM

finish() {  # the summary, then the exit status: 1 when a suite failed or an error was noted
    printf '\n==================== scenario suites: summary ====================\n'
    printf ' exit    OK  FAIL  skipped  suite\n'
    if [ "${#RESULTS[@]}" -gt 0 ]; then printf '%s\n' "${RESULTS[@]}"; fi
    printf '%s run(s): %s passed, %s failed. %s error(s).\n' \
        "$RUNS" "$((RUNS - FAILED))" "$FAILED" "${#MESSAGES[@]}"
    if [ "${#MESSAGES[@]}" -gt 0 ]; then
        printf 'Errors:\n'
        printf '  - %s\n' "${MESSAGES[@]}"
    fi
    if [ "$FAILED" -gt 0 ] || [ "${#MESSAGES[@]}" -gt 0 ]; then exit 1; fi
    exit 0
}

RUNS=0
FAILED=0

running() { [ "$(docker inspect -f '{{.State.Running}}' "$1" 2> /dev/null)" = true ]; }
wait_for() {  # $1 = seconds, $2 = the container, $3... = the probe; 1 when the time is up or the container ended
    local deadline=$((SECONDS + $1)) container="$2"
    shift 2
    until "$@" > /dev/null 2>&1; do
        if ! running "$container" || [ "$SECONDS" -ge "$deadline" ]; then
            docker logs --tail 40 "$container" 2>&1 | sed "s/^/[${container}] /" || true
            return 1
        fi
        sleep 3
    done
}
# The passwords go into the containers through the environment of the docker client: `-e NAME`
# without a value passes the variable as the client's environment holds it.
# shellcheck disable=SC2329  # called by wait_for
db_ready() {
    MYSQL_PWD="$PAROLA_BD" docker exec -e MYSQL_PWD "$DB" mysql -h 127.0.0.1 -ugreenloot -e 'SELECT 1'
}
# shellcheck disable=SC2329  # called by wait_for
api_ready() { [ "$(http_code "$BASE/api/regiuni")" = 200 ]; }
start_api() {
    ConnectionStrings__DefaultConnection="Server=${DB};Port=3306;Database=greenloot;User=greenloot;Password=${PAROLA_BD}" \
    Jwt__Cheie="$CHEIE" Demo__Parola="$PAROLA_DEMO" \
    docker run -d --name "$API" --network "$NET" -p "127.0.0.1:${API_PORT}:8080" \
        -e ASPNETCORE_ENVIRONMENT=Development -e Demo__Seed=true \
        -e ConnectionStrings__DefaultConnection -e Jwt__Cheie -e Demo__Parola \
        "$API_IMAGE" > /dev/null \
        || { problem "the API container could not be started (is 127.0.0.1:${API_PORT} taken?)"; finish; }
}
restart_api() {  # the database is kept; the job that runs at start-up runs again
    docker restart "$API" > /dev/null || { problem "the API container could not be restarted"; finish; }
    sleep 2
    wait_for "$API_START_TIMEOUT" "$API" api_ready \
        || { problem "the API did not answer within ${API_START_TIMEOUT} s after its (re)start"; finish; }
    sleep 3   # as in the hand runner: the first requests after a start may come too soon
}
reset_database() {  # an empty database; the API migrates and seeds it when it starts again
    MYSQL_PWD="$MYSQL_ROOT_PASSWORD" docker exec -e MYSQL_PWD "$DB" mysql -uroot \
        -e "DROP DATABASE IF EXISTS greenloot; CREATE DATABASE greenloot CHARACTER SET utf8mb4;" > /dev/null \
        || { problem "the database could not be emptied"; finish; }
    restart_api
}

# ---------------------------------------------------------------- the stack
log "API image $API_IMAGE, Node $(node --version), Docker $(docker version --format '{{.Client.Version}}')"
docker rm -f "$API" "$DB" > /dev/null 2>&1 || true   # left behind by a run that was killed
docker network inspect "$NET" > /dev/null 2>&1 || docker network create "$NET" > /dev/null

log "starting MySQL 8.4 on 127.0.0.1:3307"
MYSQL_ROOT_PASSWORD="$MYSQL_ROOT_PASSWORD" MYSQL_PASSWORD="$PAROLA_BD" \
docker run -d --name "$DB" --network "$NET" -p "127.0.0.1:3307:3306" \
    -e MYSQL_ROOT_PASSWORD -e MYSQL_DATABASE=greenloot -e MYSQL_USER=greenloot -e MYSQL_PASSWORD \
    mysql:8.4 --log-bin-trust-function-creators=1 > /dev/null \
    || {
        problem "the MySQL container could not be started (is 127.0.0.1:3307 taken? the suites need that mapping)"
        finish
    }
# The database of the compose topology and the one of the image are started with the same option
# (deploy/compose.yml, the entry point): the migrations create triggers, and with its binary log
# on MySQL leaves that to an account of an administrator unless the option is set.
wait_for "$DB_START_TIMEOUT" "$DB" db_ready \
    || { problem "MySQL did not answer within ${DB_START_TIMEOUT} s"; finish; }

log "starting the API in Development on ${BASE}"
start_api
wait_for "$API_START_TIMEOUT" "$API" api_ready \
    || { problem "the API did not answer within ${API_START_TIMEOUT} s"; finish; }
sleep 3

# ---------------------------------------------------------------- the suites
ANSI=$'\x1b\[[0-9;]*m'
count() {  # $1 = an extended regular expression, $2 = a file: how many lines match
    local n
    n="$(LC_ALL=C grep -a -c -E -- "$1" "$2")" || true
    printf '%s' "$n"
}
fail_lines() {  # the lines with the word FAIL, except a closing line that counts zero ("14 OK, 0 FAIL, 2 SKIP")
    LC_ALL=C grep -a -E '\bFAIL\b' "$1" | LC_ALL=C grep -a -v -E '\b0[[:space:]]+FAIL\b' || true
}
with_timeout() {  # a suite that hangs must not keep the containers for ever
    if command -v timeout > /dev/null 2>&1; then
        timeout --foreground --kill-after=30 "$SUITE_TIMEOUT" "$@"
    else
        "$@"
    fi
}
STARE="$(native_path "$STARE")"
unset CHEIE_VECHE

run_suite() {  # $1 = the suite file, $2... = its arguments; the output also goes to a log file
    local suite="$1" rest="" name clean rc ok fail skipped verdict tag line
    if [ "$#" -gt 1 ]; then rest="${*:2}"; fi
    name="$suite${rest:+ $rest}"
    if [ ! -f "$suite" ]; then
        RESULTS+=("    --     -     -        -  $name  -> NOT RUN (file missing)")
        log "$name: not run, the file is missing"
        return 0
    fi
    log "running $name"
    tag="${rest// /-}"
    clean="$WORK/${suite%.mjs}${rest:+-$tag}.log"
    rc=0
    BASE_URL="$BASE" PAROLA_DEMO="$PAROLA_DEMO" PAROLA_BD="$PAROLA_BD" CHEIE_API="$CHEIE" STARE="$STARE" \
        with_timeout node "$@" 2>&1 | tee "$clean.raw" || rc=$?
    sed "s/$ANSI//g" "$clean.raw" > "$clean"
    ok="$(count '^[[:space:]]*OK([[:space:]]|$)' "$clean")"
    skipped="$(count '^[[:space:]]*(SKIP|SARIT)([[:space:]]|$)' "$clean")"
    fail="$(fail_lines "$clean" | LC_ALL=C grep -a -c . || true)"
    RUNS=$((RUNS + 1))
    verdict=""
    if [ "$rc" -ne 0 ] || [ "$fail" -ne 0 ]; then
        FAILED=$((FAILED + 1))
        verdict="FAILED"
        if [ "$rc" -eq 124 ]; then verdict="FAILED (no end within ${SUITE_TIMEOUT} s)"
        elif [ "$rc" -ne 0 ]; then verdict="FAILED (exit $rc)"; fi
    fi
    log "$name: exit $rc, $ok OK, $fail FAIL, $skipped skipped"
    if [ -z "$verdict" ]; then
        line="$(printf '%5s %5s %5s %8s  %s' "$rc" "$ok" "$fail" "$skipped" "$name")"
    else
        line="$(printf '%5s %5s %5s %8s  %-31s -> %s' "$rc" "$ok" "$fail" "$skipped" "$name" "$verdict")"
    fi
    RESULTS+=("$line")
}

cd "$TESTS"   # a suite is run from tests/, as the hand runner does; everything else here is absolute
groups=$(( ${#GRUPE[@]} + ${#SINGURE[@]} ))
group=0
for suites in "${GRUPE[@]}" "${SINGURE[@]}"; do
    group=$((group + 1))
    log "group $group of $groups: $suites"
    if [ "$group" -gt 1 ]; then reset_database; fi   # the first one starts on the database just seeded
    # shellcheck disable=SC2086  # a group is a list of suite names separated by spaces
    for suite in $suites; do
        run_suite "$suite"
    done
done

log "restart of the API for the reminder step: its start-up job sends the reminders"
restart_api
run_suite audit-remediere.mjs reamintire

finish
