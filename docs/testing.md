# Testing

| Layer | What | Where | How |
|---|---|---|---|
| Unit tests (.NET) | business rules of `GreenLoot.Application` and the Identity helpers, no database | `server/tests/GreenLoot.Application.Tests` | `dotnet test server/tests/GreenLoot.Application.Tests` |
| Unit tests (Angular) | component creation | `client/src/app/**/*.spec.ts` | `cd client && npm test -- --watch=false` |
| API scenario suites | the end-to-end flows of each sprint, and the audit fixes, against a running instance with the demo data | `tests/*.mjs`, runner `tests/sp2-toate.ps1` | see below |
| Deployment smoke test | black-box checks of a packaged deployment | `deploy/scripts/smoke-test.sh` | `bash deploy/scripts/smoke-test.sh <base-url>` |
| Continuous integration | all of the above except the scenario suites | `.github/workflows/ci.yml` | runs on every pull request and on pushes to `main` |

## Unit tests

```bash
dotnet test server/tests/GreenLoot.Application.Tests
cd client && npm test -- --watch=false
```

The unit tests need no database and no network. They are the fast feedback loop: run them before every commit.

## API scenario suites

The suites in `tests/` drive a **running instance that has the demo data**. They create their own users and actions, and some of them change the demo data in ways that conflict with each other, so the database has to be reset between groups.

The runner does that for the Visual Studio development set-up (API and MySQL started from Visual Studio with Docker Desktop):

```powershell
powershell -ExecutionPolicy Bypass -File tests\sp2-toate.ps1
```

A single suite runs from the `tests/` folder:

```powershell
cd tests
node sp3-clasamente.mjs
```

Without Visual Studio, the packaged image can play the server: the API image of `deploy/Dockerfile` (target `api`) in the `Development` environment next to a MySQL container, with `Jwt__Cheie`, `Demo__Seed=true` and `Demo__Parola` set, and MySQL published on host port 3307 for the suites that need direct SQL.

Each suite prints one line per check and exits with a non-zero code when a check fails.

| Environment variable | Meaning | Default |
|---|---|---|
| `BASE_URL` | address of the API or of the front end that proxies it | `https://127.0.0.1:7080` (`api-smoke.mjs`: `https://localhost:7080`) |
| `PAROLA_DEMO` | password of the seeded demo accounts (`Demo:Parola`); the suites stop with a message when it is unset | *(none)* |
| `PAROLA_TEST` | password of the throwaway accounts `api-smoke.mjs` registers | `Test1234!Aa` |
| `STARE` | file in which `audit-remediere.mjs` keeps the id of the action for its reminder step | a temporary file |
| `CHEIE_API`, `CHEIE_VECHE` | the instance's signing key and the key of commit `9965a5c`; with them, and with `PAROLA_BD`, `audit-remediere.mjs` also checks on the database that the first signs and the second does not | (unset: those checks are reported as skipped) |
| `PAROLA_BD` | password of the application database user, used by `sp2-flux.mjs` to set time-dependent statuses directly in MySQL | `greenloot_dev` |
| `COORD_EMAIL`, `COORD_PAROLA` | a coordinator account, for the 403 check in `api-smoke.mjs` | (unset: the check is skipped) |
| `API_TLS_INSECUR` | set to `1` to skip certificate verification for a non-loopback address - an explicit opt-out for a test instance with a self-signed certificate | (unset) |
| `CHEIE_API`, `CHEIE_VECHE` | the instance's signing key and the key the repository once carried, for the forged-token check of `audit-remediere.mjs`; never printed | (unset: the check is skipped) |

Transport security: the suites accept the self-signed development certificate **only for `localhost` and `127.0.0.1`**. Against any other address Node verifies certificates normally; give it the issuing certificate through `NODE_EXTRA_CA_CERTS` if it is not publicly trusted, or set `API_TLS_INSECUR=1` consciously. Never point the suites at an instance whose data you care about.

The Sprint 3 suites (`sp3-*.mjs`, `cont-setari.mjs`) assume a freshly seeded database; run each of them on its own fresh instance (the runner `tests/sp2-toate.ps1` covers only the Sprint 2 suites and `api-smoke.mjs`).

### The audit regression suite

`tests/audit-remediere.mjs` checks the fixes of the audit register ([security.md](security.md)) against a running instance: health, the migration on the real database, input limits (413 / 400), lockout (423; also for ten wrong passwords sent at once), the per-address limits (429 with `Retry-After`; also for announcements), the EPIC 1 filters, the CSV export and the appreciated coordinators, a token signed with the key the repository once carried, a suspended account, direct publication, announcements, the overlap re-check on rescheduling, cancellation, the recognition limit, and the scripted numbers of demo scenarios 7 to 10 (Ana 202 → 293 → 353 → 358 XP).

- Run it **last in its group**: it replays scenarios 7–10, so the two demo actions must still be waiting for validation, and it ends by using up the per-address limits for one minute.
- Its second half checks the 24-hour reminder, which the status job sends when the API starts: restart the API, then run `node audit-remediere.mjs reamintire`.
- With `CHEIE_API` and `CHEIE_VECHE` in the environment it proves that a token signed with the old key is refused while the same claims signed with the instance's key are accepted.

## Deployment smoke test

```bash
bash deploy/scripts/smoke-test.sh http://localhost:8080 420 greenloot
```

The argument list is `<base-url> [wait-seconds] [container-name]`. With a container name the script also looks inside the container (process identities, listening sockets, MySQL on loopback, serving environment, the owner and mode of the credentials file, no development settings in the image) through `docker exec`, reads the instance's demo password from its secrets file, and runs a positive control for the forged-token check; `NO_DOCKER=1` skips those. Without a container name the demo password must be passed with `DEMO_PASSWORD` — there is no default. The last check sends 60 rapid bad logins for an address without an account, so the caller's address is limited for about a minute afterwards.

## What is not covered

- No browser-level end-to-end test (Playwright or similar) exists; the user interface is checked by hand and by the screenshots in the README.
- The unit tests build the Entity Framework model (table and column names, maximum lengths, the declared `CHECK` constraints) but never touch a database: triggers, the enforcement of `CHECK` constraints and migrations are exercised only by the scenario suites, on a machine that runs the instance.
- No load or stress test exists beyond the login-throttle check of the smoke test, and no test provokes two truly concurrent validations of the same enrolment. Two things are established by reading only: the cap of 20 announcements per action per 24 hours (the per-minute limit is checked), and the /64 key of the limits for IPv6 visitors (the test hosts have no IPv6).
