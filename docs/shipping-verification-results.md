# Shipping configuration verification results

Completed **12 November 2026, Asia/Karachi**. No deployment or live checkout
activation. No changes to existing administrator credentials or customer data;
no real orders or inventory were created. Existing business record counts
remain unchanged. Only isolated test databases contain synthetic approved
coverage, active rates and orders, and those databases were cleaned up.

## Completed work

- Reviewed the staged shipping implementation, EF migration, checkout integration,
  admin workbench and tests. This repository has no initial commit yet: the
  existing project is staged as additions, so there is no earlier committed
  shipping revision to compare. Historical phases were retained.
- Confirmed the workbench sends only permitted API input fields. Courier
  updates exclude identifiers/version metadata; coverage updates exclude
  response-only metadata; tariff updates exclude `id` and `version`. Versions
  are sent in `If-Match` headers. Strict unknown-property rejection remains on.
- Confirmed the higher login allowance is confined to the disposable
  `CatalogBrowserHost` fixture. Production retains its default five login
  requests per minute. Admin authorization, HTTPS, CSRF and version checks
  remain enforced; no production security control was relaxed.
- Added separate screenshot/evidence output paths so rerunning verification
  preserves the earlier Phase 11 visual evidence. Retained the test-only
  shipping fixture load wait and explicit accessible select labels.
- Extended PostgreSQL assertions to reject changes away from PK, Lahore,
  PKR or Cash on Delivery. Import validation also rejects null rows and
  control characters rather than producing an internal error.
- Documented actual rate entry, directory imports, locality overrides,
  enable/disable controls, approvals and remaining limits in the
  [shipping operator guide](nationwide-shipping.md). Updated the earlier
  business checklist to distinguish its historical observations from this setup.

## Saved development configuration

The intended local Compose database is **`ripplers`**, used by the existing
environment loader and migration script. Direct read-only checks confirmed:

| Item | Result |
| --- | --- |
| Origin, destination country, currency, payment | Lahore, PK, PKR, COD |
| Pakistan regions | 7 |
| Starter cities | 34; all disabled; not an exhaustive serviceability directory |
| Zones A / B / C | Present; all disabled |
| Provisional customer shipping amounts | Rs. 200 / 250 / 350 |
| Rate rows | 3 legacy zone templates + 9 courier/zone drafts; all inactive and unapproved |
| Courier candidates | Leopards, PostEx, TCS; all disabled |
| Verified coverage / registered localities | 0 / 0 |
| Approved packaging weight | Unset |
| Checkout database policy | Disabled |
| Application activation approval | False |
| Existing users / customers / orders | 1 / 0 / 0, unchanged |
| Products / variants | 1 / 3, unchanged |
| Stock on hand / reserved / movements | 0 / 0 / 0, unchanged |

The existing product's publication state was not altered. Public options return
the seven regions, **zero enabled cities**, and disabled checkout. Geographic
presence does not claim Leopards/PostEx/TCS coverage. Unsupported destinations
cannot obtain a valid national shipping quote or create an order.

## Migrations and backend verification

`20261110212829_NationalShipping` is generated and applied, including courier,
locality and coverage tables, tariff fields, scope checks, indexes and
city/locality relationship constraints. All **10 migrations** appear in the
development migration history. Rerunning `scripts/migrate.ps1` reports:
“No migrations were applied. The database is already up to date.”
`dotnet-ef migrations has-pending-model-changes` reports no model changes.
No migration was rolled back and no development data was reset.

The full Release solution build succeeded with **0 warnings, 0 errors**. The
final complete backend test run passed **154 tests, 0 failed, 0 skipped** in
1 minute 56 seconds. These run against real PostgreSQL, with Redis and Garage
where required, rather than in-memory persistence. Evidence:
`.local/shipping-build-final.log`, `.local/shipping-backend-final.log`,
`.local/shipping-migration-final.log`, `.local/shipping-model-final.log`, and
`tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-12_01_03_47_net10.0.trx`.

Shipping-specific assertions cover:

- Inactive, idempotent Pakistan setup; preservation of existing records.
- Atomic directory imports, disabled new destinations and immutable identities.
- Administrator-only access, required version headers and approval prerequisites.
- PK/Lahore/PKR/COD profile restrictions.
- Weight-step boundaries, maximum parcel weight, packaging and variant weights,
  COD percentages/basis, free-shipping calculation and authoritative totals.
- Disabled, expired, unsupported and overweight destination rejection with no
  successful order or reservation side effects.
- Required locality selection, postal-code matching and missing-weight rejection.
- Remote Zone C overrides and prevention of city-wide fallback around a
  disabled/expired specific locality record.
- Stale quote invalidation after configuration changes, frozen order shipping
  snapshots and configuration locking against final order transactions.

The existing authentication, CSRF, inventory concurrency/reservations, order
lifecycle, catalog and recovery tests also remain passing.

## Production Angular builds

| Application | Result | Initial raw / estimated transfer |
| --- | --- | --- |
| Storefront, including SSR | Passed | 334.26 kB / 95.26 kB |
| Administration | Passed | 302.72 kB / 84.94 kB |

Both retain nonblocking 300 kB initial-budget warnings: storefront exceeds the
warning by 34.26 kB; admin by 2.72 kB. No budget was increased to hide them.
Shipping remains a lazy admin route (38.80 kB route chunk). This verification
does not claim a new Lighthouse score or performance target result.
Build evidence: `.local/shipping-production-builds-final.log`.

## Complete browser results

Real Microsoft Edge, production frontend bundles and isolated real PostgreSQL
fixtures were used. No owner login, password, cookies or tokens were reused.

| Command | Passed | Coverage |
| --- | --- | --- |
| `npm test` | 22 | Foundation, public navigation, security and empty states; desktop/mobile |
| `npm run test:catalog` | 30 | Catalog, filters, variant selection, metadata, SSR/hydration; desktop/mobile |
| `npm run test:admin` | 6 | Product editing/uploads/publication, inventory, shipping workbench; desktop/mobile |
| `npm run test:shopping` | 4 | Cart persistence, quotes, COD orders, ownership/idempotency; isolated desktop/mobile |
| `npm run test:orders` | 4 | Shipping settings, fulfillment, cancellation/return, stock and COD reconciliation |
| `npm run test:engagement` | 4 | Customer accounts, coupons, CMS, local notifications and session isolation |
| `npm run test:visual` | 4 | Full journey at desktop 1440, tablet 768, mobile 390, narrow 320 pixels |
| **Total distinct suite cases** | **74** | **0 failed, no retries configured** |

An additional fresh-fixture mobile shipping run passed to capture inactive
mobile drafts before synthetic configuration. It repeats one case from the 74.
All fixture databases were removed by their guarded cleanup; zero guarded
`ripplers_test_<uuid>` databases remained after verification.

The shipping browser flow imports a synthetic city, saves courier/coverage/
weight/COD settings, reloads persisted configuration, calculates 600 g + Rs.
1000 merchandise as shipping Rs. 250 + COD Rs. 35 = **Rs. 1285**, and disables
the city again to verify exclusion from public options. Console errors and
horizontal overflow checks pass. Those active synthetic settings never enter
the development database.

The full visual journey checked **136 page/state captures** across four widths,
with **0 automated accessibility violations, 0 horizontal overflows, 0 broken
images and 0 captured console/page errors**. Automated accessibility is not a
complete manual accessibility certification. Logs are
`.local/shipping-final-test*.log`; detailed visual checks are
`.local/shipping-visual/checks-*.json`. Historical Phase 11 captures were retained.

## Screenshots and preview URLs

- [Shipping administration](https://localhost:7080/admin/shipping)
- [Admin login](https://localhost:7080/admin/login)
- [Storefront, same-origin HTTPS](https://localhost:7080/)
- [Direct storefront SSR](http://localhost:4200/)
- [API readiness](https://localhost:7080/health/ready)
- [Screenshots: inactive desktop/mobile drafts and synthetic comparisons](visual-qa/shipping/README.md)

The local API/admin HTTPS preview, SSR server and PostgreSQL/Redis/Garage are
running. The existing read-only browser preview script verified trusted TLS,
HTTP 200 homepage/readiness/options, PKR, disabled checkout and HTTP 401 for
anonymous administrative operations. See
[preview evidence](verification/shipping-preview.json) and
[configuration checks](verification/shipping-configuration-checks.json).

## Remaining issues and owner decisions

No failing test or pending migration remains. The two bundle warnings above
remain. Operational limits: locality/coverage retrieval is capped at 500 per
city; directory import is JSON rather than CSV. Automatic volumetric pricing,
separate tax/fuel/remote surcharge rules, courier API booking/labels/webhooks,
COD merchant value caps and automated settlement/coverage refresh are not
implemented. Existing manual order/COD operations remain available.

Before any separately approved activation, provide merchant coverage/exclusion
files and written rate/COD contracts for the selected courier(s); actual weight
slabs and maximums; taxes/surcharges and responsibility; delivery windows and
day definitions; verified packaging/product weights; Lahore pickup/return
address and operating arrangements; stock-hold/COD confirmation and return
procedures. See the [step-by-step guide](nationwide-shipping.md) for entry.

All provisional shipping rates remain inactive. No claim is made that all
Pakistan localities are serviceable. Work stops here for owner review.
