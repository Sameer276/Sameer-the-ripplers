# Phase 6 — inventory and variant management

Implemented and verified on **9 November 2026 (Asia/Karachi)**. Phase 7 checkout
has not started. Angular, ASP.NET Core, PostgreSQL and Redis are retained, as are
the existing admin and storefront designs. No application administrator, product,
variant or stock was created by Phase 6 verification. Test records and identities
exist only in guarded disposable PostgreSQL databases.

## Implementation and audit findings

The audit reused the existing `InventoryService`, balances, reservations,
allocations, append-only movements, variant options, per-variant thresholds,
tracking flags, catalog editor and authorization/session infrastructure. There
are no duplicate inventory entities or a replacement variant generator.

The existing atomic stock predicates, transaction/savepoint support, sorted
allocation locking, advisory operation locks and movement constraints already
prevented last-unit overselling. The audit found missing parent-publication
checks and an automatic expiration runner. These are now implemented:

- Reserve/commit acquire product, variant and location locks before checking
  current state. Both require an Active parent, a tracked non-retired variant,
  positive price and enabled location. Draft/archived products cannot reserve or
  commit even if a hold was created before archival. Commitment rechecks expiry
  after potentially waiting on product locks.
- Reserve requests remain all-or-nothing across locations/products. Duplicate
  reservation keys with identical canonical allocations/expiry return the
  original state; changed requests or keys reused across adjustment/reservation
  operation types conflict. Replaying a finalized hold does not reactivate it.
- Commit, release and expiry serialize on the reservation key. Repeating the
  same terminal transition succeeds without a second ledger entry; competing
  terminal states conflict. Release/expiry remain possible after archival,
  tracking disablement or location disablement.
- A scoped background worker scans up to 100 due holds on startup and each poll.
  It calls the same transactional service, tolerates competing workers and
  retries failed holds without deleting history. A failed individual item does
  not prevent the remaining batch from being attempted.
- Adjustment writes require an authenticated actor, explanation, a nonzero
  bounded whole-unit delta, the balance version and a UUID `Idempotency-Key`.
  Retrying the same operation returns the persisted receipt before checking its
  old version. Changed payload/actor conflicts; a new stale request returns 412.
  Relative adjustments cannot consume reserved units or create negative stock.
  Missing balances are initialized to zero transactionally, then changed through
  the ledger. Invalid operations leave no new balance or history behind.
- Existing catalog-editor adjustments also use the same service and now add an
  inventory audit event. Manual hold releases record their actor/reason. All
  balances retain PostgreSQL xmin concurrency protection, and database triggers
  continue to prevent movement/audit UPDATE or DELETE.

`20261109151536_InventoryManagementIndexes` adds a partial unique adjustment-key
index and an index for per-variant history pagination. All **six** migrations are
applied locally; the EF model has no pending changes. The migration changes only
indexes and creates no inventory/account records.

## Admin screens and use

| Page | Local URL |
| --- | --- |
| Sign in | https://localhost:7080/admin/login |
| Inventory | https://localhost:7080/admin/inventory |
| Reservations | https://localhost:7080/admin/inventory/reservations |
| Existing catalog | https://localhost:7080/admin/products |
| Storefront | http://localhost:4200/ |
| OpenAPI JSON | https://localhost:7080/openapi/v1.json |
| API readiness | http://localhost:5080/health/ready |

Sign in with your existing account, choose **Inventory** in the sidebar, search
by title/SKU and open a size/color row. The detail view shows each location's
on-hand, reserved and available units, plus paginated movement history with
operation, actor, timestamp, deltas and reason. Select an enabled adjustment
location, enter a signed quantity change and required explanation, then choose
**Record adjustment**. Errors retain the input; uncertain network retries reuse
the same key while the page remains open. After a full browser reload/closure,
inspect balances/history before recreating an uncertain adjustment.

Set **Low-stock threshold** on the same page, then use **Low stock alerts** in
the inventory list. Existing product-editor threshold controls remain supported.
Thresholds compare total available units across enabled locations. Location
filters select variants held at that location; displayed totals/alerts still
refer to all enabled locations. Drafts, archived products, untracked and retired
variants do not generate alerts. A threshold of zero flags out-of-stock items.

Use **Reservations** to filter state and inspect holds. Enter a release reason
and confirm **Release hold** for an Active reservation. New reservations and
commitment are internal application-service foundations; no customer checkout,
public reservation endpoint or manual stock commitment flow is exposed.

Admin, CatalogManager and Fulfillment roles can use inventory endpoints/pages.
HTTPS, the existing staff cookie and identity-bound CSRF protect all mutations.
CustomerSupport is denied. Catalog editing retains its narrower existing policy;
Fulfillment users land on Inventory after sign-in. Staff roles can inspect stock
but cannot create locations unless their existing catalog role allows it.

## Configuration and API

Configuration defaults in `services/api/appsettings.json`:

```json
"Inventory": {
  "LowStockAlertsEnabled": true,
  "ExpiryPollSeconds": 15
}
```

Environment overrides are `Inventory__LowStockAlertsEnabled` and
`Inventory__ExpiryPollSeconds` (clamped to 1–300 seconds). The worker uses durable
PostgreSQL state, so restart does not lose holds. Expired units remain reserved
conservatively until a successful worker/manual transition; commitment is denied
immediately after expiry. Large backlogs may take multiple batches. Production
operators should monitor overdue Active holds and worker warnings.

| Method | `/api/v1/admin/inventory` path | Behavior |
| --- | --- | --- |
| GET | `/variants?q=&stock=all\|low\|out&locationId=&page=&pageSize=` | Paginated projected variant totals and alert configuration |
| GET | `/variants/{id}` | Variant, enabled/disabled locations and exact balance versions |
| GET | `/locations` | Existing locations, no location creation |
| POST | `/variants/{id}/adjustments` | `{locationId, delta, reason, version}`; UUID `Idempotency-Key` required |
| PUT | `/variants/{id}/threshold` | `{lowStockThreshold}`; quoted variant-version `If-Match` required |
| GET | `/movements?variantId=&locationId=&page=&pageSize=` | Immutable history, newest first with a stable tie-breaker |
| GET | `/reservations?state=&page=` | Paginated hold status/units/expiry |
| POST | `/reservations/{id}/release` | `{reason}`; reservation ID supplies transition idempotency |

List/history page sizes are bounded to 48. Adjustment deltas and alert thresholds
are bounded to 1,000,000; reasons to 500 characters. Existing Problem Details
responses handle validation, CSRF, authorization, conflicts and stale versions.
SQL projections and bounded split queries avoid per-row inventory requests.

Stock/availability are deliberately **not cached in Redis**. Public catalog,
availability, home and SSR reads use PostgreSQL, with `no-store` responses; there
is no stale stock cache to invalidate. Existing committed catalog revision
invalidation still covers cached taxonomy and threshold/metadata updates. Browser
selection/Refresh availability queries current stock, while an already-open page
is not a real-time push subscription.

## Verification

| Check | Final result |
| --- | --- |
| Backend Release build | Passed; zero warnings/errors |
| PostgreSQL backend integration tests | **58 passed**, 0 failed, 0 skipped (11 new tests) |
| Angular storefront production build | Passed; 325.13 kB initial |
| Angular admin production build | Passed; 297.83 kB initial, inventory routes lazy |
| Catalog + inventory admin browser journeys | **4 passed**, desktop + Pixel 7 |
| Existing populated catalog browser journeys | **30 passed** |
| Foundation desktop/mobile browser journeys | **20 passed** against an isolated empty PostgreSQL storefront |
| Migration/model consistency | Six applied, no pending model changes |
| Test cleanup | Disposable databases/owned Garage objects removed |

Integration coverage includes concurrent adjustment/reservation exhaustion,
concurrent duplicate keys, all-or-nothing allocation, reversed multi-product
lock order, commit/release races, replay safety, expired commitment, parallel
expiry workers, disabled locations/alerts, authorization/HTTPS/CSRF, adjustment
receipts/reasons/actors, stale versions, initial balance rollback, paging and
fresh public stock after adjustment/reservation/release. Lock-wait tests observe
actual PostgreSQL waits before committing archival or advancing the clock.

Browser tests simulate a server-committed adjustment whose response is lost,
then verify the unchanged retry key, exactly one added movement and exact stock.
They test threshold filters, excessive removal rejection, public stock display,
manual release, archived public exclusion, mobile widths and unexpected browser
runtime/console errors. The fixture server seeds only disposable TEST holds for
release checks. The foundation runner now owns an empty disposable store instead
of assuming the owner's current catalog is empty.

Issues found and fixed during verification: PostgreSQL xid/integer COALESCE in a
new balance projection; first/replay timestamp precision mismatch; ambiguous
select labels; an overly broad table assertion; mobile grid expansion from
unbroken history IDs. A build initially retried locked fixture binaries; the
final build ran after fixture shutdown and finished cleanly. No failures remain
in the final runs.

Reproduction from VS Code PowerShell, with local PostgreSQL/Redis/Garage running:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
npm.cmd run build
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd run test:admin
npm.cmd run test:catalog
npm.cmd test -- --workers=4
```

Run fixture-based browser suites sequentially: they share ports 5085/7443/4300.
The API on 7080 must also be running for the foundation suite's anonymous admin
access checks. Keep the normal API and storefront terminals running for review.

## Remaining limits

- No cart, checkout, order placement, purchases or order-linked stock commitment
  UI. Those belong to Phase 7 and later.
- Low-stock alerts are current dashboard views/badges, not email/SMS or a pushed
  notification service. Browser refresh is required to observe other sessions.
- Location creation remains in the existing catalog editor; transfers, purchase
  orders, warehouse disablement and automated replenishment are not added.
- The existing 300 kB storefront warning remains (325.13 kB); no new performance
  score/latency claim is made. No real stock load test or production deployment
  was performed.
- No ledger deletion or silent reconciliation. Products with movement history
  must be archived, and mistakes corrected with compensating adjustments.

Locking and worker implementation were checked against the primary references:
[PostgreSQL 18 row locking](https://www.postgresql.org/docs/18/explicit-locking.html)
and [ASP.NET Core scoped background tasks](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services?view=aspnetcore-10.0).
