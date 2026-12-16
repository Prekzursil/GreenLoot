# Security and audit findings — register

Three independent read-only reviews of the Sprint 3 state (commit `9965a5c`, 2026-12-15) produced the findings in this register: a security audit (23 findings), a code review (20 findings) and a specification check against the design report and the demo scenario document. The remediation of 2026-12-16 is branch `fix/audit-epic1`. The remediated tree was then reviewed again from scratch (a security review, a code review, and a narrow review of the three EPIC 1 features that were added last); what they found is R-12 to R-39 below; verifying the rebuilt images added R-40 to R-42. Every finding is listed here with its status, what was done and how it was verified — including the ones that were deliberately not changed, with the reason.

**Status.** `Fixed` — the problem is gone. `Mitigated` — the exposure is reduced; what remains is stated. `Accepted` — not changed, with the reason. `Open` — needs a decision or a channel the project does not have yet.

**Verification layers** (results in the [log](#verification-log) at the end):

| Layer | What it is |
|---|---|
| *unit* | `server/tests/GreenLoot.Application.Tests` (xUnit, no database) and the Angular specs |
| *suites* | the API scenario suites in `tests/`, run against the fixed build on a real MySQL 8.4; `tests/audit-remediere.mjs` is the suite written for this register |
| *package* | `deploy/scripts/smoke-test.sh` against the packaged all-in-one image: headers, processes, environment inside the container |
| *compose* | the four-service deployment of `deploy/compose.yml`, brought up from the fixed build |
| *upgrade* | the fixed build started against a database created by the previous version |
| *read* | established by reading the code or by compiling; not exercised at runtime |

## Summary

| Review | Findings | Fixed | Mitigated | Accepted | Open |
|---|---|---|---|---|---|
| Security audit | 23 | 12 | 10 | 0 | 1 |
| Code review | 20 | 15 | 3 | 2 | 0 |
| Specification: EPIC 1 gaps | 9 | 7 | 0 | 2 | 0 |
| Found during the remediation | 54 | 47 | 3 | 4 | 0 |

## Security findings

### SEC-01 — JWT signing key committed to a public repository and used as-is in Development (Critical) — Fixed

- **Was:** the HS256 key sat in `appsettings.Development.json`, public since 2026-11-27; anyone could forge an ADMIN token.
- **Now:** no key in the repository. `Jwt:Cheie` is required and must have at least 64 characters; start-up is refused when it is missing, too short, or equal to the key that was once committed (compared through the SHA-256 fingerprint of the configured value; the old key itself appears nowhere in the source). Developers keep it in user secrets, deployments pass `Jwt__Cheie`, the images generate one per instance. Nothing was rotated: the old key stays public in the upstream history, which is exactly why every instance must use its own.
- **Verified:** *package* — the smoke test refuses with 401 a token for the administrator signed with the old key, built only when it is well formed and carries the administrator's id, and accepts the same claims signed with the instance's key (so the check cannot pass by accident); *suites* — the same two checks, only when `CHEIE_API` and `CHEIE_VECHE` are set and the database is reachable, otherwise reported as skipped; start-up refusal compiled and read.

### SEC-02 — Demo ADMIN / COORDINATOR accounts with a password published in the README (Critical) — Fixed

- **Now:** demo data are created only in `Development` and only when `Demo:Seed` is not `false`; the password comes from `Demo:Parola`, which has no default — the first start without it stops with a message that names the one-time `dotnet user-secrets` command. The password is read only when accounts are actually created and is never written to the log. The images ship neither `appsettings.Development.json` nor any password: the entrypoint generates one per instance and keeps it in the data directory. The published password is gone from the README, the `.http` file and the test suites (`git grep` finds nothing).
- **Verified:** *package* — the smoke test logs in with the generated password and checks, by SHA-256 fingerprint, that the configured demo password is not the published one; *read* — repository search.

### SEC-03 — No lockout and no rate limiting (High) — Fixed

- **Now:** five wrong passwords lock an account for ten minutes (`423`; `Auth:BlocajIncercari`, `Auth:BlocajMinute`). The attempt is reserved under a row lock **before** the password is checked, so requests sent in parallel for one account are counted one by one: of any number sent at once, at most five reach the password check and the rest are refused without one (R-12). Per client address and minute: 30 logins, 10 registrations, 10 coordinator requests, 10 announcements (`429` with `Retry-After: 60`; `RateLimit:*`, `0` disables a limit); an IPv6 address is counted by its /64 prefix (R-19). Five wrong current passwords on the change-password endpoint give `429` for ten minutes, the slot being taken before the check in the same way. Announcements are also capped at 20 per action per 24 hours (R-15). nginx throttles the login path independently in the packaged deployment, with or without a trailing slash (R-14). Every failed login and every lockout is written to the log with the account id only (R-22). The client shows the Romanian messages.
- **Verified:** *suites* — 423 after five wrong passwords and after ten sent at once (at most five of which reach the password check), 429 with `Retry-After: 60` on exactly the 11th announcement within a minute (10 pass, 5 are refused) and on registration and login within 25, respectively 45 attempts, the same ten-at-once check on the change-password endpoint, other paths unlimited; *unit* — lockout helper and defaults; *package* — the nginx throttle answers 429 among rapid bad logins, on the login path with a trailing slash too. The change-password throttle is kept in the memory of the process: it is counted per instance and starts over at a restart.

### SEC-04 — Development diagnostics are public (Medium) — Fixed

- **Now:** the OpenAPI document, the Scalar UI and the developer exception page exist only in `Development` with `Api:Documentatie` on, or — the document and the UI — wherever `Api:Documentatie` is explicitly `true` (the exception page needs `Development` as well). Unhandled exceptions become `ProblemDetails` without stack traces. The images remove `appsettings.Development.json` and serve in `Production`; nginx returns 404 for `/scalar`, `/openapi` and `/swagger` regardless.
- **Verified:** *compose* — the three paths answer 404 through the front end; *package* — smoke test; *read*.

### SEC-05 — No maximum length on text fields, capacity or duration (Medium) — Fixed

- **Now:** request limits (title 200, long texts 2000, capacity 1–10000, duration 1–24 h, at least one material), the same limits in the database through migration `20261216002822_Audit_LimiteSiReguli`, pagination 1–100000 × 1–100, and a request body limit of 1 MB (`Api:LimitaCorpCerereOcteti`, `413`). The client forms carry the same limits.
- **Verified:** *suites* — 413, 400 for title 201 / description 2001 / no material / capacity 10001 / 25 h / page bounds, 201 for a title of exactly 200; the real column widths; *unit* — DTO rules.

### SEC-06 — An approved action can be rewritten without re-moderation and without an audit entry (Medium) — Mitigated

- **Now:** every create and edit writes a journal entry (`PROPUNERE_ACTIUNE`, `MODIFICARE_ACTIUNE` with the changed fields); an edit is validated (schedule in the future, end after start, capacity not below the active enrolments); rescheduling an approved action is refused with 409 when an enrolled volunteer would have two overlapping active enrolments; volunteers are notified when the schedule or the meeting point changes. **Not added:** re-approval of edits — the design report says edits of an approved action do not need it.
- **Verified:** *suites* — journal entries, the 409, the notification.

### SEC-07 — Tokens live 8 hours, cannot be revoked, and are stored in localStorage (Medium) — Mitigated

- **Now:** every authenticated request checks the account's current status and role, so a suspended or deleted account, or a changed role, takes effect within 30 seconds (see SEC-11). **Not changed:** the 8-hour lifetime, no refresh tokens or logout endpoint, the token in `localStorage` (the XSS exposure is addressed by the strict Content-Security-Policy and by building the DOM with `textContent`).
- **Verified:** *suites* — a suspended account is refused within 30 s on `/api/cont` (with database access; the check is skipped without it); the other endpoints — *read*.

### SEC-08 — MySQL published on the host with repository-known passwords; root password on the healthcheck command line (Medium) — Fixed

- **Now:** `deploy/compose.yml` does not publish the database and takes all credentials from `deploy/.env`; its health check needs no password. The development set-up (`server/docker-compose.yml`) binds MySQL and the API to `127.0.0.1` only, reads the credentials from `server/.env`, builds the API's connection string from the same variables, and its health check needs no password. The development defaults remain for the developer machine only and are documented as such. In the all-in-one image mysqld listens on the loopback address alone (`MYSQL_BIND_ADDRESS`), and its readiness check needs no password either (R-23).
- **Verified:** *compose*; *package* — MySQL on `127.0.0.1:3306` only, no password on the command line of mysqld; *read*.

### SEC-09 — Secrets and development material end up in the image; tooling packages in the runtime (Medium) — Fixed

- **Now:** `.dockerignore` excludes secrets, tests, `.git` and agent instruction files; `appsettings.Development.json` is removed in the layer that publishes it, and by `build-host-artifacts.sh`, so it is in no layer of an image (R-16); every `.env` stays out of the build context (R-17); nothing well-known is baked in. Two tooling packages stay in the API project because Visual Studio needs them (`Microsoft.VisualStudio.Azure.Containers.Tools.Targets`) and `dotnet ef` is run against the web project (`EntityFrameworkCore.Tools` without `PrivateAssets`); they add no runtime behaviour.
- **Verified:** *package* — no `appsettings.Development.json` in the container; *read*.

### SEC-10 — HTTPS is not actually enforced and the proxy layer is not configured for it (Medium) — Mitigated

- **Now:** the packaged front ends send HSTS; the API trusts `X-Forwarded-For` / `X-Forwarded-Proto` only from loopback and from the networks in `Proxy:ReteleDeIncredere`, consuming `Proxy:Niveluri` hops, so a client cannot forge its address; `compose.yml` trusts its own network. TLS itself is terminated in front of the image (a reverse proxy or the platform's gateway) — the container serves HTTP, as documented in [SECURITY.md](../SECURITY.md). The client's development proxy keeps `secure: false` for the self-signed development certificate only.
- **Verified:** *compose* — a visitor's address is honoured through the proxy and a spoofed header is ignored; *package* — HSTS header.

### SEC-11 — Account status is enforced only at login and on `/api/cont` (Low) — Fixed

- **Now:** `StareContMiddleware` answers 401 on any protected endpoint when the account is suspended, deleted, or its role differs from the token's (state cached 30 s per account).
- **Verified:** *suites* — `/api/cont` answers 401 within 30 s after suspension (with database access; before the fix that endpoint answered 403, as it already checked the status); the other endpoints — *read*.

### SEC-12 — No e-mail ownership check; coordinator accounts for arbitrary addresses (Low) — Open

- Not changed: verifying an address needs an e-mail sending channel and a product decision. Until then a coordinator account created by request cannot act before an administrator approves it (login is refused with the reason).
- **Verified:** *read*.

### SEC-13 — User enumeration through registration, coordinator request and login timing (Low) — Mitigated

- **Now:** a login attempt for an address without an account performs the same password hashing as a wrong password (on a hash computed once per process, R-20), so the timing no longer distinguishes the two. Since R-12 an existing account also reserves its attempt in the database before the check, which costs a few milliseconds on loopback next to a password check of tens of milliseconds. **Not changed, deliberately:** registration and the coordinator request answer "there is already an account with this e-mail", as the task's documented messages require. **Remains:** after five wrong passwords a locked account answers 423 while an address without an account answers 401 — inherent to announcing the lockout, which the client needs in order to show the remaining time; the per-address limits bound how fast this can be probed.
- **Verified:** *suites* — identical status, title and detail for a wrong password on an existing account and on an address without an account; *read* — timing path.

### SEC-14 — Weak password policy and unlimited current-password guessing (Low) — Mitigated

- **Now:** the policy is explicit (at least 8 characters with an upper-case letter, a lower-case letter, a digit and a symbol), the change-password endpoint is throttled (5 per 10 minutes per account), and every request that sets a password is capped at 128 characters (registration, change-password, coordinator request); login has no cap on purpose, so that no existing account is ever locked out by a limit added later (R-21). The throttle takes its slot before the current password is checked (R-12). **Not changed:** the minimum length stays 8; there is no check against breached-password lists.
- **Verified:** *suites* — 429 after five wrong current passwords and on ten sent at once, 400 for a 132-character password with the error on the right field; *unit* — DTO rules, 128 accepted and 129 refused on each of the three requests. The throttle of this endpoint is kept in the memory of the process: per instance, and it starts over at a restart.

### SEC-15 — Enrolment and cancellation logic gaps (Low) — Fixed

- **Now:** cancelling an action marks its active enrolments `ANULAT` in the same transaction, notifies the volunteers and frees their interval; a late withdrawal is recorded with its date and survives a re-enrolment, and the reliability index counts it; enrolment and withdrawal are journaled; an approved action cannot be rescheduled over an existing enrolment; the 24-hour reminder exists (see the specification section).
- **Verified:** *suites* — `ANULAT` after cancellation and a new enrolment in the same interval, `retras_la` kept after re-enrolment, journal rows; *unit* — reliability.

### SEC-16 — Points ledger has no database-level idempotency; daily cap and one-time bonuses read a stale snapshot (Low) — Fixed

- **Now:** unique key `tranzactie_puncte (inscriere_id, moneda, motiv)` — the database refuses a second award of the same kind for one enrolment; the validation locks the action, its undecided enrolments and the volunteers' profiles (`FOR UPDATE`, fixed order) before computing the daily cap and the one-time bonuses; each write path runs through one retry helper that clears the change tracker between attempts, so a retried transaction cannot add rows twice.
- **Verified:** *suites* — the key exists on the real database, no duplicate rows after a validation with three recognitions and a refused double validation; *read* — the lock order. Two truly concurrent validations were not provoked.

### SEC-17 — Privacy: consent handling, third-party requests, e-mail addresses and a password in the log (Low) — Mitigated

- **Now:** the fonts are self-hosted — the application contacts no third party at run time; the demo password is no longer logged; the page declares `lang="ro"`. **Not changed:** the consent version is not stored separately; the coordinator's validation list still shows the volunteers' e-mail addresses (removing it is an API-contract change); the map loads its tiles from OpenStreetMap when opened, which the Content-Security-Policy allows explicitly.
- **Verified:** *package* — a CSP header is present and `index.html` names no third-party font host; *browser* — on the corrected build the fonts and the icons load from the application (the walk-through found that the icons did not, R-44); the policy itself allows inline styles and the OpenStreetMap tiles; *read*.

### SEC-18 — Test scripts disable TLS verification and put the database password on a command line (Low) — Fixed

- **Now:** the suites relax certificate verification only for `localhost` / `127.0.0.1` / `[::1]`, or with an explicit `API_TLS_INSECUR=1`; the database password reaches `docker exec` through the process environment (`MYSQL_PWD`), never as an argument; the demo password is a required variable, not a default. The regression suite covers tokens and passwords in every excerpt it prints, and the smoke test passes the demo password and the signing keys through pipes and the standard input only, never as an argument and never through a file (R-26).
- **Verified:** *suites* — twelve suites and the reminder step ran with these scripts; the regression suite covers tokens and passwords in every excerpt it prints, the four other suites that print an answer cover them on a failure; *read*.

### SEC-19 — Unbounded page number can overflow the offset (Low) — Fixed

- **Now:** page 1–100000, page size 1–100, the offset computed on 64 bits.
- **Verified:** *suites* — 400 outside the bounds, 200 for page 100000.

### SEC-20 — Repository contains an instruction file aimed at AI coding agents (Info) — Mitigated

- **Now:** `server/.github/copilot-instructions.md` describes project conventions only; it is excluded from the images. Anyone who clones the repository should still treat such files as data, not as instructions.
- **Verified:** *read*.

### SEC-21 — Dependency versions (Info) — Mitigated

- **Now:** `Microsoft.Bcl.Cryptography` is pinned to 10.0.16 (the transitive 10.0.2 carries a known high-severity advisory; restore no longer warns), `MySqlConnector` stays pinned to 2.6.2, and Dependabot opens weekly pull requests for NuGet, npm, actions and the base images (`.github/dependabot.yml`). **Not verified:** no advisory database could be consulted during the audit for the rest of the graph; EF Core / Identity 9.0.23, Pomelo 9.0.0 and `Microsoft.IdentityModel.*` 8.x stay on their lines by the project's design (Pomelo has no EF Core 10 release).
- **Verified:** *read* — restore output.

### SEC-22 — Role and permission changes take effect only at the next login; no global authorization fallback (Info) — Mitigated

- **Now:** a role change takes effect within 30 seconds (SEC-11). **Not added:** a global `FallbackPolicy` — every privileged endpoint carries `[Authorize]`, and a fallback would also lock the public catalogues and the health endpoint unless each were marked anonymous.
- **Verified:** *read* — the comparison in the middleware and the attribute on every controller; no suite changes a role.

### SEC-23 — Container hygiene (Info) — Mitigated

- **Now (`deploy/`):** the API listens on loopback inside the container and nginx is the single entry point; API and nginx run as uid 1654 with a writable home, `mysqld` as `mysql`; health checks on `/api/health?complet=true`; the registry-free base verifies every package by checksum and signature. **Not changed:** the base images in `deploy/Dockerfile` are referenced by tag, not by digest — pinning digests needs a registry lookup at build time, and the offline path of this host has none; Dependabot's `docker` ecosystem reports new digests instead. `--log-bin-trust-function-creators=1` stays because the migrations create triggers.
- **Verified:** *package* — process identities and listening sockets.

## Code review findings

| ID | Finding | Status | What was done | Verified |
|---|---|---|---|---|
| CR-1.1 | Cancelling an action strands its enrolments | Fixed | Enrolments become `ANULAT` in the same transaction; volunteers notified; the interval is free again | suites |
| CR-1.2 | Boost parameters are dead configuration | Fixed | Boost percent and validity days are read from `parametru_gamificare`, as are the recognition limit and the rank thresholds | suites, unit |
| CR-1.3 | Retries reuse a dirty DbContext | Fixed | One helper (`Tranzactii.CuReincercareAsync`) runs each write path in a transaction and clears the change tracker between attempts: enrolment, withdrawal, cancellation, moderation, status job, announcements, validation, coordinator request. **Residual (R-32):** a commit whose acknowledgement is lost runs the body again; for an announcement that can mean a duplicate notification | read; suites (no transient error could be provoked) |
| CR-1.4 | Null collections cause 500s | Fixed | `[Required]` on the three validation lists and on `materialeIds`; services are null-safe | suites (400), unit |
| CR-1.5 | State-machine holes | Mitigated | Audit entry, validation and overlap re-check on edit (see SEC-06). Check-in (`PREZENT_NEVALIDAT`, QR) is EPIC 2: the enum value and the columns stay, with a comment | suites |
| CR-1.6 | Calendar dates compared as UTC | Fixed | Offset-less input is read in the application time zone (`App:FusOrar`, default `Europe/Bucharest`); date filters are calendar days | unit, suites |
| CR-1.7 | Reliability index implemented twice with different filters | Fixed | One implementation (`Fiabilitate`) for the progress page and the badge; it also counts a late withdrawal that was followed by a re-enrolment | unit (16 tests) |
| CR-1.8 | Misleading 409 and unwired notifications | Fixed | Only the unique-index violation on (action, volunteer) becomes "already enrolled"; every other save conflict gets a generic 409. Notifications exist for approve, reject, cancel, status transitions and expiry | suites |
| CR-2.1 | Application depends on EF Core and MySQL SQL | Accepted | `GreenLoot.Application` references the provider-agnostic EF Core packages (documented exception): its services compose LINQ queries and `FOR UPDATE` reads through `IGreenLootDbContext`; the provider, the model and the migrations stay in Infrastructure | read |
| CR-2.2 | Rules duplicated between C# and SQL | Mitigated | The recognition limit, the boost and the rank thresholds live in `parametru_gamificare` and are read by the service, the trigger and the view; the trigger and the view remain as a second barrier. The lock reads are still written per service | suites, unit |
| CR-3.1 | Job's locking read has no supporting index | Fixed | `actiune (status, sfarsit)` | upgrade (index created) |
| CR-3.2 | Audit lookup cannot use its index | Fixed | `jurnal_audit (operatie, entitate_id)` | upgrade |
| CR-3.3 | No production migration path; no concurrency tokens | Mitigated | Production path: a one-off bootstrap applies migrations and seeds, the API serves in `Production`; migrations retry while the database starts. Concurrency tokens not added: MySQL has no native row version and the double-award risks are covered by the locks and the unique key (SEC-16) | compose, upgrade |
| CR-4.1 | Layout and response consistency | Accepted | Errors are `ProblemDetails` with the field names as keys; no API versioning was added | read |
| CR-5.1 | Test-data switch in a production service | Fixed | The mock switch and its data are removed from the client | build |
| CR-5.2 | Validation pre-selects everyone as present with full hours | Fixed | The screen starts undecided; present / absent is explicit per row | build; browser check |
| CR-5.3 | Session state not cleared on passive logout | Fixed | One logout function clears the token, the user, the timer and the notification state | build |
| CR-5.4 | Smaller issues | Fixed | Material validator, confirmation dialogs instead of `confirm()`, per-user "seen" state, physics in chunks; see `CHANGELOG.md` | build |
| CR-6.1 | No .NET tests and no CI | Fixed | `server/tests/GreenLoot.Application.Tests`; `.github/workflows/ci.yml` (API, client, image with smoke test) | unit, CI file |
| CR-6.2 | Smoke tests are not reproducible | Fixed | Suites hardened (SEC-18), the runner resets the database between groups, the smoke test runs in CI without manual steps | suites, package |

## Specification: EPIC 1 items that were missing

| Item | Status | What was done |
|---|---|---|
| CF-C08 — announcements to enrolled volunteers | Fixed | `POST /api/actiuni/{id}/anunt` (the action's coordinator, approved actions only): one `ANUNT` notification per enrolled volunteer, journal entry `ANUNT_ACTIUNE`; "Anunță voluntarii" on the action page |
| Notification events for approve / reject / cancel | Fixed | `ACTIUNE_APROBATA`, `ACTIUNE_RESPINSA` (with the reason), `ACTIUNE_ANULATA`, `ACTIUNE_DESFASURATA`, `ACTIUNE_NEVALIDATA`, `CERERE_APROBATA`, `CERERE_RESPINSA`, `INSCRIERE_CONFIRMATA`, `ACTIUNE_MODIFICATA`; the bell renders every type |
| 24-hour reminder (CF-V10) | Fixed | The status job reminds enrolled volunteers once per approved action starting within 24 hours; the journal keeps the marker, so no schema change was needed |
| Direct publication for "Păzitor al pădurii" (CF-A02) | Fixed | A coordinator of that rank creates actions directly as `APROBATĂ`; journal entries `PROPUNERE_ACTIUNE` and `PUBLICARE_DIRECTA_ACTIUNE` |
| CF-V02 — material and free-spots filters | Fixed | `material` and `doarLocuriLibere` on `GET /api/actiuni`, combinable with the other filters and kept in the URL |
| CF-V17 — CSV export of the history | Fixed | `GET /api/eu/istoric/export` and an "Exportă CSV" button on the history page |
| "Coordonatori apreciați în regiunea ta" (W02) | Fixed | `GET /api/coordonatori-apreciati`: the first three eligible coordinators (Silvicultor or Păzitor al pădurii) of the volunteer's region by score; shown on the main page |
| Stored procedures `valideaza_actiune` / `anuleaza_puncte` | Accepted | The rules live in the application layer (Report 7); the triggers and the views are the second barrier and read the same parameters |
| Enrolment triggers for spots / overlap | Accepted | Enforced in the application inside one transaction with `FOR UPDATE` (equivalent behaviour); documented here and in the README's decisions table |

## Found during the remediation

| ID | Finding | Status | What was done |
|---|---|---|---|
| R-1 | Angular's production build inlines one `<script>` into `index.html`; under `script-src 'self'` the browser blocks it and the stylesheet never activates | Fixed | Critical-CSS inlining is off; the built page has no inline script or style. An earlier CSP check of the baseline reported "no violations" because it looked for blocked resources, not for a blocked inline script |
| R-2 | In `compose.yml` the bootstrap command was appended to the image's entry point and never ran | Fixed | `deploy/scripts/greenloot-bootstrap.sh` ships in the `api` image; `compose.yml` gives it as the entry point of the bootstrap container (the image's own entry point is unchanged) |
| R-3 | The plain API image had no `curl` for its health check and no writable home for uid 1654 | Fixed | `curl` is installed when the base has `apt-get` and must exist otherwise; `/home/app` is created and owned |
| R-4 | The images carried `appsettings.Development.json` | Fixed | Deleted in both image targets |
| R-5 | After the code fix the published demo password was still in the README, the `.http` file and the suites' defaults | Fixed | Removed; `PAROLA_DEMO` is required |
| R-6 | EF Core logged every SQL command at `Information` by default, which would fill a production log | Fixed | `Microsoft.EntityFrameworkCore: Warning` in `appsettings.json`; `Information` only in the Development file |
| R-7 | Three scenario suites asserted the old behaviour (page size 50, enrolment stays `INSCRIS` after cancellation, six field errors in one response) and one discovered the wrong route | Fixed | Expectations updated to the fixed behaviour; route discovery prefers the shortest path |
| R-8 | The test package found five defects in other packages while writing tests (empty material list accepted by the annotations, widened columns without a migration, client title limit 120, two rules without a pure function, a vulnerable transitive package) | Mitigated | Fixed by their owners except the two pure functions (level lookup, coordinator rank in SQL): the tests restate those rules against the documented values |
| R-9 | The lockout itself tells an attacker that an account exists (423 versus 401) | Mitigated | Kept by design — see SEC-13 |
| R-10 | nginx's login throttle was keyed by the client-supplied `X-Forwarded-For`: a client sending a new value with every request got a new budget each time (the application's own limiter was not affected) | Fixed | nginx uses the peer address, and takes the visitor's address from `X-Forwarded-For` only when the request came from a trusted front proxy (`TRUSTED_PROXY_CIDRS` / `GREENLOOT_TRUSTED_PROXIES`) |
| R-11 | The smoke test still defaulted to the published demo password, and the CI workflow read the password from the secrets file in a format the entrypoint no longer writes | Fixed | No default (read from the container, or required); the workflow relies on the script. An earlier "nothing left" check had looked at tracked files only — the whole tree is now searched, and no file in the tree holds the value (the smoke test keeps only its fingerprint) |
| R-12 | The lockout and the change-password throttle counted an attempt *after* the password check, and each count was a read-increment-write whose parallel updates cancelled each other: passwords sent in parallel for one account were all checked, a burst counted as one failure (found independently by the second security review and the second code review) | Fixed | The attempt is reserved under a row lock before the password is checked (`IncercariAutentificare.RezervaAsync`); the same ten-at-once check exists for the change-password endpoint. Checked by `tests/audit-remediere.mjs` |
| R-13 | A list of more than one trusted front proxy made nginx refuse its configuration: a `geo` entry takes one address, and the list was substituted as it was (introduced by R-10) | Fixed | `deploy/scripts/nginx-trusted-proxies.sh` writes one entry per CIDR at start-up, in both images; a value that is not a CIDR stops the start with a message, and the all-in-one entrypoint checks the whole configuration before the bootstrap. Checked: the default rendering in the package checks; a list of two proxies and the refusal of a value that is not a CIDR in the deployment checks made for this remediation (outside the repository), and by reading. R-43 says how the refusal itself broke once |
| R-14 | nginx's login throttle sat on an exact location, so `/api/auth/autentificare/` skipped it (the application's limiter did not) | Fixed | The path is matched by a regular expression, with or without the slash and in any letter case |
| R-15 | Announcements had no limit: one coordinator could push any number of them, each to every enrolled volunteer | Fixed | `RateLimit:AnunturiPeMinut` (10 per minute and client address) and 20 per action per 24 hours (checked under the action's row lock). The per-minute limit is checked by the suite; the per-action cap was established by reading |
| R-16 | `appsettings.Development.json` was deleted in a later layer of the images, which left it in the layers below (R-4 was incomplete) | Fixed | Removed in the publish stage itself and by `build-host-artifacts.sh`; the smoke test checks the file is absent in the container |
| R-17 | Only `deploy/.env` was excluded from the build context; a `server/.env` would have entered it | Fixed | `deploy/Dockerfile.dockerignore` excludes every `.env` |
| R-18 | The seeders would still have accepted the once-published password if an operator typed it into `Demo:Parola` (SEC-02) | Fixed | Refused by SHA-256 fingerprint, like the published JWT key; the smoke test checks the same fingerprint of the configured password, and the published value is now written nowhere in the tree |
| R-19 | The per-address limits counted an IPv6 address in full: a visitor with a /64 could change address on every request and get a new budget each time | Fixed | The /64 prefix is the key. Not exercised at runtime (no IPv6 on the test hosts); established by reading |
| R-20 | The dummy hash that hides whether an address has an account was computed on every request, although SEC-13 described it as computed once | Fixed | Computed once per process; the text of SEC-13 now says what is true |
| R-21 | The login request had no maximum length for the e-mail, and three comments said the opposite of what the code does about password lengths | Fixed | `[MaxLength(256)]` on the e-mail (the column holds 256); the password keeps no cap on purpose; comments corrected. Unit tests: 128 accepted and 129 refused on registration, coordinator request and change-password; 256 accepted and 257 refused on the login e-mail |
| R-22 | A failed login left no trace in the log | Fixed | A warning per failed login and one per lockout, with the account id only (never the e-mail or the password) |
| R-23 | In the all-in-one image mysqld listened on every interface of the container, and the readiness check passed the root password on a command line (SEC-08 and SEC-23 said more than was true) | Fixed | `--bind-address` defaults to `127.0.0.1` (`MYSQL_BIND_ADDRESS`); the readiness check is a passwordless `mysqladmin ping`. Checked in the container by the smoke test: the bind address and the command line of mysqld; the readiness check itself was read |
| R-24 | The generated credentials file was owned by the `mysql` account and read by root at every start: whoever ran as `mysql` could put shell code into it | Fixed | `root:root`, mode 600; the smoke test checks owner and mode |
| R-25 | `deploy/compose.yml` demanded `Demo__Parola` even with `DEMO_SEED=false`, the documented way to start with an empty database; a comment still named the variable `DEMO_PASSWORD` | Fixed | The variable is optional there (`${Demo__Parola:-}`); without it the bootstrap still refuses to create demo accounts when demo data is requested; the comment names `Demo__Parola` |
| R-26 | Secrets in the test tooling: a session token was printed into a suite log, and the smoke test passed the demo password and the signing keys as process arguments, where every process of the host can read them | Fixed | The suite covers tokens and passwords in every excerpt; the smoke test passes them through pipes and the standard input only — no command line, no temporary file; the old log was redacted |
| R-27 | On a fresh database the bell opened with unread notifications dated "now" about validations that happened months before | Fixed | The two seeding validators date these notifications to the validation and mark them read. Checked by the suite on the fresh seed |
| R-28 | No test pinned SEC-15's late-withdrawal rule or the 128-character caps: all reliability tests passed unchanged on the old rule | Fixed | Two reliability tests that only the new rule passes (0.8 and 0.5), and the boundary tests of R-21 |
| R-29 | Defects in the regression suite itself: a slug typed into the suite instead of read from the row, the `Server` header looked up in the response body, a status-only assertion that the old build also passed, and one expected CSV row whose numbers did not add up | Fixed | Slug read from the row, headers checked in the headers, the error field asserted, the row corrected |
| R-30 | On an existing data directory a `Jwt__Cheie` from the environment was ignored without a word | Mitigated | The start says so for each credential that differs (without values) and the deploy guide states it. By design an existing instance keeps the key and the credentials it started with; the limitation stays |
| R-31 | A "Păzitor al pădurii" publishes without moderation, and the rank follows validated actions and feedback, so two coordinating accounts could raise each other | Accepted | The rule is the design report's. A minimum of distinct volunteers, or moderation of the first direct publications, is a product decision for the team |
| R-32 | The transaction helper runs the whole body again when a transient failure follows a commit whose acknowledgement was lost; for an announcement that can duplicate notifications | Accepted | It needs a lost acknowledgement after a successful commit. Idempotency keys per request would need a new table; proposed for the team, not added here |
| R-33 | The CSV export is semicolon-separated for Romanian Excel, but wrote the hours with a decimal point, which those regional settings read as a thousands separator (`5.7` became 57) | Fixed | The hours column is written with a decimal comma, in quotes (`"5,7"`), as the page shows it; integers stay invariant. Unit tests and the suite's exact rows updated |
| R-34 | The list of appreciated coordinators returned each coordinator's account id, an internal identifier that the action detail hides | Fixed | Removed from the response; the client tracks the list by position |
| R-35 | The request behind "Coordonatori apreciați" outlived its component (a login or logout while the page was open) | Fixed | Tied to the component's lifetime, like the export |
| R-36 | The date in the CSV file name was formatted with the server's culture; a non-Gregorian calendar would have put another year in it | Fixed | Invariant culture, like the dates in the rows |
| R-37 | A material id written by hand in the address (`1.5`, `-1`, a very long number) reached the server and its 400 replaced the whole list | Fixed | The client accepts positive integers only; everything else is treated as absent |
| R-38 | Model-binding errors (a value that is not a number, a missing field) were the framework's English defaults among Romanian messages | Fixed | Romanian messages for all eleven cases; the suite checks one of them |
| R-39 | `regiuneId` and `orasId` accepted 0 and negative values while `material` refused them | Fixed | `[Range]` on both; the suite checks both |
| R-40 | In the all-in-one image MySQL's X protocol (port 33060) still listened on every interface of the container after R-23: its listener has an address setting of its own, which `--bind-address` does not cover (seen in the listener list of the smoke test on the rebuilt image) | Fixed | The X protocol is not started (`--mysqlx=OFF`); nothing in the project uses it. The smoke test checks that nothing listens on 33060 |
| R-41 | The Romanian message for a value that cannot be bound named the field instead of the rejected value (`Valoarea „Material” nu este validă` for `material=abc`): the two parameters of the framework's message accessor had been taken in the wrong order. A defect of the R-38 change, found by the regression suite once it ran against the rebuilt image | Fixed | Parameter order corrected; the suite asserts the rejected value in the message |
| R-42 | `GET /api/coordonatori-apreciati` threw `NullReferenceException` (HTTP 500) whenever the result was non-empty: `ToDictionaryAsync(p => p.UtilizatorId, p => p.Institutie.Denumire)` evaluated the element selector in memory on `ProfilCoordonator` rows fetched without `Include`, so `p.Institutie` was always null. Found by the regression suite once it ran to completion on the rebuilt image | Fixed | Projected `{ UtilizatorId, Denumire }` through `.Select(...)` before `ToDictionaryAsync` so EF translates the LEFT JOIN in SQL and handles missing institutions safely; the regression suite checks the non-empty response for both regions |
| R-43 | An invalid `TRUSTED_PROXY_CIDRS` no longer stopped the start of the all-in-one image: the message was printed and the start went on (MySQL and the API started; nginx was never checked). Introduced after R-13 by a one-line cosmetic edit: bash does not act on `set -e` inside a function that is the left side of an *or* list, so the status of the function became the one of its last command. Found by the verification of the rebuilt images | Fixed | Every step of `render_nginx` reports its own failure; proven on the same image: the earlier entry point keeps running, the corrected one exits 1 at once |
| R-44 | In the hardened deployment every icon was drawn as its English name („place”, „event”, „view_list”): the self-hosted Material Symbols font (SEC-17) came without the class rule that applies it, which the stylesheet from Google used to carry. Introduced by the remediation; found by the browser walk-through, as neither the unit tests nor the smoke test look at the page | Fixed | The rule is in `styles.scss`; on the corrected build the walk-through shows the icons as glyphs, with the font loaded from the application |
| R-45 | The date picker's buttons were named in English for screen readers („Open calendar”, „Previous month”, „Choose month and year”): upstream behaviour, the locale gives only the names of months and days. Found by the walk-through | Fixed | `SelectorDateRo` gives the thirteen names in Romanian, provided with the date adapter; a unit test asserts them |
| R-46 | The period field of the action list cut the dates („10.01.2 – 11.01.2”) and the clear button overlapped them; the same markup and width upstream. Found by the walk-through | Fixed | Above 480 px the field has a basis of 340 px; on phones it keeps the whole row |
| R-47 | The notification bell's panel (EPIC 1) clipped its messages and showed a horizontal scrollbar at every width: the library caps a menu panel at 280 px, and the panel opens above the page, outside the component, where its own styles do not reach it. Found by the walk-through | Fixed | A global rule gives the panel 360 to 420 px, never wider than the viewport minus 16 px; the messages wrap |
| R-48 | The API build stage of `deploy/Dockerfile` copied the sources to the wrong place: `COPY server/ ./` under `WORKDIR /src` put the server's contents straight into `/src`, while the project files copied before and the publish command live under `/src/server`. Inside the build no source reached the compiler: the API had no entry point (CS5001) and the three libraries built without theirs, so a plain `docker build -f deploy/Dockerfile .` produced no image. The verification on the working machine could not see it: there the chain replaces this stage with artifacts compiled on the machine, so that the build needs no registry access. Found by the first run of the workflow on the fork | Fixed | The sources are copied to `/src/server`. The next run of the workflow published the API inside the build and, after the next fix, built the all-in-one image; on the machine all three targets were built through the Dockerfile's own stages |
| R-49 | The runtime-base stage of the same Dockerfile handed `microdnf` two addresses for the packages that define the repositories. The `microdnf` of the base image takes a package name or a file, not an address („No package matches”), and the address of nginx's package was wrong anyway (404). Invisible to the working machine for the same reason: it replaces this stage with the image built from checksum-pinned packages. Found by the second run of the workflow | Fixed | The stage writes the two definitions as their packages would install them, with the signing keys that dnf checks; the architecture comes from rpm. Built through this stage on the machine and in the third run of the workflow |
| R-50 | The smoke test counted a request that got no answer as a failed check: on a loaded machine one request of a compose run passed its 30-second limit between checks that passed, and the same stack passed twice on the idle machine | Fixed | A request that gets no answer in time is sent once more and a second silence is reported with curl's exit status; the readiness loop keeps asking once. Exercised against three local test servers |
| R-51 | After publishing from the validation screen, a stale line („Fără decizie…”) stays on the page behind the confirmation dialog until the next submit. Seen in the browser walk-through; nothing is affected but the look | Accepted | Left as it is at the end of the remediation: the line is replaced at the next submit. A candidate for the team's next round |
| R-52 | An installation started with an empty database (`DEMO_SEED=false`, a documented way to start) had no technical account `SISTEM`, because only the demo data created it. The status job writes as that account, so it failed at every run (`Lipsește contul SISTEM`) and no action could change status. Found by the restart checks of the release run: the API had written the failure right after the start | Fixed | The migrations create the account when it is missing, in any installation (`ContTehnic.AsiguraAsync`, called from the migration step); the demo data asks for it instead of creating it. Verified on a stack without demo data: exactly one `SISTEM` account, and no such failure in the log |
| R-53 | The in-container helper of the smoke test passed the container's script in double quotes, so the host expanded the container's status variables itself: under `set -u` every first attempt died with „unbound variable” (nine lines in every smoke log), the second ran, and the status logic the comment describes never ran in the container. The checks still passed, on real data. Found by the independent review of this log | Fixed | The script is quoted so that the host expands the command only; verified on the release image: 58 of 58 and no such line |
| R-54 | On the moderation page, the buttons of the page behind a dialog are disabled while the approval confirmation is open and stay enabled while the rejection dialog (the reason) is open. Cosmetic: the dialog is modal, and its backdrop and its focus trap make the page behind it unreachable. Seen in the walk-through of the release image (entry 7) | Accepted | Not changed in this release. The two approval flows mark the page as busy before the confirmation opens; the two rejection flows do so only when the reason was given and the request is sent. Making them alike is a small change in the client, in a flow that no automated test drives in the page: left for a follow-up with a check of its own |

## Deliberately not changed

- E-mail: nothing is sent. Registration does not verify the address, notifications are in-app only, the coordinator reminders at 3 and 6 days do not exist (SEC-12; the scenario document defers e-mail).
- Token lifetime and revocation (SEC-07), the global authorization fallback (SEC-22), the consent version and the e-mail addresses on the validation list (SEC-17).
- Check-in with QR codes, the administrator's user list, account deletion, team rankings, photos: EPIC 2 by the scenario document.
- Optimistic concurrency tokens on actions and profiles (CR-3.3).
- The first administrator of an installation started with an empty database (`DEMO_SEED=false`): the application creates none, and none can be created from the application, because a coordinator request needs an administrator's approval. Until the team decides how that account is provisioned, the mode serves development and tests, not a real installation.

## Verification log

Everything below was run on 2026-12-15 and 2026-12-16 on one Windows machine (Docker Desktop, .NET SDK 10.0.300) against the tree of branch `fix/audit-epic1` — upstream `9965a5c` plus this remediation — unless a line says otherwise. The harness is kept outside the repository. Each run writes a log; the logs stay with the harness. The suite run and the chain print the image id of the container they talk to. The entries say what passed, what failed and what was not run.

### 1. Build and unit tests

Snapshot of the code taken on 2026-12-16 at 11:28 (the code of the first four commits of the branch):

- `dotnet build` of the whole solution in Release, tests included: 0 warnings, 0 errors.
- Unit tests of the server: 312 passed, none failed, none skipped. The API job of the workflow, which ran the same tests on a clean machine, passed in all three of its runs.
- Client: production build with an initial bundle of 514.08 kB (budget 515 kB); 120 unit tests in 17 files passed on the machine, and the client job of the workflow passed.
- Three images (api, web, all-in-one) built in 13 seconds from artifacts compiled on the machine and from the runtime base made of checksum-pinned packages, without a registry (`greenloot-base:local`, made by `fetch-runtime-packages.sh`).

### 2. Scenario suites against the API image (11:31–11:38)

| Suite | Passed | Failed | Skipped |
|---|---|---|---|
| `api-smoke.mjs` | 47 | 0 | 2 |
| `sp2-progres.mjs` | 14 | 0 | 0 |
| `sp2-moderare.mjs` | 49 | 0 | 2 |
| `sp2-panou-coordonator.mjs` | 37 | 0 | 1 |
| `sp2-flux.mjs` | 70 | 0 | 0 |
| `cont-setari.mjs` | 33 | 0 | 0 |
| `sp3-clasamente.mjs` | 23 | 0 | 0 |
| `sp3-feedback.mjs` | 11 | 0 | 1 |
| `sp3-harta-actiuni.mjs` | 25 | 0 | 0 |
| `sp3-harta-regiuni.mjs` | 20 | 0 | 0 |
| `sp3-istoric-boost.mjs` | 21 | 0 | 1 |
| `sp3-scor-coordonator.mjs` | 41 | 0 | 0 |
| `audit-remediere.mjs` | 144 | 0 | 0 |
| `audit-remediere.mjs`, reminder step (after a restart of the API) | 3 | 0 | 0 |

535 passed, none failed. The seven skipped steps are named with their reason in each suite's log (entry 12 lists them). The stack was brought up with the image under test and its image id was printed before the first request.

### 3. Compose topology (11:39–11:44)

- Through nginx: `/`, `/index.html`, `/api/health` and `/api/regiuni` answer 200; `/scalar/v1` and `/openapi/v1.json` answer 404.
- Security headers on the index: `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, `Strict-Transport-Security`, `Content-Security-Policy`.
- Trusted front proxies of the login throttle: none by default; a list of two is rendered as two entries and accepted by nginx; a value that is not a CIDR is refused with a message.
- Fifteen requests with fifteen forged `X-Forwarded-For` values share one bucket (10 answered 400, 5 answered 429); behind a trusted proxy one supplied address is limited and another is not.
- The API log holds no SQL command line and no password or key; failed logins are written with the account id only.
- The login path with a trailing slash is throttled like the other one.
- The smoke test through the compose front end passed 44 checks and failed one: entry 6.

### 4. All-in-one image (11:44–11:48)

- The smoke test with the in-container checks: 58 passed, none failed.
- The start log shows the nginx configuration checked before the bootstrap begins.
- The secrets file is `600 root:root`; the generated demo password (21 characters) is neither in the container log nor in its configuration.
- A list of two trusted proxies is rendered, passes the check and the start continues; an invalid list stops the start at once with a message (exit status 1) — the refusal that R-43 had broken.

### 5. What that run did not finish

The session that ran the chain was restarted at 11:48. On the all-in-one image the login path with a trailing slash and the last health check were not run, and the restart checks were not run on this snapshot.

### 6. A check that failed once

In the compose run one request got no answer within its 30-second limit (`GET /api/eu/progres (volunteer) -> 000`), between checks that passed; before the smoke test, the trusted-proxy check had needed 18 seconds for 15 requests. Brought up again on the idle machine, at 15:35 and at 16:18, the same stack was ready in 53 and 37 seconds, the first call of that endpoint answered in 0.39 s and in 0.20 s, and the same smoke test passed 44 of 44, in 8 and in 7 seconds; both logs are kept. (A first re-run at 15:30 had given the same result; its log was overwritten by the second.) The all-in-one image passed the same check at 11:45 and at 15:38. It was not reproduced: the request most likely ran into its limit on a machine that was busy at that moment (the load itself was not measured).

What changed (R-50): the smoke test sends once more a request that gets no answer in time and reports a second silence with curl's exit status; the readiness loop keeps asking once. Exercised against three local test servers — a refused connection is not sent again; a first request that is given up is followed by a second one whose answer counts (200 after 45 s); no answer twice is reported as such — and the unchanged path still passes 58 of 58.

### 7. Walk-through in a browser

The in-app browser of the working machine against the all-in-one container `greenloot-walk` (the server of the previous snapshot and the final client build), on 2026-12-16. Eleven points passed. The screenshots kept with the harness show part of them; the others were read from the page at the time and are recorded here only: the date picker's buttons are named in Romanian and a period filter applies; the phone menu opens and the bell sits in the top bar; the bell lists the notifications and „Marchează toate ca citite” empties the badge; the action form refuses an empty title, a description that is too short, durations of 0.5 and 25 and no material, and a valid submit by a new coordinator ends in „Acțiunea a fost trimisă spre aprobare.”; the validation screen pre-selects nobody, refuses to publish while a row has no decision and ends in „Acțiunea a fost validată.”; the announcement dialog counts the enrolled volunteers and the volunteer's bell shows the announcement; a withdrawal less than 24 hours before the start asks for confirmation and its message stays longer; a 129-character password and the change-password throttle get their Romanian messages; the container fills bottle by bottle, shown once per user; the history exports as CSV with a byte-order mark; „Coordonatori apreciați” shows nothing for a volunteer and one card for a coordinator.

Seven points were not executed then, because the pane of the in-app browser stopped delivering input: the message of a direct publication by a coordinator ranked „Păzitor al pădurii”, the moderation dialogs and the lockout and rate-limit texts in the page; the map tiles, `/?pagina=0`, the filter links of the action list and the return to an action after signing in. They were executed later the same day, on the all-in-one container `greenloot-final` of the release image (entry 14).

Three of them in the in-app browser again, with real clicks: `/?pagina=0` shows the first page, with „Pagina anterioară” disabled; the filter „Doar cu locuri libere” is a link — the address becomes `/?locuriLibere=1` and the list 7 actions of 8 — and Back, Forward and the link opened directly give the same state; „Mă înscriu” on an action while signed out leads to the sign-in form with a return address, and after signing in the visitor is back on that action.

The other four in a browser apart — Edge in headless mode, with a profile directory of its own and never the profile of the owner — because the pane of the in-app browser was hidden at that moment. A hidden page draws no frame and never runs its idle callback, and the map view of the action list loads „when idle”: it could not be made to appear there. That was checked before the application was blamed: the built bundle takes the browser's idle scheduler once, when its scheduler is made, so a late replacement reaches nothing; and the page showed no error and made no request. There, with real mouse events and typed text: the map view shows 15 of 15 tiles from `tile.openstreetmap.org`, with the attribution and 7 markers; Andrei Stan („Păzitor al pădurii”, 88 points), after „Trimite spre aprobare”, sees „Acțiunea a fost publicată direct, fără moderare.” and the action on the panel as „Aprobată”; on the moderation page „Aprobă” and „Respinge” open a dialog each, for a coordinator request and for a proposed action — the confirmation says what the approval does, the rejection asks for a reason of at most 500 characters — and „Renunță” closes them with nothing decided; on the sign-in form, after five wrong passwords the sixth is refused with „Contul este blocat temporar, după prea multe încercări eșuate. Reîncearcă în maximum 10 min.”, and while the address is limited the page says „Ai trimis prea multe cereri. Așteaptă un minut, apoi încearcă din nou.” (the 22nd request of a burst is the first limited one). The demo password came from the container through a helper on the loopback address and was never written. The screenshots are kept with the harness: `c12_map_tiles`, `c5c_direct_publication`, `c8_dialog_aprob`, `c8_dialog_respinge`, `c8b_propuse_aproba`, `c8b_propuse_respinge`, `c9_lockout_message` and `c9_rate_limit_message`.

The walk-through found R-44 to R-47, R-51 and R-54.

### 8. Three reviews of the remediation itself

Three independent reviews were made of the remediation and applied before the first commit (the reports were not kept as files: what they found is listed here, and what was applied is in the commits). The documentation against the behaviour (15 corrections and a list of settings that were true but written nowhere) and the register against the code (the summary table had counted wrong and nine „Verified” lines claimed more than the checks assert) changed documentation only. A narrow review of the smoke test and the deployment scripts (a helper that treated every non-zero status as a failed round trip, a probe whose status depended on the order of processes, checks that passed on nothing, `python3`) changed code, and the runs above were made after it.

### 9. The workflow on the fork

The workflow runs on the fork through a pull request whose base is the audit baseline: `workflow_dispatch` only knows a workflow that exists on the default branch, and the fork's `main` has none. Until the fixes below it was the only place where the Dockerfile's own stages ran: on the working machine the chain replaces them, for the reason given at R-48.

| Run | Commit | API | Client | Image and smoke test |
|---|---|---|---|---|
| 1 | `dd35550` | passed | passed | failed after 41 s: no entry point in the API (R-48) |
| 2 | `83c555c` | passed | passed | failed after 1 min 03 s: `microdnf` refused the addresses (R-49) |
| 3 | `ca0977b` | passed, 312 unit tests | passed | passed in 2 min 29 s; smoke test 57 of 57 |
| 4 | `eb26942` | passed, 312 unit tests | passed | passed in 2 min 35 s; smoke test 57 of 57 |
| 5 | `0463613` | passed, 312 unit tests | passed, 120 unit tests | passed in 2 min 10 s; smoke test 57 of 57 |

The smoke test of the workflow counts 57 and not 58 because its forged-token check needs the old key or the upstream history, which a shallow checkout has not; it is reported as skipped.

After the two fixes the same recipe was run on the machine: the three targets built through their own stages — client and API compiled inside the build, runtime base installed from the package repositories — and the smoke test passed 58 of 58 on the all-in-one result.

### 10. Secret scan of the tree

The scanner compared every file that could be committed (411 at the time, before the commit) with the two values that upstream made public. The demo password that the README published: no occurrence here; 32 in 13 files in upstream `9965a5c` and 36 in 15 files in its newer `main`. The old JWT key: no occurrence. The other literals that the scanner compares, because they sit on the same README lines as the word for password, are addresses of demo accounts. No file has a name that looks like a credential file. The lines it lists for a manual look are names of keys in local storage and of form fields, code that generates a random secret, and two development constants of upstream: the password of the local connection string in `appsettings.Development.json` and the placeholders of `deploy/.env.example`.

### 11. What went wrong, and who found it

- R-41 and R-42 were found by the regression suite once it ran against the rebuilt image; R-43 by the chain's own refusal check (a one-line edit made an entry point ignore a refusal); R-44 to R-47 and R-51 by the walk-through in a browser; R-48 and R-49 by the workflow on a clean machine; R-50 by the chain under load.
- R-52 by the restart checks of the first release run, on a stack without demo data; R-53 by the independent review of this log, from nine error lines in every smoke log.
- The restart checks themselves were wrong three times before they were right (entry 14): seven failed checks of the first release run and of a rehearsal came from the check script. They were found by the assistant that wrote it, one at a time, by running each piece on its own and by comparing the stored demo password with its hash before the application was blamed.
- One unit test written for the limit of the e-mail length was itself wrong (257 characters instead of 256) and stopped the chain once (its log was overwritten by the next run); it was corrected before the first commit.
- Two values were printed once into the working transcript of the assistant that ran the remediation: a raw page snapshot showed the demo password that the walk-through container had generated, and a command that listed the keys in the browser's storage showed the first 80 characters of a session token of a local container. Both containers listen on the loopback address only, are throwaway and are destroyed at teardown.

### 12. Not verified

- The limit key for an IPv6 visitor (its /64 network): no IPv6 client was available.
- The cap of 20 announcements per action per 24 hours on a running instance: the configuration is unit-tested and the per-minute limit is driven by the regression suite; the per-action cap was not reached.
- Starting from Visual Studio with F5 (user secrets): the settings and the identifier of the secret store were read; the flow was not run.
- The decisions of the moderation page in the page: their dialogs were opened and closed, nothing was decided there (the decisions are driven by the suites at the level of the API).
- Seven steps that the suites skip on the demo data: the last free place taken by two accounts (no future action with exactly one free place); a coordinator refused with 403 (the suites are not given a coordinator's credentials); the rejection of an action with a reason; the approval and the cancellation of an action that has already started; the evaluation with experience points and score (Ana has no action left to evaluate); and Ana's boost.
- The restart checks on the snapshot of entries 1 to 4 (entry 5); they were run on the release image instead (entry 14).
- The eight commits that upstream added after the baseline (entry 13).

### 13. Upstream moved on during the remediation

While the remediation ran, the `main` of the upstream repository moved from `9965a5c` to `f52d370`: eight commits on 2026-12-15 between 19:14 and 22:34 — notifications and e-mails for moderation, actions and the background job (with Mailpit for development), demo data for the EPIC 1 review, and two suites for the notifications. 28 files, 2050 lines added and 690 removed.

This branch is built on `9965a5c` and was not merged with them. A dry run of the merge lists 14 files in conflict: `Program.cs`, `appsettings.json`, the status job and its interface, the moderation, enrolment, coordinator-panel and action services, the audit operations, the notification entity, the three files of demo data and `server/docker-compose.yml`. Both lines implemented notifications for EPIC 1. Those eight commits were not audited either; what was checked is that their settings and compose files hold no credential and that the published demo password is still in 15 files there. Whether and how the two lines are brought together is a decision for the team.

### 14. The release run (17:32–17:46)

The release is commit `0463613`, the branch with the fixes up to R-53, as the image `prekzursil/greenloot:04636137`: image `d425e56219be`, made on 2026-12-16 at 15:32:46 UTC, 1,495,127,948 bytes, for `linux/amd64`; its revision label is the commit and its source label is the upstream repository. The tree was taken with `git archive` of the commit (411 files). As at R-48, the stages of the Dockerfile that compile were replaced on the working machine by artifacts built there; the Dockerfile's own stages ran in the workflow, in run 5 of entry 9. The 110 files of the client in the image are identical, by SHA-256, to the final client build and to the image of the previous commit.

- Smoke test on the release image, before anything else: 57 of 57 (the forged-token check is skipped there for the reason given in entry 9).
- Scenario suites against the API image (`f5262a605dca`, 17:33–17:38): 535 passed and 7 skipped, the same numbers as in entry 2, and 3 more with the reminder step.
- Compose topology (17:38–17:42): every check, with the smoke test at 45 of 45.
- All-in-one image (17:42–17:45): every check, with the smoke test at 58 of 58. Neither smoke log has an „unbound variable” line any more (R-53).
- Restart checks (17:45–17:46), 15 of 15. The same data directory started again with other credentials in the environment: the stored demo password logs in before the restart; the instance comes up healthy; the start says of both credentials that the value from the environment is ignored, and no value is in the log; a token issued before the restart is still accepted, one signed with the environment's key is refused, and one signed with the stored key by the same helper is accepted (the control that gives the refusal its meaning); the stored demo password still logs in. A compose stack with `DEMO_SEED=false` and no demo password: it becomes healthy, the administrator's address does not log in (`401`, with the application's message), there is no action, the technical account exists (one row), and the status job writes no failure (R-52).

**How the restart checks were wrong before they were right.** The first release chain, on `eb26942` (16:33–16:48), ended with two failed restart checks, and a rehearsal on the next commit with five; none of the seven was a defect of the application. They came from the check script, one behind another: the login helper read the password from a here-string, which ends with a newline, and sent it with the newline attached, so the application answered — rightly — that the password was wrong; the reader split the answer at blanks and took the word „HTTP” of the error line for a token, so a refused login passed for a successful one; and the stack without demo data was not rebuilt, so it started with images that were eight hours old. The rewritten reader then had faults of its own, each found by running the piece on its own: an invalid `printf` format, the escapes of Python quoted inside the shell, lines ending with a carriage return on Windows (not empty for a test), and the path of the helper under `MSYS_NO_PATHCONV`. Before the application was blamed, the stored demo password was compared with its hash in the database, offline: they matched. The helpers are now a Python file of their own with a self-test that the script runs first and stops on when it fails.

**Registry.** The image was pushed to Docker Hub as `prekzursil/greenloot:04636137` and as `prekzursil/greenloot:latest`; on the registry both resolve to the manifest `sha256:d425e56219be464cd8e2c7b08b2847c8b0a07dd3c890464b42fd0c683c8485e7` (pushed once, without a retry, at 17:49). Until then `latest` was the image of the baseline `9965a5c`, the one with the findings of the audit; its tag is still on the registry, and whether it stays is for the owner to decide.

**Cloud sandbox.** A sandbox was made from the pushed tag (`sbx_001m9zrs1wvw6xn6df482h2jg75`, 2 processors, 4 GiB, 24 hours), with port 8080 published. Its demo password was generated at the first start and read only inside the sandbox. The smoke test of the release snapshot, sent from the working machine to the public address, passed 44 of 44: the two checks of the forged token are skipped there, having no container to read the key from. The day before, on a public address of its own, the image of the baseline had passed 8 of 28.

**Browser.** The seven points that entry 7 had left open were executed on the release container; one cosmetic observation came out of them (R-54).
