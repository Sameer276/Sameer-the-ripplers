# The Ripplers

Fashion e-commerce for Pakistan · English · PKR · Cash on Delivery only.

**Phase 10 production-readiness preparation is ready for review; launch remains blocked.**
See [the readiness report](docs/phase-10-results.md), [security audit](docs/phase-10-security-audit.md),
[deployment preparation](docs/production-deployment.md), and [disaster recovery](docs/disaster-recovery.md).
Live checkout and real-message delivery remain disabled. No cloud deployment or
public domain was configured. Administrator credentials and real customer records
are unchanged. The original Angular/ASP.NET/PostgreSQL/Redis/Garage architecture
and storefront/admin design are preserved.

Previous phase evidence remains in [Phase 9](docs/phase-9-results.md),
[Phase 8](docs/phase-8-results.md), and the [secure setup guide](docs/phase-5-admin.md).

## Repository

```text
apps/
  storefront/                 Angular SSR + hydration, public preview
  admin/                      Independent secure Angular admin
packages/
  contracts/                  Public API TypeScript contracts
  design-system/              Shared SCSS semantic tokens/base styles
  ui/                         Small standalone Angular primitives
services/api/                 ASP.NET Core API, Identity, EF models and migrations
tests/
  TheRipplers.Api.Tests/      Backend host integration tests
  e2e/                        Playwright desktop/mobile journeys
docs/                        Architecture, schema, UX, COD, performance, roadmap
infra/                       Development proxy, Dockerfiles, Nginx, Garage
scripts/                     Local environment and .NET launch helpers
.github/workflows/            CI builds, integration/browser tests, dependency health
compose.yaml                 PostgreSQL + Redis + Garage; optional app profile
```

## Prerequisites

- Node 24 (verified locally with 24.11.1) or compatible Node 22.12+, npm 10+.
- .NET SDK 10.0.403 (pinned by `global.json`), or the workspace-local SDK already
  installed in `.tools/dotnet` on this machine. The .NET 9 SDK cannot build net10.0.
- Docker Desktop with Linux containers for PostgreSQL/Redis/Garage.
- Playwright Chromium, or installed Edge via `PW_BROWSER_CHANNEL=msedge`.

Versions and rationale: [architecture](docs/architecture.md).

## Start locally on Windows

Run from the repository root. Use `npm.cmd` if PowerShell blocks `npm.ps1`. The
provided commands invoke helper scripts without changing system execution policy.

```powershell
npm.cmd ci
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/init-dev.ps1
docker compose up -d --wait postgres redis storage
```

`init-dev.ps1` creates an ignored `.env` with random local credentials. It preserves
existing values and adds missing settings. Alternatively fill every blank secret
in `.env.example` and save as `.env`. Do not commit `.env` or print resolved Compose
configuration containing secrets. A local Garage bucket `ripplers-media` is created
automatically. S3 endpoint: `http://127.0.0.1:3900`, region: `garage`, path-style access.

Start the API in a terminal:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

Build both frontend applications, then start the production SSR storefront in a
separate terminal. The API serves the built admin on HTTPS:

```powershell
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-storefront.ps1
```

```powershell
npm.cmd run start:admin
```

| Service | Local URL |
| --- | --- |
| Storefront | http://127.0.0.1:4200 |
| Product catalog | http://127.0.0.1:4200/products |
| Categories / collections | http://127.0.0.1:4200/categories · /collections |
| Secure admin | https://localhost:7080/admin/ (4201 redirects) |
| API public bootstrap | http://127.0.0.1:5080/api/v1/store |
| Secure API OpenAPI JSON (Development only) | https://localhost:7080/openapi/v1.json |
| Liveness / dependency readiness | http://127.0.0.1:5080/health/live · /health/ready |

The storefront proxies public reads; the built admin is served on API HTTPS. Catalog routes use real PostgreSQL
reads. Empty databases show empty states. The admin System connection action uses
the public bootstrap endpoint. The API starts without infrastructure,
but readiness returns 503; this is intentional. Required migrations are part of the
readiness check. Identity/admin endpoints require HTTPS. Trust the development
certificate and provision your first administrator using [these instructions](docs/admin-access.md).
There are no default administrator credentials. The admin requires sign-in. Build it first with `npm.cmd run build:admin`.

## Builds and tests

```powershell
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 restore TheRipplers.slnx --locked-mode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
```

With installed Edge:

```powershell
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd test
npm.cmd run test:catalog
npm.cmd run test:admin
```

Or install the Playwright-managed browser:

```powershell
npx.cmd playwright install chromium
npm.cmd test
```

Playwright starts frontend servers as needed; the local API must already be running
and migrated for storefront integration checks. Controlled responses are used for
fault injection. Admin workflows use real PostgreSQL and Garage persistence. `test:catalog` starts its own
real API, production SSR server and guarded disposable PostgreSQL database, runs
desktop/mobile journeys, then stops them and removes only that test database.
It requires the production storefront and Release backend/test-host builds above.
Backend integration tests use real PostgreSQL databases
and the real Identity cookie/authentication handlers. Tests create uniquely named
`ripplers_test_<uuid>` databases and drop only those databases, never application
data. Configure `RIPPLERS_TEST_POSTGRES` with a dedicated local/test connection whose
user has CREATEDB, or use the ignored local `.env` from `init-dev.ps1`. Tests fail
if PostgreSQL is unavailable; no fake in-memory fallback is used. Catalog cache tests
also require real Redis via `RIPPLERS_TEST_REDIS` or local `.env`. CI supplies both
services; upload tests also require Garage S3 credentials. Current results: [Phase 7 verification](docs/phase-7-results.md).

On non-Windows systems use `dotnet` directly in place of the PowerShell helper.
Set `ConnectionStrings__Postgres`, `ConnectionStrings__Redis`, and
`ObjectStorage__HealthEndpoint` in the API process environment for local dependencies.
Use local secrets from `.env`; never put them in Angular environment files.

## Production build smoke check

```powershell
npm.cmd run build
$env:PORT = '4000'
$env:API_ORIGIN = 'http://127.0.0.1:5080'
npm.cmd run serve:ssr
```

For a deployed hostname, set `STOREFRONT_ALLOWED_HOSTS` to a comma-separated list
of exact hostnames (without schemes or ports). Loopback hosts are allowed locally;
unknown hosts receive 400. Proxy headers are not trusted: configure a reverse proxy
to preserve the allowed Host and strip incoming `X-Forwarded-*` headers. Do not use
a wildcard host allowance. HTML is compressed and revalidated; hashed JS/CSS have
immutable caching, while image placeholders have a one-day cache.

SSR output is in `dist/storefront/server`; static admin output is in
`dist/admin/browser`. Preview SSR at http://127.0.0.1:4000. Stop another process before
reusing its port. Public SSR data requests use the bootstrap, catalog and content
GET routes without private cookies or authorization headers. The separate shopping
proxy forwards only its approved routes and shopping cookies. Customer account
data uses the HTTPS API and is excluded from SSR HTML. Set `SITE_ORIGIN` to the
approved canonical origin and API `Catalog__MediaBaseUrl` to approved public media
before deployment. See [catalog configuration](docs/catalog-api.md).

For an explicitly isolated, populated **test** catalog preview:

```powershell
npm.cmd run preview:catalog-fixture
```

Test listing: http://localhost:4300/products; test product:
http://localhost:4300/products/test-cotton-study. These are labeled test records
in a separate disposable database, not application inventory. The real store on
4200 remains untouched. Stop with Ctrl+C, or run from another repository terminal:

```powershell
Set-Content -LiteralPath .local/catalog-preview.stop -Value stop
```

Legacy HTTP container preview (public/catalog inspection only; do not enter administrator credentials). For secure admin use the native HTTPS commands above. This uses ports 4200, 4201, and 5080; stop local app
processes first:

```powershell
docker compose --profile app up -d --build --wait
docker compose --profile app down
```

`docker compose down` stops local infrastructure without deleting named data volumes.
These images/configuration are a development baseline, not production deployment.
No migrations run automatically and no cloud resources are created.

## Documents and next phase

- [Phase 11 visual QA, usability changes and verification](docs/phase-11-results.md)
- [Actual screenshots and before/after gallery](docs/visual-qa/index.html)
- [Phase 9 customer accounts, CMS, notifications and verification](docs/phase-9-results.md)
- [Phase 4 implementation, verification and navigation](docs/phase-4-results.md)
- [Public catalog API, cache and media configuration](docs/catalog-api.md)
- [Phase 3 implementation, verification and navigation](docs/phase-3-results.md)
- [Architecture and versions](docs/architecture.md)
- [Database design](docs/database-design.md)
- [Storefront design and reference observations](docs/storefront-design.md)
- [Admin layout/component strategy](docs/admin-design.md)
- [COD checkout, concurrency, and order lifecycle](docs/cod-checkout-design.md)
- [Performance targets and measurement plan](docs/performance-plan.md)
- [Ten-phase implementation roadmap and pending business decisions](docs/implementation-roadmap.md)

Phase 11 visual QA is ready for review. Production launch is blocked. Live checkout
and real notification delivery remain disabled pending approval.
