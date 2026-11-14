# Phase 4 — product catalog review

Implemented and verified locally on 9 November 2026 (Asia/Karachi). Stop here for
owner review: **Phase 5 has not started**. The Angular/ASP.NET Core/PostgreSQL
architecture and Phase 3 homepage design are retained. The admin UI is unchanged.

## Running previews and navigation

| Application | Exact local URL |
| --- | --- |
| Real storefront / homepage | http://localhost:4200/ |
| Real product listing | http://localhost:4200/products |
| Real category directory | http://localhost:4200/categories |
| Real collection directory | http://localhost:4200/collections |
| Real product search | http://localhost:4200/search?q=cotton |
| Real API product listing | http://127.0.0.1:5080/api/v1/catalog/products |
| Development API documentation (OpenAPI JSON) | https://localhost:7080/openapi/v1.json |
| Existing admin shell | http://localhost:4201/ |
| Isolated TEST catalog | http://localhost:4300/products |
| Isolated TEST product detail | http://localhost:4300/products/test-cotton-study |
| Isolated TEST category/subcategory | http://localhost:4300/categories/test-parent · /categories/test-child |
| Isolated TEST collection | http://localhost:4300/collections/test-collection |

The **real application database contains zero products, categories and collections**.
Its professional empty states are expected. Real detail URLs will be
`/products/{published-slug}` after real products are added. Unpublished/missing
products correctly return HTTP 404.

The 4300 preview uses the same production Angular build and the real ASP.NET Core
catalog over a **separate disposable PostgreSQL database**. Its names explicitly
start with “Test”; its conceptual image fixtures are not clothing inventory.
Nothing is seeded into the application database. The test API listens on 5085.
This preview exists so the populated listing/detail behavior is reviewable now,
without pretending those items are real merchandise.

Open Shop the catalog in the desktop menu, or Shop all products in the mobile
drawer. Category/collection links open their corresponding listing routes.
Category pages include direct-child links and a paginated subcategory directory
when needed. Product cards open details; Quick view opens a real API-backed dialog.
Listing filters submit to backend queries and remain in the URL; page links keep
the selected filters. The search utility opens `/search?q=...` results.

On details, use image thumbnails/arrows, View larger, zoom controls, size/color
choices, quantity and Refresh availability. The heart saves a browser-local
wishlist. The shopping bag explicitly says checkout is unavailable; there is no
fake Add to Cart action.

## Completed backend

- Public product, variant, media, availability, category/subcategory, collection
  and homepage read APIs over the existing Phase 2 entities and PostgreSQL.
- Published-product/collection guards on every public read path. Archived variants
  cannot affect public prices, options or availability. SEO-friendly unique slugs.
- Pagination, case-insensitive size/color filters, price and stock constraints,
  category descendants, collection membership, newest/price sorting and PostgreSQL
  full-text search. Constraints match the same variant rather than mixing variants.
- Live available units from unreserved balances at enabled locations, with correct
  treatment of untracked stock. The existing transaction-safe reservation service
  and its tests remain intact.
- Efficient no-tracking public projections and bounded split-query collections.
  Query-count tests check for N+1 growth. Generated search-vector/GIN, active-price,
  featured-selection and hierarchy indexes support the read paths.
- Redis taxonomy caching with database-transaction revision invalidation, including
  direct SQL and rollback behavior. Database identity isolates cache keys; Redis
  outage falls back to PostgreSQL. Prices and stock are never served from Redis.
- Safe public media projection with real responsive-source records; private
  originals and unsafe keys/types are excluded. A private first image cannot hide
  a later usable published image. Plain-text size guides and approved policy keys.
- Consistent validation/problem responses. Public store bootstrap publication
  state now reflects the database instead of a hardcoded false flag.

No public write endpoints, duplicate domain models or alternative persistence were
introduced. The additions extend the existing catalog model with featured flags,
plain-text size guide and responsive media sources. [API and configuration details](catalog-api.md).

## Completed storefront

- Premium responsive listings with real images/names, PKR price ranges, valid
  compare-at prices/discounts, colors, stock status, quick view and wishlist controls.
- Backend-driven filters/sorting/pagination, skeletons, empty states and retryable
  errors. Native filter edits survive delayed hydration and reset consistently
  when the URL changes. Select controls accurately restore URL values after reload.
- Product details with multiple images, thumbnails/arrows, scrollable 100–300%
  image zoom, title/description, variant prices/options/stock, quantity limits,
  size guide, related products, metadata and honest shipping/returns fallbacks.
- Homepage categories, arrivals and explicitly featured products/collections read
  the catalog API while retaining the existing hero, layout, typography and tokens.
  Empty sections contain professional messages rather than fabricated products.
- Product-specific titles/descriptions, canonicals, Open Graph metadata and
  conditional Product JSON-LD using verified fields. Missing-product SSR returns
  404. Public data/error snapshots hydrate without duplicate catalog requests.
- Route splitting, responsive local images, priority LCP images, lazy below-fold
  media, compression, cache policy and media-origin preconnect. Navigation/footer
  render in SSR but hydrate on interaction/visibility with event replay.

The reference [collection](https://www.kottonfruit.com/collections/new-in) and
[product](https://www.kottonfruit.com/products/kotn-legacy-faux-leather-jacket) pages
were inspected in rendered Edge at desktop/mobile sizes. The interpretation keeps
their portrait grid, desktop filtering, compact mobile controls and split detail
layout within the approved Ripplers palette. It uses original/placeholder imagery
and no copied inventory, promotions, scarcity claims, policies or customer reviews.

## Verification results

| Check | Result |
| --- | --- |
| Backend locked restore | Pass |
| Backend Release build, including test host | Pass, zero warnings/errors |
| PostgreSQL/Redis backend suite | **39 passed**, zero skipped |
| Real catalog desktop/mobile browser suite | **30 passed** |
| Empty-storefront and unchanged admin browser suite | **20 passed** |
| Administrator-helper control-flow checks | **6 passed**; no real credentials/accounts used |
| Angular storefront/admin production builds | Both pass |
| 360, 390, 768, 1440px populated preview | No browser console/page errors or horizontal overflow |
| Hydration | No repeated initial catalog reads; delayed-JavaScript input retention verified |
| SSR/SEO | Product HTML useful without JavaScript; verified metadata/JSON-LD; unpublished product 404 |
| Production npm audit | Zero reported production dependency advisories |
| Live backend/dependencies | Readiness 200; TLS-validated OpenAPI/CSRF 200; anonymous admin 401; PostgreSQL/Redis/storage healthy |

Backend tests cover pagination, ordering, same-variant filters, parent categories,
active collections, all unpublished access paths, media/policy privacy, facets,
stock reservations and immediate visibility changes, bounded SQL counts, real
Redis hit/invalidation/rollback behavior and Redis outage fallback. Existing
Identity, RBAC, CSRF, lockout and inventory-concurrency tests still pass.

All four local migrations are applied:

1. `20261108180212_InitialFoundation`
2. `20261108180300_FoundationGuards`
3. `20261108195511_PublicCatalog`
4. `20261108211415_CatalogQueryIndexes`

The migration/model integration check passes. Read-only PostgreSQL counts confirm
the real catalog remains empty. PostgreSQL, Redis and storage are healthy. Remote
CI/container image builds were not executed; CI configuration now supplies the
real PostgreSQL/Redis services needed by both backend and catalog browser tests.

Full screenshots/raw measurements are under `.local/phase4-preview`: home, listing,
detail, quick-view and zoom at four widths. Browser reports are separate under
`playwright-report/foundation` and `playwright-report/catalog` to avoid concurrent
artifact deletion. Portable performance evidence is recorded in
[phase-4-metrics.json](verification/phase-4-metrics.json).

## Performance scope

Initial raw JavaScript/CSS is **319.68kB**, estimated transfer **88.78kB**, below
Phase 3's 320.47kB despite the catalog additions. The intermediate eager build was
326.11kB. Incremental hydration defers navigation/footer JavaScript while retaining
their SSR HTML and interaction replay. Product/search/detail/quick-view/wishlist
code stays lazy. The unchanged 300kB warning remains exceeded by 19.68kB; the 350kB
hard budget passes. No budget was increased and no hydration feature was removed.
Build statistics show the remaining initial cost is dominated by shared Angular
runtime/router/HTTP/hydration code. Further cuts would require more substantial
loading changes; those were not traded for lost navigation or event replay.

Measurements use Lighthouse 13.6.0 and installed Edge 157 on Windows, Intel
i7-14700HX. Each page receives three fresh-browser/cold-cache mobile trials with
default simulated mobile network/4x CPU throttling, plus one desktop preset trial.
SSR/API processes are warmed before measurement. No builds or tests run during
these audits. Populated catalog measurements use explicit isolated test records
and conceptual media fixtures, not a production clothing dataset.

Native Event Timing separately samples quick view, variants, zoom and wishlist at
4x CPU throttling. The final four-width check observed **32–56ms** interactions and
CLS **0**. Events shorter than 16ms are below the observer threshold. This small
lab sample is not production p75 INP. Real inventory imagery, production/CDN/TLS
latency, large catalog scale and field Core Web Vitals remain unmeasured. See the
portable report for each trial, medians, settings and timing spread.

| Page | Mobile performance median | Mobile LCP median | Mobile CLS | Desktop performance / LCP |
| --- | --- | --- | --- | --- |
| Real empty-store homepage | 98 | 2.457s | 0 | 100 / 0.614s |
| Isolated populated listing | 98 | 2.335s | 0 | 100 / 0.587s |
| Isolated populated product | 99 | 2.157s | 0 | 100 / 0.632s |

All sampled accessibility and best-practices scores are **100** after fixing a
mobile heading-order issue. Mobile LCP ranges were 2.457–2.459s (home),
2.310–2.340s (listing) and 2.149–2.302s (product). The measured local LCP/CLS/score
targets are met for these pages; the field INP target remains unverified. The
listing's four audits were rerun after its heading correction; homepage and product
code/bundles were unchanged by that correction.

## Reproduce checks and previews

From VS Code PowerShell, with local PostgreSQL/Redis/storage and API running:

```powershell
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 restore TheRipplers.slnx --locked-mode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd test -- --workers=4
npm.cmd run test:catalog
```

The catalog runner starts its own real test API/SSR server and cleans up only its
guarded disposable database. It never resets or seeds application tables. To leave
the populated test preview available, use `npm.cmd run preview:catalog-fixture`.
Stop with Ctrl+C or, from another repository terminal:

```powershell
Set-Content -LiteralPath .local/catalog-preview.stop -Value stop
```

Final screenshots/interaction measurements, while the fixture preview runs:

```powershell
$env:CATALOG_PREVIEW_URL = 'http://127.0.0.1:4300'
node scripts/check-catalog-preview.mjs
```

Lighthouse is isolated from runtime dependencies:

```powershell
npm.cmd install --prefix .local/performance-tools --no-fund --no-audit lighthouse@13.6.0
node scripts/measure-catalog-performance.mjs
```

Start the real production storefront on 4200 and the isolated fixture preview on
4300 before running that measurement script. Do not run builds/tests concurrently.
It saves all twelve raw audits and the portable result summary. See README for
normal API/SSR startup and HTTPS certificate setup.

## Remaining placeholders and boundaries

- Real products, taxonomy, approved photography, logo and business content are not
  supplied. No actual inventory or review data was invented.
- Popularity sorting and best-seller rankings require verified orders. They are
  explicitly unsupported rather than simulated.
- Wishlist is local to one browser (up to 48 slugs), without account synchronization.
  Account sign-in, newsletter delivery and confirmed policy/contact/social copy
  remain outside this phase. No email address is collected by the newsletter UI.
- Cart, checkout and order placement are not connected. Quantity/stock presentation
  is informational; there is no fake Add to Cart or checkout success.
- Upload processing and catalog administration are Phase 5 work. `MediaBaseUrl`
  points to approved public derivatives; it does not implement a secure uploader.
- The preview remains noindex/nofollow. Production domains, infrastructure/MFA and
  operational hardening from the Phase 2 review are still launch prerequisites.
  Full npm audit retains the previously documented moderate development-tool
  findings; a clean production audit is not a complete security certification.
- No full Safari/Firefox, manual screen-reader, production load or real-user
  performance certification is claimed.

## How real products will be added in Phase 5

After review and explicit authorization for Phase 5, the existing admin application
will gain authenticated, role-authorized product CRUD and media workflows. Staff
will create a draft product/slug, assign categories/collections, define option
combinations and variant PKR prices, enter location stock through the inventory
foundation, attach validated photography/derivatives and supply approved content.
Publishing active products/nonarchived variants will make them visible through
these APIs; database triggers will invalidate taxonomy cache keys automatically.
Featured flags control homepage selections. Drafts/archives will remain private.

Use the existing [secure first-administrator provisioning guide](admin-access.md)
for owner setup; there are no default credentials. Do not add real products by
running the disposable test seeder. **No Phase 5 editor, upload pipeline or new
administrator account was implemented/provisioned in this phase.**
