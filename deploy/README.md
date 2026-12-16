# Deploying GreenLoot

Two topologies, built from the same `Dockerfile` (build context: the repository root):

| Topology | What it is | When to use |
|---|---|---|
| **all-in-one** (default image target) | MySQL 8.4 + the ASP.NET Core API + nginx in one container, listening on `8080` | demos, reviews and sandboxes where only a single image can run |
| **multi-service** (`compose.yml`: `db`, `bootstrap`, `api`, `web`) | one process per container | the normal deployment; any place where more than one container can run |

Both start the same way: a one-off **bootstrap** in the `Development` environment applies the EF migrations and creates the demo data (the application only does that in Development), then the API **serves in Production** behind nginx with migrations and seeding switched off. The `api` and all-in-one images and the compose bootstrap use `GET /api/health?complet=true` for their health check; the `web` image checks `GET /`. nginx terminates the client, proxies `/api/` and applies the security headers.

## Quick start (all-in-one)

```bash
docker build -f deploy/Dockerfile -t greenloot .
docker run -d --name greenloot -p 8080:8080 greenloot
docker logs -f greenloot          # wait for "web front end listening on port 8080"
```

Open <http://localhost:8080>. The first start initialises the database and takes about a minute.

The container speaks plain HTTP, and Docker publishes its port on every interface of the host. When a TLS reverse proxy or a platform gateway sits in front of it, publish the port on the loopback interface only (`-p 127.0.0.1:8080:8080`) so that the container cannot be reached around the proxy: over plain HTTP the password, the session token and personal data travel unencrypted. `SECURITY.md` says the same.

The image ships no password. Database credentials, the JWT signing key and the password of the demo accounts are generated at the first start and kept in `greenloot-secrets.env` inside the data directory (mode `600`, owned by `root`: only the entry point reads it); they are never written to the log. A value passed later in the environment does not replace them: an existing database keeps the credentials and the signing key it started with, and the start prints a warning, without the values, when `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD` or `Jwt__Cheie` from the environment differs from the stored one. A different `Demo__Parola` is ignored without a warning: the accounts already exist. To read them:

```bash
docker exec greenloot cat /var/lib/mysql/greenloot-secrets.env
```

To choose the demo password yourself, or to start without demo data:

```bash
docker run -d --name greenloot -p 8080:8080 -e Demo__Parola='choose-a-password' greenloot
docker run -d --name greenloot -p 8080:8080 -e Demo__Seed=false greenloot
```

A generated password has the form `D1a-<16 random characters>!`, which satisfies the account password policy (at least 8 characters with upper case, lower case, digit and symbol).

`Demo__Seed=false` starts with an empty database. Such an installation has no administrator, and the application cannot create one: a coordinator request needs an administrator's approval (`docs/security.md`, R-55). The flag is read from the environment at every start, so a container re-created from the same data volume without it seeds the demo accounts again (R-63): pass it every time, as in the first start.

Keep the database between runs with a volume; the secrets file lives in it and is reused, so the same credentials keep working:

```bash
docker run -d --name greenloot -p 8080:8080 -v greenloot-data:/var/lib/mysql greenloot
```

## Multi-service (compose)

```bash
cp deploy/.env.example deploy/.env      # then replace every value
docker compose -f deploy/compose.yml up -d --build
```

The database is not published (internal network only); `web` publishes `${GREENLOOT_PORT:-8080}` on every interface of the host — behind a TLS gateway change the entry to `"127.0.0.1:${GREENLOOT_PORT:-8080}:8080"`. Mandatory values in `deploy/.env`: `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD`, `Jwt__Cheie` (at least 64 random characters) and `Demo__Parola` (or `DEMO_SEED=false` for an empty database, which then has no administrator — see the quick start). This is the topology for a real deployment, so set `DEMO_SEED=false` unless it is a demonstration.

How it starts: `bootstrap` is the API image started once with its bootstrap script (`/usr/local/bin/greenloot-bootstrap.sh`) in the `Development` environment — the API applies the migrations and creates the demo data, and the script stops it as soon as the database answers. `api` then serves in `Production` with `Database__MigreazaLaPornire=false` and `Demo__Seed=false`; it starts only after `bootstrap` has completed. After an upgrade, `docker compose ... up -d --build` runs the bootstrap again, so new migrations are applied before the new API starts. The API trusts `X-Forwarded-For` only from the compose network (`Proxy__ReteleDeIncredere` is set to the network's subnet), which is where `web` calls it; if a gateway in front of `web` supplies the visitor's address, put its network in `GREENLOOT_TRUSTED_PROXIES` (nginx then keys its login throttle by that address) and add a compose override file that sets on `api` `Proxy__ReteleDeIncredere` (the compose subnet, then the gateway's network) and `Proxy__Niveluri=2`; `deploy/compose.yml` itself passes only the compose subnet. Without that, every visitor shares the gateway's address and therefore its budgets (recorded as R-62 in `docs/security.md`).

With host-built artifacts (see below):

```bash
docker compose -f deploy/compose.yml -f deploy/compose.host-artifacts.yml up -d
```

## Configuration

### Container (all-in-one entrypoint)

| Variable | Default | Meaning |
|---|---|---|
| `GREENLOOT_MODE` | `hardened` | `hardened`: bootstrap in Development, serve in Production. `development`: serve in Development too (the API then also exposes its docs, which nginx still blocks) |
| `Demo__Seed` | `true` | create the demo accounts and data during the bootstrap (the serving process never seeds in the default `hardened` mode; with `GREENLOOT_MODE=development` it applies the migrations and the demo data itself at every start) |
| `Demo__Parola` | generated | password of the demo accounts |
| `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD` | generated | database credentials |
| `MYSQL_DATABASE`, `MYSQL_USER` | `greenloot` | database name and application user |
| `MYSQL_BIND_ADDRESS` | `127.0.0.1` | address mysqld listens on. Only the API connects to it, on loopback; an extra argument passed to the container overrides it. MySQL's X protocol (port 33060) is not started: nothing in the project uses it |
| `Jwt__Cheie` (alias `JWT_CHEIE`) | generated | JWT signing key (at least 64 characters) |
| `PUBLIC_PORT` | `8080` | port named in the start-up log line; nginx always listens on 8080. To publish on another host port, map it (`-p 9090:8080`) |
| `TRUSTED_PROXY_CIDRS` | `0.0.0.0/32` (none) | CIDRs (separated by spaces, commas or semicolons) of the reverse proxies in front of the container; nginx receives one entry per address, so any number of them works. Only for requests from them does nginx take the visitor's address from `X-Forwarded-For` (the key of its login throttle); from anyone else it uses the peer address, so a client cannot get a fresh budget by forging that header. To count per visitor in the application as well, also set `Proxy__ReteleDeIncredere` to those networks and `Proxy__Niveluri=2` |
| `MYSQL_START_TIMEOUT`, `BOOTSTRAP_TIMEOUT` | `180`, `600` | seconds to wait for MySQL and for the API |
| `JOBURI_INTERVAL_MINUTE` | application default | minutes between the background status transitions |
| `API_HOST`, `API_PORT`, `API_DIR`, `DOTNET_BIN`, `APP_USER`, `MYSQL_ENTRYPOINT`, `MYSQL_DATADIR` | built-in paths and names | override them only for a custom image; `API_PORT` and `PUBLIC_PORT` alone do not change what nginx uses, which is fixed in `deploy/nginx/all-in-one/nginx.conf` (`8080`, `127.0.0.1:5000`) |

Precedence: on an existing database the persisted secrets file wins, because the credentials it was initialised with are the only ones that work; on a fresh one the environment is used, and what it does not give is generated and persisted.

Also worth knowing:

- Compose: `GREENLOOT_SUBNET` (default `172.30.253.0/24`) is the network of the stack; change it in `deploy/.env` if it collides with an existing Docker network. The `web` image proxies `/api/` to `API_UPSTREAM` (default `api:8080`). Neither `Proxy__ReteleDeIncredere` nor `Proxy__Niveluri` can be set through `deploy/.env`.
- nginx allows 30 login requests a minute per address, with a burst of 20, and answers 429 above that; the path with a trailing slash (`/api/auth/autentificare/`) is counted the same way.
- `smoke-test.sh` and `fetch-runtime-packages.sh` need Python 3 (`python` or `python3`) and curl on the host. The forged-token check of the smoke test reads the old key from `LEGACY_DEV_JWT_KEY`, or from commit `9965a5c` of the git history, and is skipped without either.
- A request that gets no answer in time is sent once more, with a longer limit, and a second silence is reported with curl's exit status. A wrong answer is never asked for twice, so a slow first call on a loaded machine does not become a failed check.
- `fetch-runtime-packages.sh [dotnet-runtime-version] [nginx-version] [libicu-version]`; `DOTNET_CHANNEL` selects the .NET major.minor and `LIBICU_SHA256` is the expected checksum of a non-default libicu.
- Building needs Docker Engine 23 or newer (BuildKit); `VCS_REF` and `BUILD_DATE` set the image labels.
- Forwarded headers are honoured only outside `Development`, so `Proxy:*` has no effect there.
- To see an image refuse a list that is not made of CIDRs: `docker run --rm -e TRUSTED_PROXY_CIDRS='10.0.0.0/8; id' <image>` prints the message and exits 1 at once.

### Application

Every application setting can be overridden with an environment variable: replace `:` in the key by two underscores and use the same case (`Joburi:IntervalMinute` → `Joburi__IntervalMinute`). The settings that matter for a deployment are listed in [docs/configuration.md](../docs/configuration.md).

## Building on a constrained network

The Dockerfile builds everything inside containers (npm, NuGet, Microsoft's and nginx's package repositories). Where the build containers cannot reach those, do the heavy steps on the host and inject the results:

```bash
bash deploy/scripts/build-host-artifacts.sh     # Angular client + .NET API -> deploy/.build/
bash deploy/scripts/fetch-runtime-packages.sh   # .NET runtime, nginx, ICU -> deploy/.pkgs/
docker build --pull=false --network=none -f deploy/Dockerfile.runtime-base \
    --build-arg DOTNET_SHA512="$(cat deploy/.pkgs/aspnetcore-runtime.sha512)" \
    -t greenloot-base:local deploy/.pkgs
docker build --pull=false --network=none -f deploy/Dockerfile \
    --build-context client-build=deploy/.build/client-ctx \
    --build-context api-publish=deploy/.build/api-ctx \
    --build-arg MYSQL_IMAGE=greenloot-base:local \
    --build-arg RUNTIME_BASE=greenloot-base:local -t greenloot .
```

With these flags the two image builds need no registry access at all: `--pull=false` keeps the local `mysql:8.4` as the base and `--network=none` proves that no step downloads anything.

`fetch-runtime-packages.sh` verifies the .NET tarball against the SHA-512 published in Microsoft's release metadata and libicu against a recorded checksum; the image build verifies both RPM signatures before installing them. Earlier outputs are moved aside (`deploy/.build/trash/`, `deploy/.pkgs-prev/`), never deleted.

## Verifying a deployment

```bash
bash deploy/scripts/smoke-test.sh http://localhost:8080 420 greenloot
```

The script checks readiness, the SPA routes, the security headers, that the API documentation is blocked, the demo logins, authorization (401/403), that a token forged with the key from the upstream history is rejected, error hygiene and the login throttle. With a container name it also checks process identities, listening sockets and the serving environment inside the container, and reads the instance's demo password from the container's secrets file; without one, pass `DEMO_PASSWORD=...` (there is no default, and the password the upstream README once published fails the check). Inside the container it also checks that MySQL listens on the loopback address only, that no password is on the command line of mysqld, that the credentials file is `root:root` with mode `600`, and that no development settings are in the image. Passwords, tokens and keys reach the tools the script calls through pipes and their standard input, never as arguments and never through a file.

## Security properties of the packaged deployment

- The API listens on `127.0.0.1` only; nginx is the single entry point.
- API and nginx run as an unprivileged user (`app`, uid 1654); `mysqld` runs as `mysql`.
- Production serving: no API documentation, no developer exception page.
- Strict Content-Security-Policy without any third-party origin except the map tiles, `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, HSTS; the nginx version is not disclosed. The client build contains no inline script, which that policy would block; inline styles are permitted.
- `/api/` requests proxied with hardened headers; the login endpoint is rate limited (`429`) by nginx and, independently, by the application, which also limits registrations, coordinator requests and announcements (10 per address per minute, 20 per action per 24 hours) per visitor address and locks an account after five wrong passwords (`423`).
- Per-instance random credentials; nothing well-known is accepted unless you configure it.

The findings behind these properties are tracked in [docs/security.md](../docs/security.md).
