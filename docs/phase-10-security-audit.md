# Phase 10 security and code audit

Scope: storefront/admin Angular code, API modules, persistence/migrations, identity,
cart/checkout, reservations, order/COD lifecycle, engagement/CMS, storage, workers,
Compose/images and CI. This is a source/configuration audit and local verification,
not an external penetration test or certification of an untested production host.
No administrator credentials, real merchandise or customer records were changed.

## Findings and remediation

| Severity | Confirmed finding | Remediation / evidence |
| --- | --- | --- |
| High | Production TLS termination had no explicit forwarded-header trust configuration; secure cookies/authentication would fail behind an HTTP upstream proxy. | Explicit trusted IPs, one-hop symmetric forwarding and restrictive hosts; untrusted proxy spoofing rejected by integration tests. Gateway overwrites forwarding headers and strips private proxy headers. |
| High | Old NGINX runtime images contained critical/high OS/library advisories. | Rebased to stable 1.30.6 minimal unprivileged image and pinned available musl/zlib security patches; final scan counts are recorded in the verification evidence. |
| High | API runtime contained vulnerable, unused apt packages; Node runtime retained vulnerable unused npm dependencies. | Official .NET chiseled-extra runtime, current Node 24 LTS patch, and removal of unused npm/Yarn/headers. Native media encoding/decoding is explicitly tested after reducing the API image. |
| High | Infrastructure image scanning found critical/high Go standard-library advisories in PostgreSQL's privilege-switch helper. | Remove that binary, invoke Alpine's pinned C helper directly, patch zlib, verify isolated database startup/non-root processes and repeat scans. Both prepared PostgreSQL and backup images scan clean. Existing development volumes were preserved during the image update. |
| Medium | Storefront SSR lacked an enforced script policy. | Fresh per-response CSP nonce covers SSR event replay, critical/runtime styles and approved scripts. No inline-script wildcard, eval or arbitrary CDN allowlist. Browser test attempts an unauthorized inline script and verifies it does not execute. |
| Medium | CSP initially blocked cross-origin test media and would require explicit configuration for an approved CDN. | Exact validated HTTPS media-origin configuration; loopback HTTP only outside Node production. Tests supply their exact isolated image origin. Production defaults remain same-origin. |
| Medium | 16 npm audit findings originated in transitive glob/minimatch build tooling. | Pinned glob 14.0.2 and minimatch 11.0.1 overrides; refreshed lockfile using the current Node patch; both builds and browser suites verify compatibility. npm audit reports zero known findings. |
| Medium | Readiness created/disposed an authenticated Redis connection for every probe. | Singleton recovering multiplexer reused across probes with bounded connect/async timeouts and explicit disposal. |
| Medium | Notification delivery held all selected batch jobs and subscriber consent locks in one transaction; a stalled future provider could hold locks indefinitely. | One row-locked transaction per delivery, bounded timeout, retry metadata/backoff and provider idempotency contract. Tests exercise transient failure, successful retry and a hung provider without real delivery. |
| Medium | Queued wishlist work and session lookups were not invalidated when client state cleared on sign-out. | Session-generation checks before asynchronous dispatch and state updates. Two-customer browser test verifies the second customer's saved products survive prior-session pending work. Server-side ownership and CSRF remain independently enforced. |
| Medium | Unsafe production host/origin/activation/secret settings were insufficiently validated at startup. | Fail-closed production boundary, explicit secret-file allowlist, matching HTTPS origins, no wildcard hosts, no unrestricted automatic forwarded headers; live checkout and notifications rejected during preparation. |
| Medium | No executable encrypted backup/guarded restore tooling existed. | Streaming authenticated encrypted restic backups, proposed cron/retention controls, isolated restore guard and real PostgreSQL recovery drill. Full coordinated off-host recovery remains a release blocker. |
| Low | SSR upstream timeouts could surface as generic server faults; database/service retry errors lacked retry guidance. | Non-client-cancellation SSR timeouts return 503; service failures include bounded Retry-After; oversized requests preserve 413 semantics. |
| Low | Logs/traces could retain unnecessary request URL/query/client address metadata. | Template/status/duration metrics, generated correlation IDs, quieter DB/client logs, trace processor removes URL/query/address/SQL tags before export; private gateway access logs disabled. |
| Low | Unused native architectures inflated the API publish output; nested generated state was not explicitly excluded from the Docker context. | Linux x64 framework-dependent publishing, locked runtime target, and nested `.local`, `.tools`, `.env`, private keys and certificates excluded. No secrets are baked into the release image. |

## Authorization and isolation review

| Surface | Boundary checked |
| --- | --- |
| Public catalog, variants, media and availability | Only published products/live variants and published collections; cost/SKU/private storage keys excluded; archived/draft purchase rejected. |
| Admin catalog/inventory | Staff cookie plus CatalogWrite/InventoryWrite, HTTPS and unsafe-method CSRF; stale writes and duplicate operations rejected. |
| Orders, shipping, COD, discounts and operational counts | Explicit Admin/Fulfillment policies as appropriate; audited transitions, confirmation and financial acknowledgement; no anonymous administration route. |
| Customer profile, addresses, wishlist and order history | Separate Customer cookie/policy; database ownership predicates, version checks and no-store private reads. |
| Guest orders and tracking | Original opaque cart proof or hashed expiring random tracking grant; predictable order number alone cannot read an order. Email/phone matching never proves ownership. |
| Recovery and newsletter | Generic recovery responses, bounded one-use stamp-bound tokens, explicit consent/double opt-in, token hashing and fragment URLs; no administrator recovery through customer endpoints. |
| CMS and private uploads | ContentEditor/Admin, CSRF and versioned drafts; explicit publish approval, separate published snapshot, decoded/reencoded bounded raster uploads, private masters and visibility checks for derivatives. |
| Background jobs | Persistent PostgreSQL outbox/reservations, bounded batches, SKIP LOCKED for deliveries/cleanup, idempotent inventory transitions, persisted backoff, no real test adapter sends. |

The route-metadata regression checks every registered `/api/v1/admin` route for
an explicit policy and rejects any anonymous override. PostgreSQL/browser suites
exercise unauthorized requests, role restrictions, cross-customer addresses/orders,
token expiry/reuse, CSRF, draft assets, stock concurrency and immutable history.
These checks do not imply a formal proof against every possible malicious input.

Passwords retain the existing Identity complexity policy and 600,000-iteration
hashing; cookies remain HttpOnly, Secure and SameSite Strict. Role/active/security
stamp checks take effect on subsequent requests. No bearer token is stored in
browser storage. Only public wishlist slugs and a non-authorizing checkout
idempotency UUID are persisted client-side. Customer data is excluded from SSR
transfer state. No new third-party client library was introduced.

EF raw SQL was reviewed at its boundaries: runtime values are parameterized;
identifier interpolation is confined to internally generated, guarded disposable
test database names. Product/category pagination, fixed-query projections and
full-text search reuse existing indexes. The 5,000-product EXPLAIN measurements
showed small-table sequential scans rather than a missing-index emergency; no
speculative index or destructive migration was added. Revisit plans at production
cardinality and after normal vacuum/analyze, and monitor lock/deadlock/pool metrics.

Root services own bounded HTTP calls or dispose subscriptions; route streams use
Angular destruction handling. Redis connections, image streams and native bitmap
resources are disposed. Native image decode concurrency remains bounded. No
confirmed unbounded-memory leak was found in the reviewed paths; this is not a
long-duration production soak-test result.

## Open release conditions

- **High / blocked:** approved email provider and actual delivery tests are absent.
  Password recovery and newsletter confirmation cannot be called production-ready.
- **High / blocked:** approved legal copy/contact details, shipping geography/rates,
  COD fees and confirmation/expiry decisions are absent; checkout stays disabled.
- **High / blocked:** independent object/database/key backup, full coordinated
  disaster restore, key escrow and operational handover remain unverified.
- **High / condition:** enforce an approved staff access/MFA strategy before public
  administration. Existing code refuses to bypass enabled two-factor authentication,
  but enrollment/challenge UI and recovery procedures are not implemented. Use a
  restricted approved administrative network pending a reviewed solution.
- **Medium / condition:** customer email ownership is not attested by a configured
  confirmation provider. Identity email changes and actual account erasure remain
  separate verified/retention workflows. Guest orders remain protected independently.
- **Medium / condition:** single-node database/storage, operator TLS/secret ACLs,
  disk encryption, production resource limits, off-host access and real monitoring
  alert delivery need staging and owner approval. Rate limiting is process-local;
  keep one API instance until an approved shared edge/distributed limit is verified.
- **Low / tracked:** any remaining vendor advisory without a fixed package is
  recorded in image-security evidence; rescan and obtain an explicit release risk
  decision. Do not suppress vulnerabilities or claim a clean image without results.
  The final API image retains **CVE-2025-5222 / libicu74 / LOW**, with no fixed
  vendor package reported. Other prepared images have no detected findings; Garage
  exposes no detectable OS/package inventory, so that scan is not complete vendor
  dependency assurance. Vendor provenance/SBOM review remains an operational condition.

No real messages, cloud deployment, domain configuration, production secrets,
administrator changes or checkout activation were performed. Source secret
scanning excludes generated/ignored local state and explicit public CI constants;
it is not a forensic audit of personal files or secrets outside this repository.

## Primary references

- [ASP.NET Core proxy trust](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0)
- [Angular security and CSP](https://angular.dev/best-practices/security)
- [Official Node 24.22.2 release](https://nodejs.org/en/download/archive/v24.22.2)
- [Official NGINX releases](https://nginx.org/en/download.html)
- [Official .NET chiseled images](https://github.com/dotnet/dotnet-docker/blob/main/documentation/ubuntu-chiseled.md)
- [PostgreSQL pg_dump](https://www.postgresql.org/docs/18/app-pgdump.html)
