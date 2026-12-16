# Security policy

## Supported versions

Only the `main` branch receives security fixes. Anything on an older branch or in an unpackaged copy is not maintained.

## Reporting a vulnerability

Please do not open a public issue for a security problem.

1. If the repository shows a **Report a vulnerability** button under *Security*, use it (GitHub private vulnerability reporting).
2. Otherwise write to a repository owner through a private channel.

Include the affected endpoint or file, the steps to reproduce, and what an attacker gains. The team is a small student group, so a reply may take a few days.

## What a deployment must look like

The details and the status of every known finding are tracked in [docs/security.md](docs/security.md). In short:

- Run the API in the `Production` environment behind the supplied nginx configuration (`deploy/`), never in `Development`. `Development` publishes the API documentation, returns stack traces and seeds demo accounts.
- Give every instance its own random JWT signing key and database passwords. The container image does this automatically; with `compose.yml` they come from `deploy/.env`.
- **Never use the JWT signing key that the repository once committed in `appsettings.Development.json`** (commit `24f7b65`). It stays public in the git history, so any instance that accepts it also accepts administrator tokens forged by anyone.
- Do not expose MySQL on a public interface.
- The demo accounts are for demonstrations only. The image gives them a random password; change it or disable them (`Demo__Seed=false`) on anything that faces the Internet.
- The container and the compose front end speak plain HTTP, and their port is published on every interface of the host by default. On anything that is not a throwaway, publish the port on the loopback interface only (`-p 127.0.0.1:8080:8080`) and terminate TLS in a reverse proxy or in the platform's gateway in front of it. Over plain HTTP the password, the session token and personal data travel unencrypted, and the `Strict-Transport-Security` header has no effect.

## Reporting a weakness in this repository

The audit that produced the hardening was a static review plus a black-box run against the packaged image. It did not include a professional penetration test, fuzzing or a dependency review against a vulnerability database. Treat the finding register as a starting point, not as proof that nothing else exists.
