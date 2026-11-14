# Phase 7 — shopping cart and Pakistan COD checkout

Implementation date: **9 November 2026 (Asia/Karachi)**. Phase 8 has not started.
The existing Angular SSR/hydration applications, ASP.NET Core modular backend,
PostgreSQL, Redis, identity, catalog, media, design tokens and inventory ledger
remain in place. The audit found no existing persisted cart/order/shipping entities;
the new models fill that gap rather than replacing another implementation.

## Current local URLs

| Page | URL |
| --- | --- |
| Storefront | http://localhost:4200/ |
| Shopping bag | http://localhost:4200/cart |
| COD checkout | http://localhost:4200/checkout |
| Administration | https://localhost:7080/admin/login |
| Catalog administration | https://localhost:7080/admin/products |
| Inventory | https://localhost:7080/admin/inventory |
| API OpenAPI JSON | https://localhost:7080/openapi/v1.json |
| Readiness | http://localhost:5080/health/ready |

**The application database has no approved shipping rates or checkout policy.**
Checkout therefore shows a clear unconfigured message and creates no order.
No real delivery charges, geography, discount policy or confirmation timeout were
invented. The settings endpoints below are available to the existing administrator.

For a populated, isolated **TEST ONLY** review, run:

```powershell
Set-Location C:\Projects\the-ripplers
npm.cmd run preview:checkout
```

This opens an Edge window, creates a persisted COD test order through the actual
storefront, and prints its exact URL, normally
`http://localhost:4300/order-confirmation/RP-000000000001` in a fresh disposable
database. The preview uses synthetic contact/address data, synthetic fees and a
controlled test clock. It has no real administrator/customer accounts or courier
integration. Use that Edge window: another browser does not own its HttpOnly cart
cookie and must not be able to read the order. Preview metadata, including the
exact URL, is written to `.local/shopping-preview.json`, without cookies or PII.

Keep the preview terminal/process running while inspecting port 4300. Close its
Edge window, press Ctrl+C in its terminal, or run the following to stop and safely
drop only its guarded test database and owned storage objects:

```powershell
Set-Content -LiteralPath .local/shopping-preview.stop -Value stop
```

## Customer functionality

- Product detail and quick-view variant selectors now offer **Add to bag** with
  selected size/color/quantity and current stock validation. Header counts restore
  from the backend after initial loading; no quantity or price is trusted from
  browser storage.
- The existing modal provides a real cart drawer. `/cart` provides quantity edits,
  removal, server subtotal, thumbnails, empty/error states and continued shopping.
  Refresh preserves the guest's cart. Expired or inaccessible sessions explain
  that a new empty bag has been started. Price changes and unavailable lines remain
  visible rather than being silently accepted or discarded.
- `/checkout` collects name, Pakistan mobile, optional email, province/city,
  locality, complete address, optional five-digit postal code and instructions.
  Guest checkout requires no account. Existing valid Customer identity cookies
  associate the current cart and new orders with their Customer row; logout,
  disablement or role revocation prevents access to a bound cart/order.
- A server quote shows authoritative subtotal, discount, shipping, COD fee and
  final PKR amount. The customer reviews it before placing an order. Changing the
  form invalidates its quote; server-side price, cart or fee changes require a new
  review. A quote does not reserve stock.
- Placement creates a genuine order with a sequence-backed unique number,
  immutable item prices/options and delivery snapshots, totals, reservation FK,
  idempotency scope, UTC timestamps, status history and outbox event.
  The initial status is **Pending Confirmation**, payment **Uncollected**.
  No online payment mechanism or automatic COD collection exists.
- A lost response is recovered using the owning session and retained operation
  identifier. Replays return the saved order; another payload with the same key
  conflicts. A successful placement clears the cart transactionally. Confirmation
  reloads the persisted order and shows cancellation/expiry status when refreshed.

The frontend stores only an opaque pending-checkout UUID in sessionStorage; it
never stores names, addresses, phones, emails, prices, cookies or CSRF tokens
there. Cart identifiers are server-issued HttpOnly cookies. Private shopping data
loads only after hydration, is excluded from Angular transfer caching, and is not
embedded into SSR HTML. The confirmation URL is an identifier, not authorization:
the owning cart cookie or associated authenticated customer is still required.

## Inventory and transaction guarantees

Checkout extends the existing `InventoryService` with allocation across enabled
locations in fulfillment-priority order, then uses the same reservation service,
atomic predicates, locks, constraints and append-only ledger. It does not create
a second stock system. Untracked, retired, unpublished or nonpositive-price
variants cannot be ordered. Backorders/overselling remain disabled.

Placement locks its cart, phone abuse scope, checkout configuration, discount and
purchasable variants, recomputes the quote, and reserves stock in one PostgreSQL
transaction with the order, snapshots, discount usage, history, outbox and cart
clear. Allocation failure rolls back all those changes. Multi-location balances
use the same product → variant → location → balance ordering as catalog/inventory
operations. Duplicate keys and concurrent last-unit attempts are integration-tested.

The owner must configure the pending-confirmation window before enabling checkout.
Reservation expiry uses UTC and the existing worker. **Expiry atomically cancels
the pending order, releases stock once and reverses its discount usage.** The
existing admin Inventory **Release hold** action follows the same order-aware
path, so it cannot leave a live order without stock. Explicit cancellation races
and repeated transitions preserve one terminal outcome and one release. Order-linked
commitment is rejected until Phase 8 fulfillment supplies its approved workflow.

Order item/status history has append-only database triggers. A separate trigger
rejects mutation of order delivery, item-pricing references and monetary snapshots;
only the defined state/payment/timestamp fields may change. Current money is
calculated with server decimals and two-place rounding; shipping eligibility uses
the subtotal **after** a supported discount. No additional tax surcharge is calculated.

## Shipping, discounts and owner configuration

Configuration is deliberately backend-administered in Phase 7. A complete shipping
or order-management dashboard remains later work. All configuration writes require
the existing **Admin** role, HTTPS, staff session and `X-CSRF-TOKEN`.

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET / PUT | `/api/v1/admin/checkout/policy` | Enabled flag, required confirmation window, quote lifetime and cart retention |
| POST | `/api/v1/admin/checkout/geography` | Reuse/create approved Province and City records |
| GET / POST | `/api/v1/admin/checkout/shipping-zones` | Read/create coverage with explicit charges |
| PUT | `/api/v1/admin/checkout/shipping-zones/{id}` | Edit enabled coverage/rate with aggregate version |
| GET / POST | `/api/v1/admin/checkout/discounts` | Minimal fixed/percentage code rules, eligibility and usage limits |
| PUT | `/api/v1/admin/checkout/discounts/{id}` | Edit an existing code with its version |
| GET | `/api/v1/admin/orders/` | Paginated persisted orders, Admin/Fulfillment only |
| GET | `/api/v1/admin/orders/{id}` | Authorized snapshot/history/reservation detail |
| POST | `/api/v1/admin/orders/{id}/cancel` | Required reason; idempotent cancellation and release |

Configure in this order, using the existing signed-in HTTPS admin browser session
or an authenticated API client. Never paste passwords, cookies or CSRF tokens into chat:

1. GET policy and retain its numeric `version`. PUT a disabled policy with an
   owner-approved `pendingConfirmationMinutes` and quoted `If-Match` version
   (`"0"` only for an absent initial setting). `quoteMinutes` defaults to 10 and
   `cartDays` to 30 as configurable technical lifetimes. The pending window has
   **no business default** and must be 1–10080 minutes before enabling checkout.
2. POST geography `{province, city}` with verified Pakistan names. Record the
   returned province/city IDs; city/province membership is validated at checkout.
3. POST a zone `{name, cityIds, enabled, shippingFee, freeShippingThreshold, codFee}`.
   Supply the approved shipping and COD charges explicitly, including an explicit
   zero when genuinely approved. Omitted charges are rejected. A null free-shipping
   threshold means no threshold is configured. Each city belongs to one zone and
   each zone has one unambiguous current rate; there are no guessed courier fees.
4. Optionally configure a discount `{code, kind, value, minimumSubtotal, usageLimit,
   enabled, startsAt, endsAt}`. Kind is Fixed (0) or Percent (1). Codes do not stack.
   Dates are UTC; usage is checked/redeemed transactionally and reversed on cancellation.
5. GET policy again and PUT `enabled:true` with its current quoted `If-Match`.
   Edit zones/discounts with the current versions returned by their GET endpoints.
   Do this only when the owner approves coverage, charges, timing and customer-facing
   policies. Disabled/unconfigured or unsupported cities return an explicit error.

Example request shapes, **not approved business values**:

```text
PUT /api/v1/admin/checkout/policy
If-Match: "<CURRENT_VERSION>"
{ "enabled": false, "pendingConfirmationMinutes": <APPROVED_MINUTES>,
  "quoteMinutes": 10, "cartDays": 30 }

POST /api/v1/admin/checkout/shipping-zones
{ "name": "<APPROVED_ZONE_NAME>", "cityIds": ["<APPROVED_CITY_ID>"],
  "enabled": true, "shippingFee": <APPROVED_FEE>,
  "freeShippingThreshold": <APPROVED_THRESHOLD_OR_NULL>, "codFee": <APPROVED_COD_FEE> }
```

An authorized browser can obtain its CSRF proof with
`fetch('/api/v1/auth/admin/csrf')` and submit JSON with `X-CSRF-TOKEN` and
`Content-Type: application/json`. This uses the existing session; it requires no
new account or credential change. Do not export the proof or browser session.

## Security and runtime configuration

Shopping uses a separate high-entropy cookie token stored only as SHA-256 in
PostgreSQL. CSRF proofs are Data Protection protected, session-bound and short-lived.
Unsafe requests require the storefront custom header and an exact approved Origin.
Cross-origin forms, swapped-session proofs, untrusted price/total properties and
other-cart order access are tested and rejected.

Production guest cookies are `__Host-ripplers-cart`, Secure, HttpOnly, Strict,
path `/`, with no Domain attribute. The explicit localhost Development/Testing
exception uses `ripplers-cart-dev` for the existing HTTP preview; never deploy
Development mode publicly. The staff HTTPS cookie/authentication is unchanged.

The Node SSR shopping proxy has an explicit path/method allowlist, 16 KiB JSON
limit, fixed API origin, no redirect following, no arbitrary authorization forwarding,
and a cookie allowlist that excludes administrator credentials. Responses use
`no-store`. Its optional authenticated proxy header supplies trustworthy client IPs
for rate limiting; unverified forwarded-IP headers are ignored.

For local Windows SSR, keep separate terminals running:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-storefront.ps1
```

The latter reads the ignored `.env` server-only `SHOPPING_PROXY_KEY`, with the API
reading the same value as `Shopping__ProxyKey`. `init-dev.ps1` adds a missing random
key without printing secrets or replacing existing values. It does not generate
or alter an administrator account. After rebuilding SSR, restart its old process
to avoid serving stale hashed module imports.

For deployment configure approved HTTPS `Shopping__PublicOrigin` and `SITE_ORIGIN`,
`API_ORIGIN`, `STOREFRONT_ALLOWED_HOSTS`, and the server-only matching proxy key.
If there is a reverse proxy, list only its exact trusted IPs in
`STOREFRONT_TRUSTED_PROXY_IPS` and strip client-supplied forwarding headers there.
Do not expose the proxy key in Angular files, browser storage or public logs.
Existing Data Protection, database, Redis and object storage deployment requirements
still apply. No credentials or customer contact details are logged by this flow.

Additional configurable abuse controls: `Shopping__MinimumReviewSeconds` defaults
to 2, `Shopping__OrdersPerPhoneHour` to 3. Recent successful orders, including
cancelled ones, count against phone/cart limits. Endpoint/IP rate limits default
to 60 shopping and 10 checkout requests/minute (`RateLimits__shoppingRequestsPerMinute`,
`RateLimits__checkoutRequestsPerMinute`); the existing global limiter also applies.
Honeypot rejection, customer review delay, scoped CSRF, price checks and stock
allocation provide additional controls. These controls do **not** verify phone
possession; no OTP/CAPTCHA/SMS provider has been invented or enabled.

## Verification evidence

- Backend PostgreSQL suite: **90 passed, zero failed/skipped**, including 32 new
  phone/cart/checkout/configuration cases. Existing identity, catalog, media,
  cache, reservation and concurrency coverage remains passing.
- Browser suites: **58 passed**: 4 shopping, 4 admin/inventory, 30 catalog and 20
  foundation, across desktop and Pixel 7. Shopping verifies a real admin-created,
  published TEST garment and uploaded image; selected size/color/quantity; refresh,
  changed price, configured shipping/COD, persisted order/snapshots, exact reservation,
  lost-response recovery, duplicate submission, another session's denial, private
  SSR exclusion, cancellation and stock release. All automated disposable databases
  and their owned Garage objects are removed after their runs.
- Both Angular production builds and the Release backend build pass. Seven
  migrations are applied locally and the model has no pending changes. The new
  migration is `20261109160749_ShoppingAndCodCheckout`.
- The actual application database retains the existing administrator, product,
  variant and stock counts and has **zero customer orders**. No real customer data
  was used to place an order and no administrator credentials were changed.
- Final storefront initial bundle is approximately **332.18 kB** (94.43 kB estimated
  transfer), above the existing 300 kB warning but below its 350 kB hard limit.
  Cart/checkout/confirmation routes and the cart request client are lazy. Admin
  remains 297.83 kB initial. Removing a date-pipe dependency avoided a measured
  ~12.5 kB initial increase; keeping background cart restoration after initial load
  reduced the measured mobile blocking compared with the first Phase 7 audit.
- Lighthouse lab evidence is in [the metrics artifact](verification/phase-7-metrics.json).
  Final mobile median: performance **98**, LCP **2.463 seconds**, CLS **0**;
  desktop performance **100**. Individual mobile LCP trials ranged from 2.458 to
  2.533 seconds, so the 2.5-second target was not met in every trial.
  Three cold-cache mobile trials and one desktop trial use warm local SSR/API
  processes. These are lab measurements, not field INP or a production load test.

Reproduce sequentially (fixture suites share ports 5085/7443/4300):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
npm.cmd run build
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd run test:shopping
npm.cmd run test:admin
npm.cmd run test:catalog
npm.cmd test -- --workers=4
```

The foundation suite also expects the normal HTTPS API/admin to be running. Stop
the isolated interactive preview before running fixture-based tests. A fresh
preview starts its own guarded database and does not seed the application database.

## Remaining scope and launch requirements

- The owner must approve/configure real coverage, fees, free-shipping/COD rules,
  pending timing and customer-facing policies before live checkout is enabled.
- Customer sign-in/account management UI, cart merging across browsers, complete
  order/shipping administration, fulfillment/confirmation/shipment/payment-collection
  transitions and notifications remain later phases. Phase 7 provides protected
  backend order read/cancel foundations, not the Phase 8 dashboard.
- Until Phase 8 confirmation/fulfillment exists, orders remain pending and are
  cancelled when their approved hold window expires. No unsafe implicit stock
  commitment or COD payment collection is performed.
- Separate tax calculation is not included; quotes use the current listed PKR
  unit prices and explicitly configured shipping/COD/discount rules. A broader
  discount marketing editor and provider integrations are not implemented.
- Private pages require JavaScript to load session data; their SSR output contains
  safe loading states rather than personal/order data. Confirmation remains scoped
  to its cart cookie or authenticated customer and is not a public tracking link.
- No real customer orders or production load test were performed. The existing
  bundle warning remains. Preview databases use a controlled test clock and are
  for review only; close them to clean up their synthetic orders and stock.

Primary references used for phone/security validation:
[PTA Pakistan numbering plan published by ITU](https://www.itu.int/dms_pub/itu-t/opb/sp/T-SP-OB.1233-2021-OAS-PDF-E.pdf),
[OWASP CSRF guidance](https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html),
[ASP.NET Core trusted-proxy guidance](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).
