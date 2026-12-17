# GreenLoot container packaging. The build context is the repository root:
#
# Needs Docker Engine 23 or newer (BuildKit). There is deliberately no `# syntax=`
# line: resolving the frontend image is a registry round trip that fails behind
# slow proxies, and every instruction here is supported by the built-in frontend.
#
#   docker build -f deploy/Dockerfile -t greenloot .
#
# Targets:
#   all-in-one (default)  MySQL 8.4 + ASP.NET Core API + nginx on :8080 in one
#                          container, zero configuration. Meant for demos and
#                          sandboxes where only a single image can run.
#   api                   the API alone (needs an external MySQL).
#   web                   the static Angular build + reverse proxy (expects an
#                          `api` service; override with API_UPSTREAM).
#
# For the multi-container topology (preferred wherever more than one container
# can run) use compose:  docker compose -f deploy/compose.yml up -d --build
#
# Constrained networks: the heavy stages can be replaced by build contexts that
# were produced on the host, and the runtime base by an image built from
# checksum-pinned packages (see Dockerfile.runtime-base and scripts/):
#
#   bash deploy/scripts/build-host-artifacts.sh                  # client + API
#   bash deploy/scripts/fetch-runtime-packages.sh                # runtime packages
#   docker build --pull=false --network=none -f deploy/Dockerfile.runtime-base \
#       --build-arg DOTNET_SHA512="$(cat deploy/.pkgs/aspnetcore-runtime.sha512)" \
#       -t greenloot-base:local deploy/.pkgs
#   docker build --pull=false --network=none -f deploy/Dockerfile \
#       --build-context client-build=deploy/.build/client-ctx \
#       --build-context api-publish=deploy/.build/api-ctx \
#       --build-arg MYSQL_IMAGE=greenloot-base:local \
#       --build-arg RUNTIME_BASE=greenloot-base:local -t greenloot .
#   (--pull=false --network=none: this path needs no registry access at all.)

ARG NODE_IMAGE=node:24-alpine
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0
ARG MYSQL_IMAGE=mysql:8.4
ARG NGINX_UNPRIV_IMAGE=nginxinc/nginx-unprivileged:1.28-alpine
# Stage (or prebuilt image) that provides MySQL + the .NET runtime + nginx.
ARG RUNTIME_BASE=runtime-base

# ------------------------------------------------------------------ client
# Angular 22 needs Node ^22.22.3 || ^24.15.0 || >=26 (engines of @angular/cli).
FROM ${NODE_IMAGE} AS client-build
WORKDIR /src
COPY client/package.json client/package-lock.json ./
RUN --mount=type=cache,target=/root/.npm npm ci --no-audit --no-fund
COPY client/ ./
RUN npm run build -- --configuration production

# ------------------------------------------------------------------ API
FROM ${DOTNET_SDK_IMAGE} AS api-publish
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY server/GreenLoot.Domain/GreenLoot.Domain.csproj server/GreenLoot.Domain/
COPY server/GreenLoot.Application/GreenLoot.Application.csproj server/GreenLoot.Application/
COPY server/GreenLoot.Infrastructure/GreenLoot.Infrastructure.csproj server/GreenLoot.Infrastructure/
COPY server/GreenLoot.Api/GreenLoot.Api.csproj server/GreenLoot.Api/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore server/GreenLoot.Api/GreenLoot.Api.csproj
# The contents of server/ go under /src/server, where the project files above already are
# (`./server/`, not `./`: that would put them straight into /src, next to the project files).
COPY server/ ./server/
# Development settings (the local connection string) never ship in an image, and are removed in
# the layer that publishes them: deleting the file in a later layer would still leave it in the
# layers below. build-host-artifacts.sh does the same for the host-built artifacts.
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish server/GreenLoot.Api/GreenLoot.Api.csproj \
        -c "$BUILD_CONFIGURATION" -o /out /p:UseAppHost=false --no-restore \
    && rm -f /out/appsettings.Development.json

# ------------------------------------------------------------------ target: api
FROM ${DOTNET_RUNTIME_IMAGE} AS api
WORKDIR /app
COPY --from=api-publish /out .
COPY --chmod=755 deploy/scripts/greenloot-bootstrap.sh /usr/local/bin/greenloot-bootstrap.sh
# The health check and the bootstrap script use curl, which the Microsoft runtime
# images do not contain. It is installed when the base has apt-get; a base without
# apt-get must already provide it (Dockerfile.runtime-base does, through the MySQL
# image). The build stops when curl is still missing.
RUN if ! command -v curl > /dev/null && command -v apt-get > /dev/null; then \
        apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*; \
    fi \
    && command -v curl > /dev/null
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_NOLOGO=1
# 1654 = APP_UID in the Microsoft .NET images (the unprivileged user their runtime
# is prepared for); restated as a default so the stage also works on a runtime base
# that does not define it (Dockerfile.runtime-base).
ARG APP_UID=1654
# A writable home for that user (data-protection keys, and the user-secrets folder a
# development set-up mounts below it); the runtime images create no account for the uid.
RUN mkdir -p /home/app && chown "${APP_UID}:0" /home/app && chmod 700 /home/app
ENV HOME=/home/app
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=120s --retries=10 \
    CMD curl -fsS "http://127.0.0.1:8080/api/health?complet=true" > /dev/null || exit 1
ENTRYPOINT ["dotnet", "GreenLoot.Api.dll"]

# ------------------------------------------------------------------ target: web
FROM ${NGINX_UNPRIV_IMAGE} AS web
COPY deploy/nginx/server.inc deploy/nginx/proxy.inc /etc/nginx/
COPY deploy/nginx/web.conf.template /etc/nginx/templates/greenloot.conf.template
# Writes the trusted-proxy entries of the login throttle before nginx starts (one line per CIDR
# of TRUSTED_PROXY_CIDRS); the template includes the file inside its geo block.
COPY --chmod=755 deploy/scripts/nginx-trusted-proxies.sh /docker-entrypoint.d/15-greenloot-trusted-proxies.sh
RUN rm -f /etc/nginx/conf.d/default.conf
COPY --from=client-build /src/dist/client/browser /srv/www
# 0.0.0.0/32 matches no peer: no trusted front proxy unless one is configured.
ENV API_UPSTREAM=api:8080 TRUSTED_PROXY_CIDRS=0.0.0.0/32
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/ || exit 1

# ------------------------------------------------------------------ runtime base
# Base image is the official mysql:8.4 (Oracle Linux 9) so that the database
# initialisation goes through Oracle's own docker-entrypoint.sh. This stage only
# adds the .NET runtime, nginx and ICU; keep it separate so it can be replaced by
# a prebuilt image when the build containers cannot reach the package repos
# (see Dockerfile.runtime-base).
FROM ${MYSQL_IMAGE} AS runtime-base
ARG DOTNET_RUNTIME_VERSION=10.0
# The two repository definitions are written here as their own packages would install them:
# this microdnf takes a package name or a file, not an address ("No package matches", the second
# run of the workflow), and the address of nginx's package was wrong anyway (404). Both
# repositories sign their packages; dnf fetches the keys named here and checks them. The
# architecture comes from rpm, so the same line serves the 64-bit ARM images too.
RUN printf '%s\n' \
        '[packages-microsoft-com-prod]' \
        'name=packages-microsoft-com-prod' \
        'baseurl=https://packages.microsoft.com/rhel/9/prod/' \
        'enabled=1' \
        'gpgcheck=1' \
        'gpgkey=https://packages.microsoft.com/keys/microsoft.asc' \
        > /etc/yum.repos.d/microsoft-prod.repo \
 && printf '%s\n' \
        '[nginx-stable]' \
        'name=nginx stable repo' \
        'baseurl=https://nginx.org/packages/rhel/9/'"$(rpm -E %_arch)"'/' \
        'gpgcheck=1' \
        'enabled=1' \
        'gpgkey=https://nginx.org/keys/nginx_signing.key' \
        'module_hotfixes=true' \
        > /etc/yum.repos.d/nginx.repo \
 && microdnf -y install aspnetcore-runtime-${DOTNET_RUNTIME_VERSION} nginx libicu \
 && microdnf -y clean all \
 && rm -rf /var/cache/dnf /var/cache/yum

# ------------------------------------------------------------------ target: all-in-one (default)
FROM ${RUNTIME_BASE} AS all-in-one
ARG VCS_REF=unknown
ARG BUILD_DATE=unknown
LABEL org.opencontainers.image.title="GreenLoot" \
      org.opencontainers.image.description="GreenLoot - volunteering and gamification web app (Angular + ASP.NET Core + MySQL) in one container" \
      org.opencontainers.image.source="https://github.com/ilaria1903/GreenLoot" \
      org.opencontainers.image.revision="${VCS_REF}" \
      org.opencontainers.image.created="${BUILD_DATE}" \
      org.opencontainers.image.base.name="docker.io/library/mysql:8.4" \
      org.opencontainers.image.licenses="NOASSERTION"

ENV ASPNETCORE_URLS=http://127.0.0.1:5000 \
    DOTNET_NOLOGO=1 \
    DOTNET_EnableDiagnostics=0 \
    PUBLIC_PORT=8080

WORKDIR /app
COPY --from=api-publish /out .
# The development settings were removed in the publish stage; the connection string and the
# logging level come from the environment (see compose.yml and the entrypoint).
COPY --from=client-build /src/dist/client/browser /srv/www
# Copied as it is; the entrypoint adds the trusted proxies next to it and checks the result.
COPY deploy/nginx/all-in-one/nginx.conf /etc/nginx/greenloot.conf.template
COPY deploy/nginx/server.inc deploy/nginx/proxy.inc /etc/nginx/
COPY --chmod=755 deploy/scripts/greenloot-entrypoint.sh /usr/local/bin/greenloot-entrypoint.sh
COPY --chmod=755 deploy/scripts/nginx-trusted-proxies.sh /usr/local/bin/greenloot-trusted-proxies.sh

# 1654 = APP_UID in the Microsoft .NET images, kept for parity. API and nginx
# run as this unprivileged user; mysqld drops to `mysql` via the official entrypoint.
# The `nginx` account is what the nginx.org build looks up at start-up (the package
# scriptlet creates it; repeated here so the stage does not depend on how the
# runtime base was produced). /var/lib/app/nginx-tmp is the parent of nginx's
# scratch paths, which nginx creates but never nests.
RUN useradd --system --uid 1654 --user-group --home-dir /var/lib/app --create-home --shell /sbin/nologin app \
 && (getent group nginx > /dev/null || groupadd -r nginx) \
 && (getent passwd nginx > /dev/null || useradd -r -g nginx -s /sbin/nologin -d /var/cache/nginx -c "nginx user" nginx) \
 && install -d -o app -g app -m 700 /run/greenloot /var/lib/app/nginx-tmp \
 && test -x /usr/bin/dotnet \
 && /usr/bin/dotnet --list-runtimes

EXPOSE 8080
HEALTHCHECK --interval=20s --timeout=5s --start-period=240s --retries=6 \
    CMD curl -fsS "http://127.0.0.1:8080/api/health?complet=true" > /dev/null || exit 1

ENTRYPOINT ["/usr/local/bin/greenloot-entrypoint.sh"]
