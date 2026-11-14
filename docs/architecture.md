# The Ripplers architecture

Status: Phase 5 secure catalog administration ready for review. This repository is not ready to take orders.
Public catalog and frontend implementation: [Phase 4 results](phase-4-results.md)
and [catalog API/cache/media contract](catalog-api.md).
The admin extends its original shell with secure authentication, product management
and real object storage; see [Phase 5 results](phase-5-results.md). The storefront now implements the Phase 3
responsive homepage and components. See [Phase 3 results](phase-3-results.md). Current backend implementation,
verification and limits: [Phase 2 results](phase-2-results.md). Secure local provisioning
and authentication: [admin access](admin-access.md).

## Scope and boundaries

Two independent Angular applications share one ASP.NET Core REST API and one
PostgreSQL database. A single Angular workspace shares dependency management and
small UI primitives; each application has its own bootstrap, routing, build output,
runtime, and deployment. No customer or admin application imports the other's code.

The API is a modular monolith. Start with one deployable and one transactional
database; split services only after measured operational need. Modules and their
ownership are recorded in `services/api/Modules/README.md`.

```mermaid
flowchart LR
  Customer[Customer] --> Store[Angular storefront SSR]
  Staff[Staff] --> Admin[Angular admin SPA]
  Store --> API[ASP.NET Core API]
  Admin --> API
  API --> DB[(PostgreSQL)]
  API --> Redis[(Redis public catalog cache)]
  API --> Storage[S3 compatible storage]
  CDN[Image CDN] --> Storage
  Store --> CDN
  API --> OTel[OpenTelemetry collector]
```

Redis caching and image delivery are designed, not implemented in Phase 1. Storage
and collector connections never go into browser configuration. Redis is not the
inventory system of record. PostgreSQL transactions protect orders and stock.

## Implemented in Phase 1

- Strict standalone Angular apps with lazy routes and SCSS; storefront SSR,
  hydration, and event replay. Shared provisional tokens, panel, and badge.
- Responsive shells and explicit empty states; no fictional products or policies.
- Public `GET /api/v1/store` bootstrap shared by both apps. It returns only brand
  name, Pakistan/PKR/COD constants, unpublished catalog state, and a null logo.
- Development OpenAPI at `/openapi/v1.json`; JSON logging; centralized Problem
  Details; secure cookie configuration; fallback authentication; Admin role policy;
  rate limiting; anti-forgery services/middleware; security headers; OpenTelemetry.
- `/health/live` tests the process. `/health/ready` actually checks configured
  PostgreSQL, Redis, and local object storage; missing configuration returns 503.
- EF Core PostgreSQL context scaffold, dependency configuration, Dockerfiles,
  Compose, GitHub Actions, backend integration tests, and browser smoke tests.

`GET /api/v1/admin/status` requires the Admin role and HTTPS, including development.
Phase 2 adds separate staff/customer login/logout/me/CSRF endpoints, customer
registration, offline first-admin provisioning, real Identity/EF PostgreSQL models
and migrations, transactional inventory services, and database integration tests.
There are no seeded passwords or authentication bypasses. The publicly visible
Angular admin now requires staff sign-in and implements the Phase 5 product editor. JSON authentication
writes explicitly validate `X-CSRF-TOKEN`; future admin writes inherit HTTPS/CSRF
filters from their group. Never rely on middleware registration alone.

## Contracts and module interaction

Version REST paths under `/api/v1`; keep HTTP concerns in Endpoints, domain rules in
Domain, use cases in Application, and persistence/adapters in Infrastructure.
Add those folders with real code rather than speculative abstractions. Public
response DTOs exclude internal entity properties. `packages/contracts` contains
the initial public TypeScript DTO; generate future clients from OpenAPI in CI.

Use RFC Problem Details and a trace identifier. Future validation errors use 400,
authentication 401, permissions 403, missing resources 404, version/idempotency/
inventory conflicts 409, and throttling 429. Do not expose exception stacks.
Catalog endpoints use bounded pagination. Admin updates use concurrency tokens.

Checkout orchestrates Pricing, Shipping, Discounts, Inventory, and Orders within
one database transaction. External courier/email/SMS calls run after commit via a
transactional outbox. Background workers claim work safely, retry with backoff, and
deduplicate deliveries. Interfaces do not imply approval to integrate providers.

## Authentication, privacy, and deployment plan

Phase 2 uses ASP.NET Core Identity password hashing and roles; server-issued,
HttpOnly, Secure, host-only cookies with bounded lifetime. Separate admin and
customer session audiences/cookies when their login flows are added. Guard admin
routes for navigation convenience; server authorization remains authoritative.
Do not put bearer tokens in localStorage. Wishlist persistence and order tracking
must enforce ownership. Never return orders based on sequential order numbers alone.

Local HTTP supports shell/public endpoint checks only. Secure cookies deliberately
do not work over HTTP. Configure local HTTPS before testing login. Production uses
an HTTPS ingress, a private API network, explicit trusted forwarded proxies, host
allowlists, persisted encrypted Data Protection keys, secret management, restricted
CORS where needed, CSP, backup/restore drills, and environment-specific domains.
Those deployment controls are a Phase 10 release gate, not a Phase 1 claim.

The local launch helper persists keys in ignored `.local/data-protection`, protected
with Windows DPAPI. Keys have environment-specific application purposes. Production
requires an explicit durable path and key encryption; Linux uses a configured
encryption certificate. Development Linux/test keys are unencrypted locally only.

No credentials are tracked. `.env` is ignored and contains local random secrets.
The API can start without dependencies but reports unready. It never silently
substitutes an in-memory database. Schema migrations are an explicit deployment
step, never `EnsureCreated` or automatic migration on a production request.

In development both apps proxy `/api` to port 5080. The built SSR server forwards
only the public store bootstrap. Future authenticated request forwarding must
handle methods/cookies/CSRF deliberately. Admin Nginx has a same-origin API proxy.

## Version choices

| Component | Selected version | Reason |
| --- | --- | --- |
| Angular runtime/compiler | 21.2.26 | Stable supported branch compatible with installed Node 24.11.1 |
| Angular CLI/build/SSR | 21.2.29 | Stable toolchain in the same major/minor |
| Node / npm | 24.11.1 / 11.6.2 locally | Node 24 line; reproducible local baseline |
| TypeScript / RxJS | 5.9.3 / 7.8.2 | Angular 21 compatible |
| .NET SDK / target | 10.0.403 / net10.0 | .NET 10 LTS; workspace SDK available under ignored `.tools` |
| ASP.NET Core / EF Core | 10.0.14 | Matched stable framework packages |
| Npgsql EF provider | 10.0.3 | EF Core 10 PostgreSQL provider |
| PostgreSQL | 18.6 Alpine image | Supported PostgreSQL major |
| Redis | 8.2 Alpine image | Development cache dependency; use validated digests for deployment |
| Garage | 2.5.0 | Local single-node S3-compatible storage; production provider undecided |
| OpenTelemetry | Hosting/exporter 1.20.1; instrumentation 1.20.0 | Stable instrumentation, exporter opt-in |
| Playwright | 1.65.0 | Desktop/mobile smoke journeys |
| MSTest / test SDK | 4.0.2 / 18.11.0 | Backend host integration tests |

Exact JavaScript resolution is in `package-lock.json`; NuGet graph locks are beside
the projects. Docker major/minor tags can move: pin verified image digests and
review licenses and vulnerabilities before staging/production. No latest tags.
Angular Material/CDK is deferred until an interaction needs it, avoiding unused JS.

Sources checked during setup: [Angular compatibility](https://angular.dev/reference/versions),
[.NET support](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core),
[PostgreSQL support](https://www.postgresql.org/support/versioning/), and package
publisher metadata on npm/NuGet. Angular 22 requires newer Node than this machine.

Local storage follows the [Garage quick start](https://garagehq.deuxfleurs.fr/documentation/quick-start/)
and [configuration reference](https://garagehq.deuxfleurs.fr/documentation/reference-manual/configuration/).
The single-node service uses generated private credentials and a persistent volume.

## Approval and release gates

Business approval is needed for brand identity/content, delivery coverage and rates,
COD fees, tax treatment, reservation timeout/cancellation rules, privacy retention,
and customer-facing policies. Infrastructure/CDN/courier/email/SMS vendors and domains
remain undecided. None blocks this local scaffold. No service is publicly deployed.
