# Phase 9 — customers, marketing and content

Verified for review on 10 November 2026 (Pakistan time). Phase 10 is not started.
This phase reuses ASP.NET Identity, customer/address entities, Phase 7 discounts,
Phase 6 reservations, the existing outbox, Redis cache and the secure Garage image
processor. There is no alternative persistence layer or new framework.

## Local review URLs

| Area | URL |
| --- | --- |
| Secure storefront | https://localhost:7080/ |
| Customer registration | https://localhost:7080/account/register |
| Customer login | https://localhost:7080/account/login |
| Profile and delivery addresses | https://localhost:7080/account |
| Authorized order history | https://localhost:7080/account/orders |
| Request password recovery | https://localhost:7080/account/forgot |
| Password reset form | https://localhost:7080/account/reset |
| Private order tracking | https://localhost:7080/track |
| Newsletter preferences | https://localhost:7080/newsletter |
| Admin customers | https://localhost:7080/admin/customers |
| Admin discounts | https://localhost:7080/admin/discounts |
| CMS pages | https://localhost:7080/admin/content/pages |
| Banners | https://localhost:7080/admin/content/banners |
| Navigation/footer/featured content | https://localhost:7080/admin/content/site |
| Newsletter subscribers/campaign drafts | https://localhost:7080/admin/newsletter |
| Notification delivery status | https://localhost:7080/admin/notifications |
| Sitemap | https://localhost:7080/sitemap.xml |
| Robots | https://localhost:7080/robots.txt |
| Existing HTTP storefront preview | http://localhost:4200/ |

Customer credentials are separate from administrator credentials. No real customer
account is provisioned or guessed. Use the existing administrator for administration.
Account forms use HTTPS and the existing secure, HttpOnly, SameSite cookies; the
HTTP preview links customers to the secure origin instead of collecting a password
over HTTP. Guest checkout remains implemented and independent of account creation.

The ASP.NET HTTPS listener forwards public SSR HTML and assets to the existing
Node storefront. It never forwards authentication cookies, Authorization headers,
form bodies or private customer API data into SSR. A route constraint keeps admin
assets on their existing path. A server-only proxy key validates the public render
origin used by Angular transfer caching; arbitrary client proxy headers are ignored.
Compression of public SSR assets is preserved. Private data loads after hydration
with no-store requests and never appears in transfer state or private-page SSR HTML.

## Customer behavior and ownership

- Existing registration/login/logout endpoints and password rules are reused.
  Profile edits use xmin concurrency checks; identity email remains read-only.
- A customer can create/edit/remove up to ten validated Pakistan delivery addresses.
  These can be selected in checkout. Geographic IDs must come from approved
  province/city configuration; no destinations or actual addresses are seeded.
- Signed-in wishlists synchronize by product ID with at most 48 entries. Guest
  browser slugs can merge on sign-in, unpublished entries are not disclosed, and
  logout clears local account preferences. Customer names, addresses, tokens and
  passwords are not stored in localStorage/sessionStorage.
- Orders placed while authenticated belong to that customer. Guest orders are
  **not matched by email or phone**. The explicit “Link orders from this browser”
  action requires authenticated customer identity plus the original private cart
  cookie. Ownership is stored separately without changing immutable order snapshots.
- Account deletion is a request/review workflow. Staff can record retention review;
  the UI does not claim that review erases an account. Actual erasure/anonymization
  requires an approved retention policy and is not automatically performed.

Customer order details expose only authorized snapshots, status, COD amount,
items, courier tracking and a public status timeline. Internal reasons, staff IDs,
shipping notes and full delivery/contact snapshots are omitted from tracking.
Guessing a predictable order number grants no access.

Guests can create a seven-day, 256-bit private tracking link from their verified
confirmation session. Only its SHA-256 hash is stored; regeneration revokes the
previous link. The token travels in a URL fragment, is removed from browser history
after reading, and is submitted in a protected POST body rather than a query string.
The tracking page and account routes are excluded from indexing.

Password recovery returns the same generic acceptance for unknown/ineligible
accounts. Recovery is customer-only, never administrator provisioning/reset.
Links are random, expire after 30 minutes, bind to the current security stamp and
can be consumed once under a database lock. Identity validates the new password
and revokes old sessions. Recovery secrets are encrypted in the outbox and excluded
from admin delivery responses, application logs and source configuration.

## Coupons and reporting

Create/edit coupons in Discount management. Defaults do not enable a promotion.
Supported fields are percentage/fixed value, minimum eligible subtotal, optional
global usage limit, start/end dates and product/category eligibility.

An empty eligibility selection means all products. Otherwise selected products
OR exact selected category memberships qualify; select subcategories explicitly.
Both the minimum and the reduction apply to the eligible subtotal. A fixed amount
is capped at that subtotal. Shipping/free-shipping calculations continue using the
post-discount total. All calculations and stock checks remain server-side.

The existing discount row lock serializes redemption and editing. A successful
checkout retry reuses its persisted order before checking an exhausted coupon.
Cancellation reverses active usage; returns preserve historical redemptions.
Reports distinguish active uses, all linked orders and discount value on currently
delivered orders. Coupon administration does not activate checkout or create rates.

## Publish content without inventing a policy

1. Choose CMS pages, Banners, or Navigation and footer. Create a draft with original,
   approved text. Content bodies are plain text; HTML is not executed.
2. Use the intended URL keys for footer pages: `about-us`, `contact`,
   `shipping-policy`, `returns-exchanges`, `privacy-policy`, `terms-and-conditions`.
   Other clean page slugs are supported under `/pages/{slug}`.
3. Save before uploading images. Upload original JPEG/PNG/WebP files (up to 8 MiB).
   The shared processor checks decoded dimensions/format, strips metadata and
   produces responsive WebP derivatives. Masters remain private. Add meaningful
   alt text and save the selected image into the draft.
4. Choose Hero or Promotion for banners and set display order. A published hero
   requires an image. The first ordered hero uses the existing homepage layout;
   promotional banners render below it without redesigning the page.
5. For site settings, supply navigation lines as `Label | /local-path`, footer text,
   featured categories/collections and optional SEO title/description. Only local
   paths and existing catalog IDs are accepted.
6. Save edits, explicitly attest owner approval, then publish. Draft updates leave
   the existing published snapshot intact. Archive hides a record and its public
   images. No approved legal page, contact details or promotion is seeded.

Published settings drive navigation, footer, hero/promotions and featured catalog
sections. Published shipping/returns copy also reaches product details, with legacy
settings retained as fallback. PostgreSQL revision keys invalidate Redis site cache
entries on publication/archive; private customer/financial responses are not cached.
Pages are SSR-rendered with SEO title/description, canonical and social metadata.
Existing product structured data/category metadata remain in use. Sitemaps exclude
drafts, archived content and unpublished products, with paged sections for larger
catalogs. Private routes are excluded by robots/noindex; public asset paths can be
crawled without allowing private API indexing.

## Newsletter consent and notification providers

Newsletter collection is off by default. Publish an owner-approved privacy page,
then explicitly enable newsletter collection in published site settings. Subscription
requires a separate consent checkbox and email confirmation. No marketing is queued
for pending/unsubscribed addresses. Confirmation/unsubscribe tokens use protected
POSTs and fragments. Consent events and staff unsubscribes retain audit records.
Queued marketing rechecks current consent under a shared row lock before delivery.

The provider-independent contract is `INotificationAdapter`. The outbox processor
supports confirmation/status/shipping events, password recovery, subscription
confirmation and newsletter campaigns. It uses row locks with SKIP LOCKED, unique
outbox delivery records, retries/backoff and a durable provider idempotency key.
The provider must honor that key so a process crash cannot duplicate a real send.

Current defaults in `appsettings.json` are:

```json
"Notifications": {
  "Mode": "Disabled",
  "TransactionalEnabled": false,
  "CampaignsApproved": false
}
```

`Disabled` produces Blocked status; it never claims messages were delivered.
`Local` is permitted only in Development/Testing. It stores encrypted local test
bodies and marks them Local, never Sent, without calling any mail/SMS service.
Local bodies expire from the local inbox after two days; delivery metadata remains.
The administration UI shows status/provider/attempts only, never recovery links or
private message bodies. There is no production token-preview endpoint.

For isolated local development, set `Notifications__Mode=Local` before starting
the API. `Notifications__TransactionalEnabled=true` additionally processes order
events locally. Automated tests do this only in guarded disposable databases.
Do not mistake Local for email arriving in a real mailbox.

Production delivery requires separately approved provider integration: implement
and register `INotificationAdapter`, configure its sender/domain and credentials
through a server secret store, honor durable idempotency, use HTTPS, and configure
the approved `Storefront__PublicOrigin`. Enable transactional events only after
provider verification. Campaign dispatch additionally requires
`Notifications__CampaignsApproved=true` and an explicit approved campaign action.
No paid provider or real dispatch is configured by this phase. Queueing a campaign
is atomic/idempotent and selects confirmed subscribers only. Local campaign batches
are limited to 1,000 recipients; larger sends need the approved batch adapter.

While delivery is disabled, real users will not receive recovery or subscription
confirmation messages. The underlying reset/confirmation workflows are verified
through the isolated encrypted local adapter, not a fake “message sent” response.

## Roles and local operation

- Admin: all new administration features.
- CustomerSupport: customer search/details and deletion-request review.
- ContentEditor: CMS pages, banners and site configuration.
- Other staff/customer sessions cannot use those endpoints without the required role.

Keep the existing local PostgreSQL, Redis and Garage services running. From the
repository root in VS Code PowerShell:

```powershell
docker compose up -d --wait postgres redis storage
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

In a separate terminal:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-storefront.ps1
```

The existing trusted development certificate is reused. No new administrator or
credential change is needed. Both API and SSR must run for the secure storefront.
For production, configure `Storefront__InternalOrigin` to the existing SSR service,
`Storefront__PublicOrigin`/`SITE_ORIGIN` to the approved HTTPS public origin and the
matching existing server-only proxy key. Never expose that key in browser assets.

## Verification and remaining inputs

Build/test/performance evidence is recorded in
[phase-9-checks.json](verification/phase-9-checks.json) and
[phase-9-metrics.json](verification/phase-9-metrics.json).

| Check | Result |
| --- | --- |
| Backend Release build | Passed; zero warnings and errors |
| PostgreSQL/Redis integration tests | 122 passed, zero failed/skipped; includes 15 Phase 9 cases |
| Desktop/mobile browser suites | 62 passed: engagement 2, orders 2, shopping 4, inventory 4, catalog 30, foundation 20 |
| Both Angular production builds | Passed |
| Applied PostgreSQL migrations | 9; no pending model changes |
| Live HTTPS browser smoke checks | Homepage and customer/admin login forms load on desktop/mobile; no runtime errors or horizontal overflow |
| PostgreSQL, Redis and Garage | Healthy; HTTPS readiness returns 200 |

The new engagement browser cases were rerun after the final rate-limit fix and
passed on both devices. Existing suites cover the earlier catalog, inventory,
checkout and order flows. Real PostgreSQL tests cover authorization/isolation,
guest ownership proof, recovery token reuse/expiry, discount limits/concurrency,
CMS publishing/assets, consent and notification processing. All disposable test
databases and owned Garage objects were removed. Existing product, stock, movement,
order and user counts were unchanged; no customer, coupon, CMS or subscription
test rows remain in the local application database.

The initial Lighthouse run exposed a real defect: repeated HTTPS cold loads
exhausted the API-wide allowance because JavaScript and CSS also used it. Four
chunks returned 429 and the desktop run shifted the layout. That failed run is
retained in [the before-fix report](verification/phase-9-before-static-limiter-metrics.json).
Public hashed scripts/styles and image files now use a separate bounded allowance
(600 requests/minute by default); APIs retain their 120/minute default and existing
authentication limits. A regression test verifies both allowances remain enforced
and asset requests cannot exhaust the API allowance.

After the fix, Lighthouse 13.6.0 measured the actual HTTPS homepage using three
fresh-browser mobile trials and one desktop trial, with warm SSR/API processes:

| Metric | Mobile | Desktop |
| --- | --- | --- |
| Performance | 100 / 98 / 91; median 98 | 100 |
| LCP | 1.94 seconds median | 0.45 seconds |
| CLS | 0 in all trials | 0 |
| Total blocking time | 42 / 126 / 346 ms; median 126 ms | 0 ms |
| Accessibility / best practices | 100 / 100 in all trials | 100 / 100 |

All four final audits had zero HTTP failures and console errors. These are local
lab results for the current homepage with no published CMS records, not field INP
or a guarantee for future populated production pages. Raw reports stay under
`.local/phase9-preview`.

The storefront initial bundle is **334.90 kB** (estimated transfer **96.47 kB**).
The existing 300 kB warning remains; the build stays below its 350 kB hard limit.
Customer/CMS routes and account-dependent code are lazy-loaded. Removing unused
admin preview styles and simplifying role-based navigation reduced the admin
initial bundle to **299.95 kB**, below its warning budget. The remaining storefront
warning is disclosed rather than raising the budget.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd run test:engagement
npm.cmd run test:orders
npm.cmd run test:shopping
npm.cmd run test:admin
npm.cmd run test:catalog
npm.cmd test -- --workers=4
```

All fixture suites use real PostgreSQL, real local Garage and owned test namespaces.
They register TEST ONLY customers, create synthetic coupons/content/orders, verify
authorized access and the local outbox, then remove their guarded databases and
owned objects. No real customer record or administrator credential is altered.

Remaining owner inputs are approved copy/legal policies/contact details/images,
actual marketing promotions, supported geography/rates and explicit activation
decisions. Empty content remains a clearly identified unpublished state. Account
erasure remains a retention review; production email/SMS delivery, email-change
verification, bulk subscriber imports and campaigns above the local batch limit
are not configured. No real customer messages are sent. **Live checkout remains
disabled pending the owner's explicit approval. Phase 10 is not started.**
