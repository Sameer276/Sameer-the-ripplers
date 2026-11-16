# Phase 14 extension — continuous catalog browsing

Local preview: [Products](https://localhost:7080/products), [Search](https://localhost:7080/search?q=shirt), [Collections](https://localhost:7080/collections), [Categories](https://localhost:7080/categories). Choose an actual category or collection for its shared redesigned listing.

This work extends the existing Phase 14 presentation. It preserves the four-column edge-to-edge desktop grid, 2:3 image frames, 6px desktop/4px mobile gaps, saved density controls, filter drawer, real facets, wishlist and verified-stock Quick Add. Related-product cards now reuse the catalog card presentation and touch/hover actions; the product-detail layout is retained.

## Continuous browsing

- SSR renders exactly one batch of up to 12 products. A direct `?page=N` URL still renders that real backend page for crawlers and no-JavaScript navigation. Normal browsing starts at page one.
- After hydration, numbered pagination is replaced by an IntersectionObserver sentinel with a 600px vertical prefetch margin. New 12-product batches append into the same tracked grid.
- Rendered sentinel geometry is checked after each batch and density change, allowing large viewports to fill without resolution-based product counts. Automatic fetches stop after four consecutive requests while the sentinel stays nearby. Leaving/re-entering its range or choosing Load more resumes loading.
- Only one append request runs per listing. Filters/search/sorting cancel it, reset the batch state and load the new first page. A generation guard ignores obsolete responses. IDs are deduplicated and page/size/response shape is checked.
- Small in-grid skeletons reserve loading space. Failures and inconsistent/empty pages preserve all loaded cards, pause automatic requests and expose Retry. Exhausted valid results show a quiet end message and count.
- Load more remains keyboard-operable. SSR Previous/Next links are present in HTML and become hidden only after enhancement; the native filter form also works without JavaScript.
- Browser Back uses an in-memory public-data cache: two-minute TTL, at most four listings and 600 cards total. It restores cards and approximate vertical position without fetching already-loaded pages. A new next-page prefetch can legitimately occur if the restored sentinel is nearby. Fresh navigation/reload reads the API again. No cache is shared across SSR requests, stored on disk, or used as inventory authority.
- Density changes retain products, query state and request state. No scroll-to-top call is made for density changes.

## Images, Angular and backend review

Existing Garage WebP derivatives, source images and responsive srcsets are preserved. Only the first two initial cards are eager/high priority; appended cards and remaining cards are lazy. A catalog-only low-priority hint for secondary images was retained after a repeatable measured LCP improvement; homepage/default image behavior is unchanged. Width/height and portrait frames reserve layout space. No hover-image prefetching, new animation library, virtualization or dependency was added. Components use OnPush/signals and stable product IDs; observers, animation frames and subscriptions are cleaned up.

The existing API already provides deterministic ID tie-breakers, offset pagination, total counts, projected card DTOs and fixed-count split queries rather than per-product requests. Existing indexes cover publication order, slugs, collection order, variant/media relationships and search. Redis accelerates revision-keyed taxonomy, with transactional invalidation; stock is read from PostgreSQL. No API contract, database index, migration, production rate limit or Redis behavior was changed.

Read-only normal-catalog API verification returned **59 unique public products** in five batches of **12,12,12,12,11**. This includes the preserved original Active TEST ONLY product alongside the 58 imports. Initial request elapsed time was 80.06ms; subsequent local requests were 25.38–31.95ms including transport/JSON reading. Card payloads were about 14–21kB JSON per page. These are local end-to-end API timings, not isolated SQL timings: [raw API results](public-api.json).

The full backend suite also reran existing unforced `EXPLAIN ANALYZE BUFFERS` tests on 5,000 disposable products: search 1.189ms, latest-products query 3.451ms execution time. These are targeted SQL test queries, not timings for the entire catalog endpoint: [plans](phase-10-query-plans.json). The evidence does not justify adding speculative indexes or caching stock.

## Verification and evidence

- Backend: **166 passed**, zero failed, PostgreSQL integration suite.
- Normal catalog browser suite: **56 passed**, four deliberate skips reserved for the large fixture.
- Exactly 500 synthetic products in disposable PostgreSQL: **16 passed**, including those four scenarios on desktop/mobile. All 500 were traversed through 42 pages: one initial 12-product SSR batch, 40 subsequent batches of 12 and one final batch of 8. The test asserts page requests 2–42 in order and 500 unique product links.
- Shopping: **6 passed**, real cart writes, single/multiple variant Quick Add, unavailable/stale stock rejection, COD order/idempotency and reservation release, entirely inside disposable PostgreSQL/Garage.
- Customer/CMS/wishlist isolation: **4 passed**.
- Total: **82 passing browser executions**, zero final failures. Intentional normal-suite skips are exercised by the 500-product suite.
- Both Angular production builds pass. Storefront initial raw bundle **336.13kB**, estimated transfer **96.36kB**; admin **305.28kB**, estimated transfer **85.72kB**. Existing 300kB warnings remain; budgets were not raised. The prior Phase 14 storefront was 336.09kB. Infinite-scroll code stays in the lazy listing route.
- Real-browser checks at **375,768,1024,1440,1920,2560px** report no horizontal overflow, hydration/page errors or console errors, and zero violations under audited axe WCAG 2 A/AA and 2.1 AA tags on the listing and open filter drawer. Automated accessibility checks do not replace complete manual screen-reader testing.

Build/test commands (workspace Node and .NET paths can be used in place of globally installed tools):

```powershell
dotnet test tests/TheRipplers.Api.Tests/TheRipplers.Api.Tests.csproj -c Release --no-restore
node node_modules/@angular/cli/bin/ng.js build storefront
node node_modules/@angular/cli/bin/ng.js build admin
$env:PW_BROWSER_CHANNEL = 'msedge'
node scripts/test-catalog-browser.mjs
node scripts/test-catalog-browser.mjs --large-catalog infinite.spec.ts
node scripts/test-admin-browser.mjs --shopping
node scripts/test-admin-browser.mjs --engagement
node scripts/measure-listing-performance.mjs
```

The 500-product flag is only interpreted by the guarded test executable/runner. It does not seed the real application. Fixture staff credentials remain ephemeral and private; normal administrator credentials are unchanged.

Verification issues resolved: Windows locked the running API assembly during test-host compilation, so the local API was stopped briefly and restarted after building. An initial fixture startup under concurrent compilation/backend tests timed out; sequential startup passed. The Back test now distinguishes new next-page prefetching from repeated requests for loaded pages. The shopping test explicitly waits for the selected variant price and fresh inventory before entering quantity, avoiding an action/assertion race. Final builds must be followed by an SSR restart so running HTML references matching browser chunks; final captures use the restarted build. No production security setting was relaxed.

## Screenshots

- Desktop comparison: [before 1440px](before/1440.png), [after 1440px](after/1440.png). The existing premium visual layout is retained; continuous browsing replaces the bottom pagination.
- [1920px four-column grid](after/1920.png), [2560px grid](after/2560.png).
- [375px touch layout](after/375.png), [768px](after/768.png), [1024px](after/1024.png).
- [Desktop filter drawer](after/filter-1440.png), [mobile filter drawer](after/filter-375.png).
- [Real-catalog automatic next batch](after/automatic-next-batch.png): initial 12 → 24, one browser request for page 2 with pageSize 12.
- Isolated fixture demonstrations: [single-variant Add to Basket](fixture/quick-add-desktop.png), [mobile Quick Add](fixture/quick-add-mobile.png), [compact variant selection](fixture/choose-options-desktop.png), [mobile selector](fixture/choose-options-mobile.png), [500-product append](fixture/append-500-desktop.png).

Fixture clothing is explicitly synthetic; no purchasable merchandise or stock was added to the real catalog. Original imported products remain unavailable until actual stock is configured. [Data preservation](data-preservation.json) confirms unchanged products, variants, collections, media, inventory and accounts; real order count remains zero and checkout stays disabled.

## Performance scope and remaining limitations

Measured listing Lighthouse results and machine/throttling details are in [performance.json](performance.json). The runner performs three fresh-browser simulated-mobile audits and one desktop-preset audit, with 45-second pacing and no simultaneous builds/tests. HTTP 429/runtime-error trials are rejected. [The measured baseline](performance-baseline.json) uses the completed infinite-scroll implementation before the secondary-image priority experiment. This comparison measures only that image scheduling change, not the overall effect of replacing pagination with infinite scrolling. Historic scores are not a controlled baseline for this phase.

| Listing lab measurement | Before priority hint | Final |
| --- | --- | --- |
| Mobile scores, three runs | 88 / 88 / 87 | 89 / 89 / 89 |
| Mobile median LCP | 3.904s | 3.730s |
| Mobile median TBT | 28ms | 58.5ms |
| Mobile CLS | 0 | 0 |
| Desktop score | 100 | 100 |
| Desktop LCP | 0.723s | 0.698s |
| Desktop TBT / CLS | 0ms / 0 | 0ms / 0 |

**The mobile 95+ score and 2.5s lab LCP targets remain unmet.** The scheduling hint reduced median mobile LCP by approximately 174ms (4.46%), without changing image URLs, photos or layout. TBT was higher in the final trial median; this is reported rather than described as a main-thread improvement. Desktop and CLS targets pass in these lab runs. [Comparison data](performance-comparison.json).

The measured LCP element is the first product image (Vogue Baseball Cap). It is discoverable in SSR, eager and high-priority. Its existing 640px WebP is approximately 108kB; several other catalog images are also over 100kB. Observed unthrottled rendering and Lighthouse's simulated timing differ substantially, so the simulated 3.73s result must not be represented as actual local network time or field p75. Further work should evaluate smaller/more efficient derivatives through the existing media pipeline with visual quality comparisons and original preservation, followed by representative mobile network tests. No catalog reordering or image-quality reduction was used to improve scores.

Real-user p75 LCP and INP cannot be verified from an undeployed local store. Lighthouse TBT is a lab main-thread metric, not field INP. No deployment/RUM dataset is available. The existing initial-bundle budget warning remains. Local results do not guarantee performance on Pakistan mobile networks or production hosting.

Other retained limitations: no Product Type/Season/Gender/Fit filter without backend facets; actual imported color/size spelling differences remain; no invented second images, sales rankings, stock or merchant information. Offset paging is deterministic for an unchanged catalog; concurrent catalog edits can shift offsets. Duplicate IDs are removed, and refresh/retry handles inconsistent pages; snapshot-consistent cursor pagination would require a separate backend design.

## Modified files

- `apps/storefront/src/app/catalog/listing.ts`, `listing.html`, `listing.scss`: append lifecycle, query cancellation, count/retry/SEO fallback and restoration wiring.
- `apps/storefront/src/app/catalog/listing-cache.ts`: bounded public Back-navigation cache.
- `apps/storefront/src/app/catalog/load-more.ts`: viewport observer, rendered-layout refill and accessible controls.
- `apps/storefront/src/app/catalog/product-grid.ts`: stable appended cards and loading skeletons.
- `apps/storefront/src/app/catalog/product.html`: opt-in related-product card styling/actions.
- `apps/storefront/src/app/ui/cards.ts`, `image-frame.ts`: optional catalog-only image fetch-priority hint, with default image behavior preserved.
- `tests/catalog-browser/catalog.spec.ts`, `infinite.spec.ts`: regression, traversal, viewport, restoration, malformed responses and request safeguards.
- `tests/shopping-browser/shopping.spec.ts`: variant readiness assertions and isolated Quick Add screenshots.
- `tests/CatalogBrowserHost/BrowserFixtureHost.cs`, `scripts/test-catalog-browser.mjs`: optional disposable 500-product fixture.
- `scripts/measure-listing-performance.mjs`: read-only reproducible Lighthouse runner.
- `docs/phase-14-infinite/`: results, screenshots and copied fresh test-generated query/recovery evidence. Historical reports under `docs/verification/` retain their prior content.

No deployment, real-product edits, credential changes, shipping-rate activation or live-checkout activation. Implementation and verification are complete for review; the mobile performance targets above remain an explicit limitation.
