# Phase 2 — implementation and review handoff

Completed 8 November 2026 (Asia/Karachi). Phase 3 has not started.
The Angular applications retain their Phase 1 source/designs and remain previews.

## Implemented

### Real PostgreSQL schema and domain relationships

Two reviewed EF Core migrations, complete target-model metadata and model snapshot:

1. `20261108180212_InitialFoundation`
2. `20261108180300_FoundationGuards`

The local PostgreSQL database contains **34 application tables**, plus the explicitly
configured `ripplers.__EFMigrationsHistory`. Domain modules own their types:

- Identity: users, roles, five supporting Identity tables; customer profiles,
  addresses, provinces and cities. Optional user linkage supports guest records.
  Composite foreign keys require an address city to match its selected province.
- Catalog: products, variants, options/values, variant option links, categories,
  collections, membership joins, types/vendors, tags and media metadata. Composite
  foreign keys prevent option values from belonging to a different product.
- Inventory: locations, per-variant/location balances, reservation headers,
  allocation rows and append-only movement history.
- Shared foundations: brand/commerce setting records, append-only audit logs and
  transactional outbox records.

Money uses C# decimal/PostgreSQL numeric(18,2), PKR constraints, nonnegative pricing
and dimensions, and validation rejecting fractional paisa. Unique slugs/SKUs,
bounded columns, restrictive FKs, useful indexes, UTC timestamps, and PostgreSQL
`xmin` optimistic concurrency are configured. Deferred category-cycle checks also
prevent concurrent parent edits from introducing a cycle. Audit and movement
history reject UPDATE/DELETE through database triggers, including direct SQL.

Only six system roles are seeded. There are **zero application users and products**
after implementation; no fake catalog, contact details, policies, rates, geography,
warehouses or credentials were inserted. PostgreSQL is the persistence provider
for all implemented production operations; no in-memory database is installed.

### Authentication, authorization and validation

ASP.NET Core Identity with salted PBKDF2 (600,000 iterations), 14-character complex
password policy, database-backed account lockout, request throttles, and distinct
staff/customer Secure/HttpOnly/SameSite Strict host-only cookie schemes. There are
HTTPS CSRF/login/logout/me endpoints for both audiences and transactional customer
registration creating the linked customer with Customer role only. Unknown JSON
privilege fields are rejected. No staff self-registration endpoint exists.

An explicit offline first-admin command reads operator-supplied credentials from
stdin. Provisioning locks transactionally, refuses existing-account promotion,
and closes once an Admin exists. Role/account status and security stamps are
revalidated on requests; changes revoke access immediately. Logout changes the
security stamp, invalidating copied cookies. Staff tickets last two hours and
customer tickets eight hours without sliding renewal.

Data Protection uses durable local keys, Windows DPAPI encryption, and separate
environment purposes. Production requires an explicit durable path and, on Linux,
an encryption certificate; it cannot silently use disposable/plaintext key storage.
Sensitive values are excluded from audit summaries, error responses and logging.
Problem Details covers input/CSRF/body failures, conflicts/concurrency, constraints,
database outages, unexpected errors and throttling. Current admin routes enforce
role plus HTTPS; the group also validates CSRF on future unsafe operations.

See [secure administrator setup and access](admin-access.md) for commands, endpoint
contracts, cookie behavior, local certificate trust and production configuration.

### Transaction-safe inventory foundations

The internal `InventoryService` implements reserve, release, commit, expiry and
stock adjustment. There are intentionally no publicly callable inventory mutation
endpoints or checkout/order endpoints yet.

- Conditional PostgreSQL UPDATE protects `on_hand - reserved`, with database
  constraints preventing negative quantities or reservations above on-hand stock.
- Allocation rows are locked/updated in stable order. Transaction-scoped advisory
  locks serialize each operation/reservation ID; a canonical request hash rejects
  reuse of a reservation key with a changed payload.
- Duplicate requests return the existing result, including terminal states; they
  never reactivate reservations or apply a second movement.
- Release/expiry reduces reserved only. Commit reduces on-hand and reserved together.
  Final states are mutually exclusive; expired reservations cannot be committed.
- Adjustments require a reason/operation ID and cannot consume already reserved stock.
- Operations own a transaction or join an outer transaction with savepoints, allowing
  a future order and outbox insert to roll back with the stock reservation. Use a
  scoped DbContext and discard/reload tracked state after transaction rollback.

The caller supplies expiry explicitly. No business timeout, order-confirmation
policy or automatic expiry worker is invented. Reservations have no fabricated
order-item FK; Phase 7 adds actual order allocation relationships and lifecycle
orchestration in the same transaction. The outbox is a durable record foundation;
message dispatch/retries are not falsely presented as implemented.

## Verification results

| Check | Result |
| --- | --- |
| Locked NuGet restore | PASS |
| Backend Release solution build | PASS — 0 warnings, 0 errors |
| Backend tests | PASS — **30/30**, 0 skipped, final run approximately 6 seconds |
| Fresh PostgreSQL migration application | PASS in each isolated test database |
| Repeated migration application | PASS — existing schema is a no-op |
| Local application database migrations | Both applied and verified |
| EF pending-model check | No pending changes |
| Idempotent migration SQL generation | PASS; generated under ignored `.local` for local review |
| Storefront production SSR build | PASS — unchanged source/design |
| Admin production build | PASS — unchanged source/design |
| Real browser frontend/API connections | PASS at 1440px and 390px; no page errors/overflow |
| PowerShell operational helper syntax | All helpers parse successfully |
| Local PostgreSQL / Redis / Garage | Running and healthy |
| Live HTTPS API | OpenAPI/CSRF return 200; anonymous admin access returns 401; TLS certificate verified using exported public development certificate as explicit trust anchor |
| Live readiness after final restart | HTTP 200 with required migrations and dependencies |
| Database test cleanup | Zero remaining `ripplers_test_*` databases |

Test breakdown: five public/foundation checks, eight schema/relationship checks,
eight inventory checks and nine real Identity/authentication checks. PostgreSQL
tests create uniquely named databases and remove only those databases. They fail
when the real database is unavailable; there are no skipped DB tests or fake
persistence fallbacks. Authentication uses real Identity stores, hashes, cookies,
CSRF and role checks in ASP.NET's in-process test host, not a fake auth handler.

Concurrency tests include 12 competing last-unit reservations, six simultaneous
replays of one key, multiline rollback, commit/release races, expiry, adjustments,
outer-transaction/outbox rollback and concurrent category-cycle attempts. Session
tests include an independent API host validating persisted keys, logout replay
rejection, runtime role revocation/disablement, and independent admin/customer
sessions in one cookie jar.

The application database's initial history records were reconciled from the default
public schema into the now-explicit ripplers history table after verifying the
applied tables/triggers. No business rows were reset or recreated. Fresh database
tests verify that no such repair is needed with the finalized migrations/config.

CI now provides a disposable PostgreSQL service for backend tests. GitHub Actions
was updated but not executed remotely. Optional full application Docker image builds
remain unverified; the API Dockerfile now provisions a writable persistent key
directory and Compose key volume. Production/TLS ingress configuration is not claimed
to have been deployed or security-certified.

## Review and secure local access

```powershell
# Apply schema explicitly (safe to rerun).
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1

# Trust the local development certificate; Windows may ask for confirmation.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 dev-certs https --trust

# Choose your own initial staff email and hidden strong password.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1

# Start public HTTP plus secure HTTPS listeners.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1

# Verify HTTPS admin login, identity/status access and sign-out.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
```

API documentation: `https://localhost:7080/openapi/v1.json`.
Existing previews: `http://localhost:4200/` and `http://localhost:4201/`.
HTTP port 5080 continues serving public bootstrap/health. Identity/authenticated
admin routes require HTTPS. The local developer certificate exists but browser/OS
trust is an operator action; certificate validation was not disabled in the app.

No actual administrator has been provisioned because no owner-selected credentials
were supplied. This is a required operator setup step, not a default account.

## Remaining work and scope boundaries

- Phase 3 has not started. No Angular visual/source changes, sign-in screen, new
  homepage features or authenticated frontend workflow were added. Phase 1 preview
  labels/copy remain historical shell content.
- Product/category/collection management endpoints/editors, rich-text sanitization,
  secure media uploads and full option-combination generation/uniqueness workflows
  remain in Phases 4–6. Media models do not constitute an upload pipeline.
- Orders, immutable order pricing snapshots, carts, shipping, discounts, COD
  collection ledger and other later-module tables/flows remain in their scheduled
  phases. Current inventory services are a tested foundation, not a checkout.
- Business reservation duration/confirmation rules, automatic expiry worker and
  verified Pakistan geography must be approved/configured before checkout.
- Email confirmation, password recovery, MFA enrollment/challenge, staff management
  and customer account/address UI are not implemented. No email/SMS provider was
  invented. Password-only login refuses accounts with an enabled second factor.
  Production staff exposure needs an approved MFA/recovery experience.
- Deployment-grade HTTPS/proxy trust, shared multi-instance rate limiting, runtime
  DB least-privilege grants, provider integrations, operational audit retention,
  outbox delivery, backup/restore and measured performance remain release work.
- Previously documented development-only npm advisories remain; no dependency
  downgrade or unrelated frontend change was introduced in this phase.

Stop here for review. Further work requires the next phase instruction.
