# Changelog

Notable changes to GreenLoot. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the versions follow the course sprints.

## [Unreleased] - 2026-12-16

This release is the result of a security audit and a code review of the Sprint 3 state (`9965a5c`), a specification check against the design report and the demo scenario document, and the remediation of their findings. Every finding, its fix and its verification are listed in [docs/security.md](docs/security.md).

### Before you run it

- **Local development:** two values are no longer in the repository and the API refuses to start without them. Set them once, in user secrets (README, step 4): `Jwt:Cheie` (at least 64 random characters) and `Demo:Parola` (the password of the demo accounts; there is no default any more).
- **Recreate the local database** (`docker compose down -v` in `server/`): the demo data were realigned with the scenario document, and the points ledger of an existing database cannot be rewritten.
- **Existing deployments** need `Jwt__Cheie`; `appsettings.Development.json` no longer carries a key.
- The API scenario suites need `PAROLA_DEMO` (the demo password) and no longer have a default for it.

### Added

- Container packaging in `deploy/`: an all-in-one image (MySQL 8.4 + API + nginx on port 8080) for demos and sandboxes, a multi-service `compose.yml` (`db`, `bootstrap`, `api`, `web`), a hardened nginx configuration, and scripts for constrained networks (`build-host-artifacts.sh`, `fetch-runtime-packages.sh`, pinned `Dockerfile.runtime-base`). Per-instance random credentials; no password in the image.
- `GET /api/health` and `GET /api/health?complet=true`.
- Automated tests: `server/tests/GreenLoot.Application.Tests` (xUnit) and Angular specs for the services and components that were changed.
- Continuous integration (`.github/workflows/ci.yml`: API build and unit tests, client build and unit tests, image with smoke test) and Dependabot for NuGet, npm, actions and base images.
- EPIC 1 items that were missing:
  - announcements to the volunteers of an action (`POST /api/actiuni/{id}/anunt`, "Anunță voluntarii" on the action page);
  - notifications when an action or a coordinator request is approved or rejected, when an action is cancelled, rescheduled or ends, when it is not validated in time, and a confirmation on enrolment; the bell renders every type;
  - the reminder 24 hours before an action starts;
  - direct publication of the actions of a "Păzitor al pădurii" coordinator;
  - filters by material and by free spots on the action list, kept in the URL;
  - CSV export of the volunteer's history (`GET /api/eu/istoric/export`, "Exportă CSV"): semicolon-separated with a UTF-8 BOM and the hours as a decimal comma, so it opens directly in a Romanian-locale Excel; a cell a spreadsheet would read as a formula is written as text;
  - the section "Coordonatori apreciați în regiunea ta" on the main page (`GET /api/coordonatori-apreciati`).
- Journal entries for action create and edit (with the changed fields), enrolment, withdrawal, announcements, direct publication and reminders.
- The gamification parameters `MAX_RECUNOASTERI_ACTIUNE`, `ACTIUNI_MINIME_SCOR`, `PRAG_SILVICULTOR` and `PRAG_PAZITOR` in `parametru_gamificare`; the service, the trigger and the coordinator view read the same rows.
- Model-binding errors in Romanian (a value that is not a number, a missing field): they were the framework's English defaults among Romanian messages.
- Settings with safe defaults: `Auth:BlocajIncercari` and `Auth:BlocajMinute`, `RateLimit:*`, `Proxy:ReteleDeIncredere` and `Proxy:Niveluri`, `Api:LimitaCorpCerereOcteti`, `Api:Documentatie`, `Https:Redirection`, `Demo:Seed`, `Database:MigreazaLaPornire` ([docs/configuration.md](docs/configuration.md)).
- `tests/audit-remediere.mjs`, the regression suite for the audit fixes.
- Documentation: deployment guide, configuration reference, testing guide, the finding register, security policy.

### Changed

- **Security:** the JWT signing key and the demo password are required and never shipped (the password the README once published is refused by fingerprint); account lockout and per-address rate limits, an attempt being counted before its password is checked, so guesses sent in parallel are limited too; errors as `ProblemDetails` without stack traces outside development; the API documentation only in development; forwarded headers trusted from configured networks only; request bodies limited to 1 MB.
- **Input limits:** title 200, long texts 2000, capacity 1–10000, duration 1–24 hours, at least one material, passwords at most 128 characters, page 1–100000 with a page size of 1–100 — in the request models and in the forms; the title and the long texts also as column lengths in the database (migration `20261216002822_Audit_LimiteSiReguli`), which keeps no rule of its own beyond `nr_locuri > 0` and `sfarsit > inceput`.
- **Demo data** follow the scenario document: Ana starts with 202 XP, 20 bottles and no boost; Mihai is "Nou" (50) and Andrei "Păzitor al pădurii" (88); actions A to E exist as scripted, so scenarios 7 to 10 give exactly 293, 353 and 358 XP.
- **Points ledger:** unique key per enrolment, currency and motive; the validation locks before it computes the daily cap and the one-time bonuses; every write path retries on a cleared context.
- **Cancelling an action** cancels its enrolments and frees the intervals; a late withdrawal stays recorded through a re-enrolment and counts in the reliability index; one reliability implementation for the progress page and the badge.
- **Client:** fonts self-hosted (no request to a third party), `lang="ro"`, the validation screen starts undecided, one logout function, the mock-data switch removed, lazy-loaded paginator / date adapter / notification bell / phone menu (initial bundle 809 → 514 kB), Romanian messages for validation errors, lockout and rate limits, forms aligned with the server's limits.
- **Logging:** Entity Framework no longer writes every SQL command to the log outside development.
- The API scenario suites verify certificates normally except for loopback, take the database password from the environment and assert the fixed behaviour.

### Fixed

- Second review round — 28 findings, R-12 to R-39 in [docs/security.md](docs/security.md): the lockout and the change-password throttle under parallel requests; a list of several trusted front proxies that nginx refused; the login path with a trailing slash in the nginx throttle; no limit on announcements; the IPv6 key of the limits; development settings in the lower layers of the images; mysqld on every interface of the all-in-one container and a password on its readiness command; the credentials file owned by a service account; `DEMO_PASSWORD` demanded together with `DEMO_SEED=false`; secrets in the test tooling; unread demo notifications about old validations; the decimal separator of the hours in the CSV export. Verifying the rebuilt images added three more, R-40 (MySQL's X protocol still listening on every interface of the all-in-one container), R-41 (one Romanian binding message named the field instead of the rejected value) and R-42 (`GET /api/coordonatori-apreciati` threw `NullReferenceException` on any non-empty answer because `Institutie` was not joined).
- The verification of the next builds and a walk-through in a real browser added five more, R-43 to R-47: an invalid `TRUSTED_PROXY_CIDRS` no longer stopped the start of the all-in-one image (a one-line edit made after R-13; every step of the check now reports its own failure); every icon of the hardened deployment was drawn as its English name, because the self-hosted icon font came without the rule that applies it; the date picker's buttons were named in English; the period field of the action list cut the dates; the notification bell's panel clipped its messages. The smoke test no longer depends on the exit status of a probe inside the container, does not pass on an empty page or on a malformed forged token, accepts `python3`, checks that the login path with a trailing slash is throttled and asserts the status of a wrong password. It also sends once more a request that gets no answer in time: one run on a loaded machine lost a check that passed on either side of it, and the same stack passed again twice on the idle machine.
- The first runs of the workflow on a clean machine found two more in the Dockerfile (R-48, R-49), which the verification on the working machine cannot see because it replaces the heavy stages with artifacts compiled on the machine: the API build stage copied the sources next to the project files instead of under them (no entry point), and the runtime-base stage handed `microdnf` two addresses, one of them wrong. Both stages are now built through in the workflow and on the machine.
- The technical account `SISTEM`, the author of the automatic operations in the audit journal, is created when the migrations are applied, in any installation (R-52). Until now only the demo data created it, so an installation started with `DEMO_SEED=false` logged a failure of the status job every few minutes, and no action could change status.
- The in-container helper of the smoke test no longer lets the host expand the script that runs in the container (R-53): under `set -u` every first attempt failed with „unbound variable” and the second ran.
- See [docs/security.md](docs/security.md): authorization and account status per request, the state machine of actions and enrolments, validation input, race conditions on points, boost and recognition parameters read from the database, calendar dates read in the application time zone, indexes for the status job and the audit lookup, the retry behaviour of every write path.

### Security

- [docs/security.md](docs/security.md) lists the 52 findings of the three reviews and the 54 made during the remediation, its second review round, the verification of the rebuilt images, the chain under load, the walk-through in a browser, the runs of the workflow on a clean machine and the release run, with their status and verification — including the ones that stay open and why.
- nginx's login throttle is keyed by the visitor's address only behind a trusted front proxy (`TRUSTED_PROXY_CIDRS`, `GREENLOOT_TRUSTED_PROXIES`; one nginx entry per address, so a list of any length works); otherwise by the peer address, so a forged `X-Forwarded-For` no longer buys a new budget. The throttled path is matched with or without a trailing slash.
- The all-in-one image starts mysqld on the loopback address only (`MYSQL_BIND_ADDRESS`), does not start MySQL's X protocol (port 33060), which nothing in the project uses, and checks that it is up without a password on a command line; its configuration is checked by nginx before the long bootstrap, so a wrong `TRUSTED_PROXY_CIDRS` is reported at once and stops the start (R-43).
- `.gitattributes`: everything under `deploy/`, the shell scripts and the workflow files keep LF line endings in every working copy, so the image builds also from a Windows checkout with `core.autocrlf=true`.

### Verification

The numbers and the limits are in the [verification log](docs/security.md#verification-log). In short: the solution builds with no warning; 312 server unit tests and 120 client unit tests pass; the thirteen scenario suites pass against the API image (535 checks; 538 with the reminder step); the compose topology and the all-in-one image pass their checks (58 for the smoke test with the in-container checks; one compose request got no answer once on a busy machine and passed in three later runs); the workflow on a clean machine builds the image through the Dockerfile's own stages and passes the smoke test on it (five runs on the fork, the last one on the released commit). The release image of commit `0463613` passed the whole chain on the working machine — the suites, the compose topology, the all-in-one image and the restart checks, 15 of 15 — after the check script of the restart checks had been repaired; its faults are written down in the log, entry 14. Eighteen points of a walk-through in a browser passed: eleven in the morning and, later on the release image, the seven that its pane had left open (four of them in a browser apart, with a profile of its own). The image is on Docker Hub as `prekzursil/greenloot:04636137` and `latest`, and passed the smoke test from outside on a cloud sandbox made from it (44 of 44). Upstream `main` moved on by eight commits after the baseline this branch is built on; they are neither merged nor audited.
