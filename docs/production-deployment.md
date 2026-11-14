# Production deployment preparation — not deployed

Phase 10 prepares an x86-64 Linux topology using the existing stack. Nothing in
this guide authorizes public access, a domain purchase, real messaging or checkout.
The final release decision is **blocked** until the owner checklist in
[the readiness report](phase-10-results.md) is satisfied.

## Topology and trust

The proposed TLS gateway routes `/admin` to the existing static admin image and
all other paths to ASP.NET Core. The API routes public HTML/assets to Angular SSR
without forwarding private cookies or Authorization headers. JSON APIs and secure
customer/admin cookies remain on the single approved HTTPS origin. The SSR server
uses a server-only key for the existing restricted shopping proxy.

PostgreSQL, Redis and Garage have no published ports. The data network is internal.
The gateway alone binds **127.0.0.1:8443** in the preparation template. This is not
a publicly accessible production deployment. No service in this topology was
started using real production secrets during this phase.

`compose.production.yaml` is independent of the development Compose file and uses
separate named volumes. Do not combine their project names, data directories or
environment files. Changing the proposed edge subnet requires changing the fixed
gateway address and `ReverseProxy__KnownProxies` together. Only that gateway may
assert forwarded HTTPS/client IP; arbitrary forwarded Host headers are ignored.

## Configuration checklist

Copy `infra/production.env.example` outside source control. Fill paths and approved
non-secret values in a secured operator workspace. The template uses
`store.example.invalid`, never a real configured domain. Validate without starting:

```powershell
docker compose --env-file infra/production.env.example -f compose.production.yaml config --quiet
```

- Approve infrastructure, region/data residency, capacity, availability and cost.
- Approve the single HTTPS origin; configure `PUBLIC_HOST` without a port and
  `PUBLIC_ORIGIN` with the scheme and optional TLS port, without a trailing slash.
- Configure a valid certificate/full chain, renewal procedure and expiry alert.
  The local preparation listener is not a certificate issuance service.
- Provision PostgreSQL with separate owner/migrator, runtime and read-only backup
  identities. Install required extensions with a DBA-approved migration identity.
  Runtime must not own schema objects, create databases/roles, or execute DDL.
  Grant only the existing schema/table/sequence privileges required by the app.
- Supply runtime PostgreSQL connection settings via `postgres_connection`. Use
  pooling, a bounded maximum pool (proposed 100), connect timeout 5 seconds and
  command timeout 15 seconds. Keep `Include Error Detail=false`. Use verified TLS
  whenever database traffic leaves the isolated same-host private network.
- Supply Redis configuration in a mounted file: authentication, private bind,
  proposed 256 MB cache bound and `allkeys-lru`. Configure the matching client
  connection file. Redis is never inventory/order authority; loss of cache is safe.
- Initialize Garage layout and the private bucket using its documented operator
  workflow; create a narrowly scoped application key. No anonymous S3 bucket or
  public admin endpoint is required. Keep master uploads private; serve only
  approved derivatives through the existing API. Replication factor one in the
  template is a local baseline, not an approved availability design.
- Prepare volume ownership, disk encryption, free-space monitoring and resource
  limits on the selected host. Garage volume must be writable by UID 10001; key
  volume by UID 1654. Database and Redis entrypoints initialize volume ownership
  before dropping privileges to their built-in service accounts.
- Mount secrets with host ACLs that allow only their service readers. For Linux
  Compose file secrets, the proposed shared supplemental group is GID 2000;
  use root-owned `0440` files and protected parent directories. Compose cannot
  reliably change ownership of file-backed secrets using `uid`/`mode` declarations.
  API, SSR, gateway and Garage receive only the files they need. Garage rejects
  world-readable secret files; do not enable its unsafe permission exception.
- Provide a durable Data Protection key volume and an RSA key-encryption PFX with
  its password in a separate mounted secret. Back up and escrow keys, certificate
  and password independently. Never use development DPAPI keys in Linux production.
- Set explicit allowed hosts, server-only proxy key (at least 32 random characters),
  origins, storage endpoints and secret-file paths. Never put secrets in image
  build arguments, frontend assets, Git, URLs or command-line arguments.
- Default images use same-origin media. A separately approved CDN requires exact
  HTTPS `STOREFRONT_IMAGE_ORIGINS` entries and matching backend media URLs; wildcards,
  credentials, paths and query strings are rejected. HTTP loopback origins are
  permitted only outside Node production mode for isolated tests.
- Use the tested Node 24.22.2 patch for SSR/builds. A workspace-local Windows copy
  was checksum-verified without modifying the system Node installation.

The API fails closed on wildcard production hosts, mismatched/non-HTTPS origins,
missing essential settings, unrestricted automatic forwarded-header mode, local
notification adapters, or activation flags. This Phase 10 gate deliberately
refuses `Checkout:ActivationApproved=true` and live notifications. Future launch
requires a separately reviewed change after explicit approval, not an unnoticed
environment-variable toggle.

## Build, migration and release gates

Build the API, storefront, admin, gateway, PostgreSQL and Redis Dockerfiles, plus
`infra/backup/Dockerfile`, locally. The prepared database images retain the same
server versions; PostgreSQL's vulnerable Go helper is removed and the pinned
entrypoint invokes Alpine's compatible C privilege-switch helper directly.
Dependencies use lockfiles; base image digests and scan evidence are recorded in
the verification artifacts. Select immutable application digests in the approved
registry after scanning and signing. No registry push was performed here.

Run backend tests, Angular builds, all browser suites, dependency/secret scans,
image smoke tests and `ef migrations has-pending-model-changes`. Generate an
idempotent SQL migration script for review using the existing EF tooling. Never
run schema migrations automatically in every API replica. A single approved
migration job uses the migrator secret and takes the normal migration lock.

Take and verify an encrypted backup first. Review statements/locks against a
representative restored copy, use bounded maintenance/lock windows, then apply
the reviewed forward migration. This phase adds no database schema migration.
Prefer a forward corrective migration. `Down` methods can remove customer/order
tables and history: automatic downgrade is forbidden. An incompatible rollback
requires incident approval, an isolated restore and coordinated application/media
recovery; never restore over the real development database.

Do not run the production Compose `up` command until the owner explicitly approves
deployment. Validate the selected host's secret ACLs, TLS chain/renewal, private
network, complete stack readiness and firewall in an approved staging environment.
The local image tests are not a claim that this host-specific deployment ran.
Development PostgreSQL/Redis containers were updated to these tested images with
their original named volumes preserved; application record counts remained unchanged.

## Operations and monitoring

`/health/live` checks process liveness; `/health/ready` checks PostgreSQL, applied
migrations, reused Redis connectivity and Garage. Readiness failures remove the
instance from traffic; do not restart healthy processes merely for a dependency
outage. API/SSR/admin/gateway images have bounded health checks.

The API emits JSON logs and generated `X-Correlation-ID` values. Logs and custom
metrics use route templates, status and durations, not request bodies, tokens,
emails, addresses or raw query strings. Database command information logs are
disabled. Public gateway/admin access logs are disabled to avoid request-line
PII; operational HTTP latency is measured through OpenTelemetry instead.

Set the approved private `OTEL_EXPORTER_OTLP_ENDPOINT` to enable export. The custom
`TheRipplers.Operations` meter includes request latency, worker failures and worker
last-success age. `/api/v1/admin/operations` requires HTTPS and the Admin role and
reports heartbeat/backlog counts without message bodies or recipients.
`infra/observability/collector.yaml` and `alerts.example.yaml` prepare a private
collector/Prometheus integration; metric translations, thresholds, retention and
actual alert delivery still need verification on the selected monitoring stack.

Alert on readiness, sustained 5xx/p95 latency, missing/stale workers, expired active
holds, failed/old outbox jobs, database pool saturation, deadlocks, replication lag,
disk space, failed backups, restore-drill age and TLS expiry. Heartbeat absence must
also alert; a never-started worker has no successful-heartbeat time series.
An approved error tracker can receive sanitized correlation IDs/exception types;
no third-party error SDK or real-user monitoring was activated. Field p75 LCP,
INP and CLS remain unverified until privacy-reviewed RUM is configured.

Notification transactions now lock one job at a time using `SKIP LOCKED`, with a
10-second default provider timeout (bounded 1–30 seconds), persisted backoff and
durable outbox IDs. An approved adapter must enforce provider-side idempotency:
network delivery is at least once and cannot be promised exactly once. Timeout
cancellation may race a provider accepting a message; reuse the same idempotency
key when retrying. Failed/blocked delivery is visible without exposing its body.

Production mail/SMS remains disabled. See [Phase 9 provider configuration](phase-9-results.md).
Password recovery is **not ready for production delivery** until an approved
integration has a verified sender/domain and completed delivery, bounce and failure
tests. Keep its credentials in the approved secret store. Separate approval is
required; no real messages were sent.
