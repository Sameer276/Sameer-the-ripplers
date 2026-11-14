# Phase 5 — catalog administration review

Implemented and verified locally on **9 November 2026 (Asia/Karachi)**. Phase 6 has
not started. The existing Angular / ASP.NET Core / PostgreSQL architecture and
storefront homepage design are preserved.

## Local review

| Application | URL |
| --- | --- |
| Secure Angular admin | https://localhost:7080/admin/ |
| Products / new product | https://localhost:7080/admin/products · /admin/products/new |
| Categories / collections | https://localhost:7080/admin/categories · /admin/collections |
| Storefront | http://localhost:4200/ |
| Public product catalog | http://localhost:4200/products |
| API documentation (OpenAPI JSON) | https://localhost:7080/openapi/v1.json |
| Dependency readiness | http://localhost:5080/health/ready |

`http://localhost:4201` redirects to API HTTPS. At the initial Phase 5 handoff the
real database had **five applied migrations, zero products and zero user accounts**.
Subsequent owner setup provisioned the first administrator; do not provision again
when that account already exists. Current owner-assisted verification is documented
in [the dashboard verification guide](admin-dashboard-verification.md).
There are no seeded credentials or real merchandise. Provision a new installation's owner account locally using the existing hidden
password prompts; first trust the developer HTTPS certificate. Follow the exact
[PowerShell setup and first clothing product guide](phase-5-admin.md).

All automated staff/product creation happened in guarded `ripplers_test_<uuid>`
PostgreSQL databases with fixture-owned Garage key prefixes. Those databases and
objects were removed after verification. No mock catalog or fake storage replaced
the create/upload/publish/customer-detail workflow.

## Implemented

- Existing Identity cookie login/logout, restoration, two-hour expiry handling,
  guards, role restrictions, forbidden state and memory-only identity-bound CSRF.
  Admin/CatalogManager policies protect every catalog write; HTTPS and CSRF apply
  to media uploads too. Logout revokes replayed sessions through security stamps.
- Server-side product search, status/category/availability filtering, pagination,
  thumbnails, prices, inventory, creation dates and edit/duplicate/archive/delete.
  Error/loading/empty states distinguish an unavailable API from an empty store.
- Reactive two-column editor with title, Tiptap rich descriptions, publication,
  category/subcategory/collections, vendor/type/tags, PKR pricing/compare-at/cost/tax,
  SKU/barcode, tracking, available quantities, thresholds and continue-selling flag.
  Shipping dimensions, weight, origin, HS code, fit guide and SEO preview are stored.
- Cartesian size/color generation, up to 100 combinations, per-variant prices/SKUs/
  stock and optional images. Duplicate combinations/SKUs are rejected. Retired
  variants retain identities/history and can be restored. Stocked variants cannot
  be removed; products with inventory history must be archived.
- Real private S3-compatible Garage uploads with byte decoding, format/size/pixel
  limits, orientation normalization, stripped metadata, GUID names and responsive
  WebP derivatives. Ordered images, primary image, alt text, removal, owned copies
  on duplication, rollback compensation and durable retrying outbox cleanup.
  Legacy images without derivatives show an unavailable preview instead of a broken
  thumbnail. AVIF encoding is not enabled.
- Product/variant/organization/stock/media metadata saves commit transactionally.
  Product and balance versions prevent stale overwrites. Stock adjustments reuse
  the existing append-only ledger. Variant locks coordinate tracking/retirement
  with the existing reservation service; no overselling bypass was added.
- Existing PostgreSQL revision invalidation refreshes Redis taxonomy cache keys.
  Stock and product prices remain authoritative PostgreSQL reads. Public DTOs hide
  drafts, private masters, costs, SKUs and warehouse/account details. Public image
  streaming checks current publication; archival/removal stops anonymous access.
- Customer detail pages render derived, server-validated rich text with Angular's
  sanitization and display variant-specific gallery images on selection. Editing
  a title keeps an existing slug stable. Explicit slug changes do not create redirects.

The screenshot directory requested in the brief was absent. The four unique
screenshots supplied inline and the existing design blueprint were reviewed;
[reference provenance and differences](references/admin/README.md) are recorded.
The dark sidebar, rounded white panels and primary/organization columns remain.
Variants use expandable cards on mobile; Shopify branding/metafields/AI features
are not copied.

## Verification

| Check | Result |
| --- | --- |
| Backend Release solution build | Pass, zero warnings/errors |
| PostgreSQL backend integration tests | **47 passed**, zero skipped |
| Angular admin production build | Pass, 296.79 kB initial; editor route lazy |
| Angular storefront production build | Pass, 325.13 kB initial; warning remains |
| Existing desktop/mobile foundation journeys | **20 passed** |
| Existing populated-catalog browser journeys | **30 passed** |
| New real admin → Garage → storefront journeys | **2 passed**, desktop + Pixel 7 |
| Migration application / model consistency | Five migrations applied; no pending model change |
| Test data cleanup | No remaining disposable test databases |

Backend coverage includes identity, HTTPS/CSRF/roles, expiry/revocation, reservation
safety, CRUD/publication/archival/duplication/deletion, taxonomy assignments/cycles,
versions, twelve combinations, SKU uniqueness, stock bounds, rich-text rejection,
upload size/type/dimensions, media ownership, variant-image copies, private/public
visibility and actual physical Garage deletion. Existing Redis invalidation tests
continue to run against Redis.

Browser journeys sign in with ephemeral, runtime-generated test credentials;
restore the session; create a draft/category/collection/location; upload an actual
image; generate twelve variants; assign stock; verify draft 404; publish; select
size/color and verify price/availability; edit and verify the public update; sign
out and confirm protected navigation. No unexpected page/console errors or failed
requests remain. Desktop/mobile layouts were visually inspected; viewport captures
are under `.local/phase5-preview/`. Credential entry never enters retained traces,
videos or screenshots.

CI configuration now starts a real ephemeral Garage instance for upload tests and
includes the admin browser workflow. Hosted GitHub CI itself was not run here.

## Performance and dependency review

Lighthouse 13.6.0, Edge 157, Windows, fresh browser/cold cache, warm SSR/API. Three
default simulated mobile trials per page and one desktop preset:

| Page | Mobile score | Median mobile LCP | CLS | Desktop score |
| --- | --- | --- | --- | --- |
| Homepage | 98 | 2.453 s | 0 | 100 |
| Listing | 98 | 2.318 s | 0 | 100 |
| Product | 99 | 2.151 s | 0 | 100 |

Accessibility and best-practices scores were 100 in these runs. Mobile median TBT
was 0 ms. These are local lab results, not field INP or production guarantees.
Populated measurement pages use explicitly isolated catalog/conceptual-image
fixtures; the new admin workflow separately verifies real processed uploads.
[Portable metrics](verification/phase-5-metrics.json) retain individual trials.

The 300 kB storefront warning was investigated without raising its budget. Its
initial total is 325.13 kB (90.64 kB estimated transfer), below the 350 kB hard limit.
Angular core/router/hydration dominate the shared chunk; the new rich HTML display
also requires Angular's sanitizer. Tiptap has **no inputs in the storefront build**
and is lazy within the separate admin editor. Further reduction is outstanding;
security and SSR/hydration were retained. [Bundle analysis](verification/phase-5-bundle.json).

`npm audit --omit=dev` reports **zero runtime advisories**. Full npm audit reports
16 moderate development-tool dependency advisories through the existing Angular
CLI glob/minimatch chain; no high/critical findings. No force update, framework
downgrade or unverified major dependency override was applied.

## Remaining owner actions and scope limits

- Trust the local developer certificate and provision/verify the first real admin
  in your own PowerShell terminal. No password has been generated for you or saved.
- Supply real merchandise, original photography, approved size guides, business
  identity and policies. The real storefront remains empty until you publish.
- Production TLS, hostnames, least-privilege storage credentials and protected,
  durable data-protection keys remain deployment configuration. The legacy HTTP
  Compose admin profile is for public preview only. A production API can opt into
  same-origin admin hosting through `Admin:StaticRoot` and `Admin:HttpsOrigin`.
- Continue-selling and tax settings are persisted configuration; checkout/oversell
  orchestration and tax calculation are not enabled. Thresholds do not send alerts.
- Cart, checkout, orders, custom metafields, staff-account UI, recovery/MFA UI and
  AVIF encoding are outside this phase. No fake checkout or fabricated sales data.

Stop at Phase 5 for owner review.
