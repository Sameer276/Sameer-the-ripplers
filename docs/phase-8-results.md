# Phase 8 — orders, shipping and COD

Phase 8 extends the existing Phase 7 orders/shipping tables and Phase 6 inventory
service. Phase 9 is not started. No administrator credentials, real products,
customer orders, stock or business delivery rates are created by this phase.

## Review locally

| Page | URL |
| --- | --- |
| Dashboard | https://localhost:7080/admin/ |
| Orders | https://localhost:7080/admin/orders |
| Shipping settings | https://localhost:7080/admin/shipping |
| COD management | https://localhost:7080/admin/cod |
| Storefront | http://localhost:4200/ |
| Checkout | http://localhost:4200/checkout |
| OpenAPI | https://localhost:7080/openapi/v1.json |

Keep the API and SSR processes running. From the repository root in VS Code
PowerShell, use existing scripts:

```powershell
docker compose up -d --wait postgres redis storage
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

In a second terminal, after the production build:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-storefront.ps1
```

Sign in with your existing administrator. No account provisioning or password
change is needed. Orders and COD pages also permit the existing Fulfillment role;
financial writes and shipping configuration require Admin. Other staff cannot
read orders, customer search results, addresses or cash metrics.

## Orders and stock lifecycle

The primary sequence is PendingConfirmation → Confirmed → Processing → Packed →
Shipped → Delivered. Shipped orders can become DeliveryFailed and be shipped again,
or become Returned. Delivered orders can become Returned. Invalid jumps are 409.

- Placement retains the existing stock reservation and immutable product/price,
  delivery and monetary snapshots. Payment is Uncollected.
- Confirmation atomically commits the active, unexpired reservation, deducting
  on-hand and reserved quantities exactly once. Committed allocations no longer
  expire; confirmed orders keep their purchased units even if catalog stock changes.
- Pending reservations expire under the existing worker. Release/expiry cancels
  the pending order in the same transaction and reverses discount redemption.
  Confirmation after the deadline fails even before the worker runs.
- Pending cancellation releases the hold. Confirmed, Processing and Packed orders
  may be cancelled by reversing the original committed allocations, including if
  their product was subsequently archived or their location disabled. The original
  ledger remains intact; reversals are separate reasoned movements.
- Shipped, DeliveryFailed, Delivered and Returned orders cannot use cancellation.
  A return does **not** restore sellable stock. An authorized inspection action,
  with an explicit all-units-sellable acknowledgment and inspection reason, may
  restore the entire return once, to the original allocation locations. Damaged
  or partial returns must remain unrestocked; partial inspection/quarantine
  quantity workflows are not implemented.

Actions POST to `/api/v1/admin/orders/{id}/actions` with a UUID Idempotency-Key,
quoted xmin If-Match, action and reason. The order row serializes competing
decisions. Replays of the same staff/key/body succeed before stale-version checks;
key reuse with a different payload/staff is rejected. Inventory reverse keys are
namespaced to the order, so reusing a key on two orders cannot skip stock restoration.
Every state transition has history; shipment, COD and inspection actions have
separate append-only histories plus staff audit records. Financial and private
order responses are no-store. Existing stock revision triggers invalidate public
catalog cache keys; cached data is never the inventory authority.

Orders support indexed number/name/phone search, status/COD/date filters, stable
server pagination and debounced search. Date range end is exclusive in the API;
the UI's “Through date” includes the chosen UTC day. Customer information is only
projected into protected, bounded pages or protected details. Full snapshots are
not placed into the public storefront HTML or browser storage.

## Manual shipping and COD

On a Packed order, choose Record shipment, enter the real courier name, tracking
number and shipment timestamp, then give a reason. Tracking changes, delivery,
failed delivery, re-shipment and returns retain shipment history. `ICourierProvider`
is an extension contract only: no external courier, generated tracking reference
or provider account has been configured.

COD has Uncollected, Collected, FailedCollection and Refunded states. No order or
shipping action collects money. Only an Admin can explicitly acknowledge and
record collection after delivery, with the exact expected amount, date and
reference. One collection record per order is enforced in PostgreSQL. Failed
collection, full refund after a collected return and collection reconciliation
are separate auditable actions. A refund never implicitly restocks merchandise.
Reconciliation status derives from an explicit immutable reconciliation event.
Partial payments, partial refunds and multiple remittance allocations are not
supported; no invented payment is inserted to balance an order.

The dashboard uses PostgreSQL aggregates in a consistent transaction. It separates
gross placed order value (including cancelled orders), currently delivered order
value, outstanding COD, collected COD, refunds and net recorded cash. Cancelled or
unpaid orders never count as collected cash. Top products use units from currently
delivered orders, grouped by product; returns are excluded. Private metrics query
the database directly instead of serving stale cash values from a shared cache.

## Configure real destinations and charges without activating checkout

1. Open Shipping settings. Save a **disabled** checkout policy with your approved
   pending-confirmation hold, quote validity and cart-retention settings. Technical
   defaults for quote/cart retention are shown; no hold or delivery charge is invented.
2. Enter an approved Pakistani province and city. Reusing the same names reuses
   their existing records. Geography alone does not enable delivery.
3. Add a zone, select its cities, enter explicit shipping and COD charges in PKR,
   and optionally a free-shipping threshold. Thresholds apply to the subtotal
   after discounts. Blank means no free-shipping rule; zero must be an intentional
   approved fee or threshold. A city can belong to only one zone.
4. Enter both approved estimated delivery bounds in days. Enable the zone only
   for destinations actually supported. Edit a zone later to change charges/cities,
   or disable it to remove delivery eligibility. History stays on existing orders.
   If checkout is later activated, disable it before withdrawing its last valid
   shipping configuration; the API rejects an edit that would leave active checkout
   without required delivery settings.
5. Review the readiness warnings and the isolated lifecycle verification results.
   Keep the live-checkout checkbox disabled/off while awaiting owner approval.

The server setting `Checkout:ActivationApproved` defaults to **false** in source
configuration. The owner has **not** approved activation, and it is not changed by
this implementation. Even an old enabled database policy is rendered ineffective
while this flag is false. An enable request is rejected with 403. After separate
explicit approval in a future session, an operator can configure the server-only
override `Checkout__ActivationApproved=true`; the policy still requires valid
shipping/cities/charges/delivery windows and a pending hold. Do not set the override
as part of inspecting this phase. Public quotes continue to reject unsupported
cities instead of offering silent free shipping.

Existing configuration APIs remain under `/api/v1/admin/checkout`: policy,
geography, shipping-zones and discounts; readiness and geography read endpoints
now support the screen. Aggregate edits retain existing xmin conflict checks and
the shared policy lock. Order/payment writes use HTTPS, role checks, CSRF, existing
rate limiting, input validation, parameterized queries and centralized errors.
No private payloads, cookie tokens or contact information are written to public logs.
The legacy Phase 7 pending-cancel endpoint remains compatible; the new UI uses
the stricter keyed/versioned action endpoint.

## Verification

- **107 PostgreSQL backend tests pass**, with zero failures or skipped cases. Counts and
  the final run are recorded in [machine-readable evidence](verification/phase-8-checks.json).
- **60 browser tests pass:** 2 new order/shipping/COD journeys, 4 cart/checkout,
  4 catalog/inventory admin, 30 catalog and 20 foundation cases on desktop and Pixel 7.
  Both new journeys create a persisted TEST ONLY COD order, confirm/process/pack it,
  record and update manual tracking, deliver, record collection, replay the collection
  without duplication, reconcile it and verify the stock commitment and cash ledger.
  Shipped cancellation is rejected. Test orders total PKR 1,225 using synthetic fees.
- Backend Release and both Angular production builds pass. The backend build has
  zero warnings/errors; eight migrations are applied and no model changes remain.
- The actual database retains 1 existing account, 1 product, 3 variants, zero stock,
  zero stock movements and zero customer orders. Shipping zones, business policy
  and COD records remain unset. All disposable test databases/storage are cleaned.
- Initial bundles: storefront **332.18 kB** (94.42 kB estimated transfer), admin
  **299.99 kB**. Storefront retains its 300 kB warning and stays below the unchanged
  350 kB hard limit. New admin screens and the existing rich editor stay lazy;
  removing stale sidebar markup kept the admin below its warning budget.
- Fresh [Lighthouse measurements](verification/phase-8-metrics.json): mobile score
  **98** in all three trials, median LCP **2.460 seconds**, CLS **0**; desktop score
  **100**, LCP **0.617 seconds**, CLS **0**. These measure the unchanged local
  application homepage with warm SSR/API and cold browser caches, separately from
  synthetic checkout tests. No field INP, real-customer throughput or production
  performance claim is made.
- Verification found and corrected explicit select labels/loading synchronization
  in shipping settings and an existing quantity-input blur race on mobile. Quantity
  now updates on input; final cart tests verify two units and the matching order total.
  The final browser runs report no outstanding failures/runtime errors.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
npm.cmd run build
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd run test:orders
npm.cmd run test:shopping
npm.cmd run test:admin
npm.cmd run test:catalog
npm.cmd test -- --workers=4
```

Fixture suites run sequentially because they share test ports. They create guarded
`ripplers_test_*` PostgreSQL databases and test-only staff credentials, use TEST ONLY
merchandise/contact data and synthetic rates, then remove those databases and owned
Garage objects. Existing administrator credentials and the application database
are not used to place test orders. No screenshots/traces containing authentication
or customer details are recorded by the new order suite.

Remaining scope: manual courier records only; full-order transitions/inspection,
one full COD collection and optional full refund; no partial fulfillment, item-level
returns/refunds, notifications, courier webhooks, cash-remittance batches or bank
integration. No real customer order or production load test is performed. Phase 9
customer/marketing/content features are not started.
