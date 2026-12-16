# Configuration

The API is an ASP.NET Core application, so a setting can come from any standard source. Later sources override earlier ones:

1. `appsettings.json`
2. `appsettings.<Environment>.json` (for example `appsettings.Development.json`)
3. user secrets (only in the `Development` environment)
4. environment variables
5. command-line arguments

In an environment variable a `:` in the key becomes two underscores, with the same letter case: `Jwt:Cheie` is `Jwt__Cheie`, `RateLimit:AutentificarePeMinut` is `RateLimit__AutentificarePeMinut`.

## Settings

### Secrets and database

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | *required* | MySQL connection string. The `Development` file contains the local Docker one; a deployment passes its own |
| `Jwt:Cheie` | *required* | Signing key for the access tokens. Start-up is refused when it is missing, shorter than 64 characters, or equal to the key the repository once committed. Never store it in the repository: `dotnet user-secrets` locally, `Jwt__Cheie` in a deployment. Every instance needs its own |
| `Jwt:Issuer`, `Jwt:Audience` | `GreenLoot` | Token issuer and audience |
| `Jwt:ExpiraOre` | `8` | Token lifetime in hours. Tokens cannot be revoked before they expire |
| `Database:MigreazaLaPornire` | `true` | Apply the Entity Framework migrations when the application starts (it retries for up to 90 seconds while the database is still starting). `false`: the process never touches the schema |

### Demo data

| Key | Default | Meaning |
|---|---|---|
| `Demo:Seed` | `true` in `Development`, ignored elsewhere | Create the demo accounts, institutions, parameters and actions. Nothing is ever seeded outside `Development`; a `true` there only produces a warning in the log |
| `Demo:Parola` | *required when demo data is created* | Password of the demo accounts. There is no default: the API refuses to create demo accounts without it. It must satisfy the account password policy (at least 8 characters with an upper-case letter, a lower-case letter, a digit and a symbol); the password the upstream README once published is refused |

### Access protection

| Key | Default | Meaning |
|---|---|---|
| `Auth:BlocajIncercari` | `5` | Wrong passwords in a row before an account is locked. An attempt is counted before its password is checked, so passwords sent in parallel for one account are limited in the same way |
| `Auth:BlocajMinute` | `10` | How long the lock lasts; a successful login resets the counter |
| `RateLimit:AutentificarePeMinut` | `30` | Login requests per client address per minute; `0` disables the limit |
| `RateLimit:InregistrarePeMinut` | `10` | Registrations per client address per minute |
| `RateLimit:CerereCoordonatorPeMinut` | `10` | Coordinator requests per client address per minute |
| `RateLimit:AnunturiPeMinut` | `10` | Announcements per client address per minute. Each one is written to every enrolled volunteer of the action; an action also takes at most 20 announcements per 24 hours |
| `Proxy:ReteleDeIncredere` | *(empty)* | Comma-separated CIDR list of proxy networks whose `X-Forwarded-For` and `X-Forwarded-Proto` are honoured, in addition to the loopback address. Loopback alone is the all-in-one image (nginx runs in the same container); `deploy/compose.yml` sets its own network |
| `Proxy:Niveluri` | `1` | How many trusted proxy hops are consumed from `X-Forwarded-For`. `2` when a cloud gateway in front of nginx supplies the visitor's address. A value below 1 is treated as 1; a value that is not a number stops start-up with the framework's conversion error. No effect in the `Development` environment |

The limits are counted per client address as the application sees it (for IPv6, per /64 network). Behind a reverse proxy that is only correct when the proxy's network is trusted (the two `Proxy` keys).

What a client receives: `429` with `Retry-After: 60` when a limit is exceeded; `423` while an account is locked; `401` when a token was issued for an account that has since been suspended, deleted or given another role; `409` when two requests changed the same row at once; `413` for a body over the limit and `400`, with a Romanian message, for a request the model refuses.

### HTTP surface

| Key | Default | Meaning |
|---|---|---|
| `Api:Documentatie` | `true` in `Development`, `false` elsewhere | Publish the OpenAPI document and the Scalar UI (`/scalar/v1`, `/openapi/v1.json`). It is also the second condition for the developer exception page: stack traces are returned only in `Development` **and** with this setting on. Never switch it on for an instance that faces the Internet; the reverse proxy blocks the paths anyway |
| `Api:LimitaCorpCerereOcteti` | `1048576` | Largest request body the API accepts, in bytes (1 MB). A larger body is refused with `413` before it is read. nginx in the packaged deployment allows 256 kB in front of it |
| `Https:Redirection` | `false` | Redirect plain HTTP to HTTPS. Leave it off when TLS is terminated by the reverse proxy or the container listens on plain HTTP |

### Jobs and logging

| Key | Default | Meaning |
|---|---|---|
| `App:FusOrar` | `Europe/Bucharest` (not configurable yet) | Time zone (IANA name) in which dates and times without an offset are understood. The key is reserved but not read: the zone is always `Europe/Bucharest`, and setting the key has no effect |
| `Joburi:IntervalMinute` | `5` | Minutes between two runs of the background job (it also runs once at start-up). It moves actions to their next status (`APROBATĂ` → `DESFĂȘURATĂ` when they start, `DESFĂȘURATĂ` → `NEVALIDATĂ` seven days after they end), notifies the coordinators and sends the reminder 24 hours before an action starts. A value below 1 is treated as 1 |
| `Logging:LogLevel:Default` | `Information` | Log level of the application |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | Log level of the web framework |
| `Logging:LogLevel:Microsoft.EntityFrameworkCore` | `Warning` (`Information` in `Development`) | Log level of the database layer; at `Information` every SQL command is written to the log, so it is limited to development |

The host settings of ASP.NET Core apply unchanged, for example `ASPNETCORE_ENVIRONMENT` (`Development`, `Production`) and `ASPNETCORE_HTTP_PORTS`.

## Schema migrations

The migrations are in `server/GreenLoot.Infrastructure/Persistence/Migrations`. The `dotnet-ef` tool they are made with is pinned in `server/.config/dotnet-tools.json`, so the command does not depend on a globally installed tool:

```bash
cd server
dotnet tool restore
dotnet ef migrations add <Name> --project GreenLoot.Infrastructure --startup-project GreenLoot.Api
```

A new migration must keep its `Down` method working; it is applied by the bootstrap step (`Database:MigreazaLaPornire`).

## Health

| Request | Answer |
|---|---|
| `GET /api/health` | `200 {"status":"ok"}` without touching the database |
| `GET /api/health?complet=true` | `200` when the database answers, otherwise `503 {"status":"eroare",...}` within 5 seconds |

The `api` and all-in-one images and the compose bootstrap use the second form for their health check; the `web` image checks `GET /`.

## Local development

The signing key and the demo password are not in the repository. Set them once per machine in user secrets; Visual Studio mounts the user-secrets folder into the development container:

```bash
dotnet user-secrets set "Jwt:Cheie" "<at least 64 random characters>" --project server/GreenLoot.Api
dotnet user-secrets set "Demo:Parola" "<a password for the demo accounts>" --project server/GreenLoot.Api
dotnet user-secrets list --project server/GreenLoot.Api       # shows the keys, not the values
```

A suitable key: `node -e "console.log(require('crypto').randomBytes(48).toString('base64'))"` (64 characters).

The development database (Visual Studio's compose project in `server/`) uses local credentials that are meant for the developer machine only. They have development defaults; to change them, copy `server/.env.example` to `server/.env` and edit it.

## Deployments

- **All-in-one image:** nothing to configure. The entrypoint generates the database passwords, the signing key and the demo password at the first start and keeps them in the data directory; see [deploy/README.md](../deploy/README.md) for the variables that override this. Only the one-off bootstrap process applies migrations and demo data; the serving process has both switched off (in the default `hardened` mode; with `GREENLOOT_MODE=development` the serving process applies the migrations and the demo data itself at every start).
- **Compose (`deploy/compose.yml`):** `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD`, `Jwt__Cheie` and `Demo__Parola` are mandatory in `deploy/.env` (or `DEMO_SEED=false` for an empty database). The one-off `bootstrap` container runs in `Development`; `api` serves in `Production` with migrations and seeding switched off.
- **Behind a reverse proxy or a cloud gateway:** the image speaks HTTP and sees the proxy, not the visitor. Tell both layers whom to trust: `TRUSTED_PROXY_CIDRS` (all-in-one) or `GREENLOOT_TRUSTED_PROXIES` (compose) for nginx's login throttle, and `Proxy:ReteleDeIncredere` with `Proxy:Niveluri=2` for the application's limits. Without them every visitor shares the proxy's address and its budgets.

## Small facts worth knowing

- **Minimum values:** `Joburi:IntervalMinute` and `Auth:BlocajIncercari` below 1 are treated as 1; `Api:LimitaCorpCerereOcteti` must be above 0 or start-up fails.
- **Account state** (suspension, role) is cached for 30 seconds per user: a change takes effect within that time.
- **Database:** the first connection is retried up to 10 times, 5 seconds apart, while the database starts. Tokens are accepted with a clock skew of 1 minute.
- **Other limits** in the request models: announcement text 500 characters, evaluation comment 1000, rejection reason 500, names 60, e-mail 256; the default page size of the action list is 6.
- **From Visual Studio:** `dotnet run` uses `http://localhost:5106`, or `https://localhost:7185` with the `https` profile, which also turns HTTPS redirection on.
