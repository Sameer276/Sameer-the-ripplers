# Phase 13 performance correction

**First-product verification follow-up — 15 November 2026:** later functional
regressions exposed first-click wishlist failures in the deferred homepage grids.
Those grid hydration wrappers were rolled back while preserving lazy image loading
and route splitting. Footer policy navigation also now uses native links. See
[the product workflow report](first-product-verification.md) for current code and
verification results. The measurements below describe the earlier correction build.
The later workflow report also records fresh serial Lighthouse measurements
(mobile homepage 96 / 2.728 s); its homepage LCP target remains unmet.

Follow-up review, **15 November 2026**: the
[launch priorities and performance decision](launch-priorities.md) examine all
three saved homepage audits. Script evaluation and layout are the identified work
categories; function-level attribution is unavailable without a CPU trace. No new
application change or measurement was justified or performed in that review.

Reviewed **15 November 2026 (Asia/Karachi)**. This report separates confirmed
loading defects from Lighthouse score variation. **The homepage LCP target remains
unmet; this is not a claim that every performance regression has been fixed.**

No deployment, checkout activation, courier-rate activation, real order creation,
credential change, new dependency or database migration is part of this work.

## What the comparison establishes

Phase 12 recorded storefront initial size **336.52 kB / 96.47 kB estimated
transfer** and explicitly made **no new Lighthouse measurement**. Phase 13 recorded
the same raw storefront size. Its new product attributes/gallery/editor work was
route-loaded, not an increase in the storefront's initial bundle. There is no
measured Phase 12 Lighthouse baseline from which to isolate a Phase 13 regression.
The repository has a single initialization commit, not separate Phase 12/13
checkouts. Phase comparison therefore uses the saved reports, build graphs,
existing code audit and a saved pre-correction source/control measurement; an
independently rebuilt Phase 12 baseline is not claimed.

Earlier Phase 11 homepage measurements used the HTTPS development origin; Phase
13 used an isolated, populated HTTP catalog fixture. Content and transport differ.
Those scores cannot establish the effect of a code change by themselves.

The fresh unchanged-source control reproduced a homepage LCP of about **2.69 s**,
but scored **97**, rather than the earlier 93. Listing/detail control scores were
98/99. This establishes that score variation is material even without changing
the app. The final correction did not demonstrate an overall homepage improvement
against that control, although it corrected specific loading/hydration behavior.

## Confirmed findings and retained changes

1. **Listing LCP was lazy.** The first product image, about 182 × 242 CSS pixels
   in the measured mobile viewport, was `loading="lazy"` with low network priority.
   Product cards now accept a priority input; only the first two listing cards use
   eager/high priority. Later listing cards and homepage cards retain lazy images.
   The same imaged fixture product is tested both first and below the first row.
2. **Hero was already eager/high priority.** Its selected image is the existing
   1024-pixel WebP fabric placeholder (44,922 bytes), rendered in a 412 × 640 CSS
   pixel frame. The homepage now emits a matching responsive preload in the SSR
   head after viewport/base metadata. It selects the current CMS hero or existing
   fallback, matches the image's srcset/sizes, downloads the selected image once,
   and is removed when leaving the home route. It reduces discovery delay; it has
   not resolved total homepage LCP.
3. **Below-fold merchandising hydrated eagerly.** Category/product/collection grids
   now use the already-configured incremental hydration support, on viewport or
   interaction. Their complete content remains server rendered. Homepage wishlist
   and quick-view interactions after scrolling are covered by the browser tests.
   The cold homepage no longer requests the deferred `cards` module immediately.
4. **Render/main-thread work remains the homepage bottleneck.** Moving image
   discovery earlier did not make its final paint consistently earlier. Blocking
   varies across trials and also changes on product details, whose production
   implementation was not changed by the retained correction. No specific external
   process or thermal/power condition is claimed as a proven cause.

Trials of custom route-module preloads and synchronous LCP-image decoding did
**not** show a reliable overall benefit. They were reverted, including the named
chunk build setting and custom SSR dependency parser. Normal lazy routes, original
asynchronous decoding, original SSR forwarding and CSP/nonce handling remain.
Intermediate trial evidence is retained locally, not presented as the final result.

## Final Lighthouse measurements

Same Lighthouse **13.6.0**, Node **24.22.2**, Edge **157**, Windows,
Intel **i7-14700HX**. Each page has three fresh-browser, cold-cache mobile trials
and one desktop trial. Mobile emulation: **412 × 823**, DPR **1.75**, simulated
**150 ms RTT / 1638.4 Kbps / 4× CPU slowdown** (full settings in the JSON).
The SSR/API processes were warmed; no builds or regression suites ran concurrently.
The fixture used the same isolated catalog records and conceptual WebP images.

The unchanged-source control was recorded on 14 November PKT; final measurements
were recorded on 15 November PKT. Settings/hardware/browser match, but background
applications and system scheduling were not fully controlled. These are lab
observations, not a statistically isolated per-change attribution or field INP.

| Page | Reported Phase 13 score / LCP | Fresh control score / LCP | Final score / LCP | Final median TBT | CLS | Final desktop score / LCP |
| --- | --- | --- | --- | ---: | ---: | --- |
| Homepage | 93 / 2736 ms | 97 / 2686 ms | **95 / 2798 ms** | 117 ms | 0 | 100 / 697 ms |
| Listing | 96 / 2513 ms | 98 / 2459 ms | **97 / 2369 ms** | 116 ms | 0 | 100 / 597 ms |
| Product details | 98 / 2273 ms | 99 / 2231 ms | **98 / 2209 ms** | 75 ms | 0 | 100 / 617 ms |

Final median scores meet the ≥95 targets. Listing/details median LCP and all CLS
targets pass. **Homepage median LCP does not meet 2.5 s and is worse than the fresh
control.** Not every individual trial reaches the median score. The evidence does
not justify claiming an overall homepage performance fix. Desktop accessibility
and best-practice scores were 100, as were those categories in all mobile trials.

### LCP timing breakdown

The following are **unthrottled trace timings from the median-LCP mobile trial**,
not the simulated Lighthouse LCP. They must not be added to or compared directly
with the simulated totals above. The JSON also contains Lighthouse's estimated
simulated decomposition from the same trial.

| Page/stage | Observed TTFB | Resource load delay | Resource load duration | Element render delay |
| --- | ---: | ---: | ---: | ---: |
| Homepage control | 64.6 ms | 37.3 ms | 6.2 ms | 88.9 ms |
| Homepage final | 64.3 ms | 16.1 ms | 7.7 ms | 253.6 ms |
| Listing control | 46.3 ms | 47.3 ms | 1.8 ms | 154.9 ms |
| Listing final | 59.7 ms | 63.1 ms | 5.7 ms | 295.3 ms |
| Product control | 63.1 ms | 22.2 ms | 5.7 ms | 43.3 ms |
| Product final | 41.1 ms | 43.4 ms | 6.3 ms | 89.1 ms |

TTFB is essentially unchanged in the selected homepage traces. Earlier resource
discovery is verified, but the larger render delay offsets it. That is the remaining
problem; there is no basis here to invent an image-transfer, font or database fix.

## Other diagnostics

- **Images:** existing WebP files and responsive dimensions/srcsets are unchanged.
  Listing selects the 640-pixel, 16,912-byte fixture image. Original uploads and
  public derivatives were not rewritten. No AVIF conversion or quality reduction
  was kept without evidence that it would address the measured bottleneck.
- **Fonts:** Arial/Helvetica/system sans-serif; zero external font requests and
  zero registered web fonts in the runtime captures. No font preload was added.
- **JavaScript:** initial raw size remains **336.52 kB**, estimated transfer
  **96.46 kB**. Admin remains **305.00 kB / 85.65 kB**. Both retain the 300 kB
  warning and 350 kB hard budgets. No budget was raised. Angular/core/router/common
  and RxJS dominate the static graph; there was no safe measured framework removal.
- **Hydration:** the inspector records SSR `ngh` attribute removal for the root
  and page, plus long tasks. This is an observation proxy, not an Angular-wide
  completion timer, and deferred grids intentionally finish later. No field INP
  claim is made. The original product runtime capture contains root-only
  observations; the inspector's page-selector correction is available for future
  captures, and no product-page completion time is inferred here.
  Runtime first-navigation TTFB may include compilation warmup;
  warmed Lighthouse trace TTFB is used for the comparison above.
- **Cache:** nonce-bearing SSR HTML remains `no-store`; hashed JS/CSS retain
  `public,max-age=31536000,immutable`. Warm reloads transferred zero JS bytes in
  the browser captures. Public stock/catalog reads retain their existing policy;
  no personalized or stock-bearing HTML was put in a shared cache. Cross-origin
  image ResourceTiming zeros are not treated as cache hits without Timing-Allow-Origin.
- **API:** five warm reads per homepage/listing/detail endpoint were timed through
  the existing SSR proxy; exact samples/medians are in the runtime evidence. They
  were **27.4/17.4/16.6 ms** in the control and **34.5/18.4/20.9 ms** in the final
  capture. They do not identify an API bottleneck. No query, index, Redis, stock or order behavior
  was changed. Existing PostgreSQL query-plan/integration checks were rerun.
- **Critical CSS:** Angular's existing critical-CSS inlining and component styles
  were preserved. Inline/external style inventories are recorded in the runtime
  evidence. No content was hidden or removed to improve the score.

## Regression verification

| Check | Final result |
| --- | --- |
| Complete Release backend build | Passed; 0 warnings, 0 errors |
| Real PostgreSQL backend suite | **165 passed, 0 failed, 0 skipped** |
| Angular storefront production SSR/browser build | Passed |
| Angular admin production build | Passed |
| Foundation desktop/mobile cases | 22 passed |
| Catalog desktop/mobile cases | 32 passed |
| Admin upload/variant/inventory/merchandising/shipping cases | 10 passed |
| Shopping cases | 4 passed |
| Order/COD/cancellation/return cases | 4 passed |
| Customer/CMS/notification cases | 4 passed |
| Responsive visual cases | 4 passed |
| **Total browser cases** | **80 passed, 0 failed** |

The responsive suite checked **140 page states** at **1440, 768, 390 and 320 px**,
with no captured page errors, broken images, horizontal overflow or automated
WCAG 2/2.1 A/AA axe violations. Small-control heuristics remain recorded for manual
review; these checks are not a complete manual accessibility certification.
Intentional CSP/fault-injection tests are separate from unexpected browser errors.

The new loading case also exercises the deferred homepage wishlist and quick view,
checks that the responsive preload is emitted correctly in SSR and reused once,
and checks eager/lazy behavior after sorting, pagination, reload and client routing.
Existing authenticated product upload, variant stock, manual collection ordering,
CMS curation, shipping, checkout, reservation and customer security tests all pass.

The first foundation attempt timed out because its local secure-admin redirect
required the development API, which was not running. Starting that existing
dependency resolved it; the entire foundation suite was rerun successfully. No
assertion was skipped and no security/rate-limit setting was weakened. Iteration
also caught server-DOM preload serialization issues, corrected before the final
build. There are no remaining functional test failures.

The final read-only development-database comparison found **no differences** in
the existing checked product/variant/inventory/CMS/shipping values, counts or
migration history. There is still 1 staff user, 0 customers, 0 orders, 1 product,
3 variants, 1 media record and zero on-hand/reserved stock. Migration count remains
11; no migration was added. **Checkout remains false, enabled/approved shipping
rates remain zero, and no disposable test databases remain.** Historical Phase 10,
12 and 13 verification artifacts/screenshots were preserved separately.

Final TRX:
`tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-15_21_11_28_net10.0.trx`.
Logs are `.local/performance-correction-*-build.log`,
`.local/performance-correction-backend-tests.log` and
`.local/performance-correction-test*.log`. Detailed final responsive evidence is
under `.local/performance-correction-visual/` and the portable JSON files alongside
the screenshots. Earlier Phase 13 tests are not substitutes for this run.

The final local preview was verified in Edge with TLS validation enabled:
[storefront](https://localhost:7080/), [catalog](https://localhost:7080/products),
[admin products](https://localhost:7080/admin/products),
[admin login](https://localhost:7080/admin/login),
and [direct SSR](http://localhost:4200/). API readiness returned 200, disabled
checkout options returned 200/PKR/false, and anonymous operations access returned
401. The populated performance fixture has been stopped and cleaned up.

## Evidence and reproduction

- [Unchanged-source Lighthouse control](verification/phase-13-correction-before-metrics.json)
- [Final Lighthouse measurements](verification/phase-13-correction-after-metrics.json)
- [Comparison, timing decompositions and trial ranges](verification/phase-13-performance-comparison.json)
- [Final builds, tests and data-safety checks](verification/phase-13-correction-checks.json)
- [Trusted HTTPS preview check](verification/phase-13-correction-preview.json)
- [Control runtime](verification/phase-13-correction-before-runtime.json) / [final runtime](verification/phase-13-correction-after-runtime.json)
- [Storefront bundle graph](verification/phase-13-correction-storefront-bundle.json) / [admin graph](verification/phase-13-correction-admin-bundle.json)
- [Desktop/mobile screenshots](visual-qa/performance-correction/README.md)

Use the existing production builds and `scripts/test-catalog-browser.mjs --preview`
with `RIPPLERS_PERFORMANCE_FIXTURE=1`. Point `STOREFRONT_URL` and
`CATALOG_PREVIEW_URL` at `http://127.0.0.1:4300`, set a new `PERFORMANCE_PHASE` label,
and run `scripts/measure-catalog-performance.mjs`. Run
`scripts/inspect-storefront-performance.mjs` separately, using
`PERFORMANCE_DIAGNOSTICS_OUTPUT` for its destination. Do not run tests/builds during
Lighthouse. Stop the guarded fixture using `.local/catalog-preview.stop` so its
database and owned objects are cleaned up. Never point mutation tests at real data.
For the complete foundation suite, also start the existing development API using
`scripts/start-api.ps1`; its admin redirect targets the existing HTTPS origin.
Other mutation suites use their own guarded fixture accounts/databases.

## Remaining limitations and next decision

The homepage needs further paint/main-thread profiling under a controlled CPU/power
state and the intended HTTPS/HTTP2 hosting path, using approved real campaign assets
and representative content. The current fixture uses local HTTP/1.1; a production
transport result must be measured separately, not inferred from these scores.
Consider a recorded DevTools CPU/paint profile and a same-session interleaved A/B
experiment before accepting another homepage change. Re-encoding assets, changing
framework/build internals or removing interactions is not justified by this run.

The retained loading correctness changes do not make the homepage LCP target pass.
This limitation remains for review; nothing was deployed or activated to conceal it.
