# Product details and full-width recommendations

Preview: [real product page](https://localhost:7080/products/premium-white-t-shirt-with-logo), [catalog](https://localhost:7080/products).

The live [Outfitters product page](https://outfitters.com.pk/products/f0395-101) was inspected in Edge at desktop and mobile sizes. Captures are in `reference/`. The referenced comparison screenshots were not included with the latest brief, so the rendered site supplied the reference. No competitor assets, copy, branding or payment integrations were incorporated.

## Changes

- Compact uppercase title (14.4px desktop, 13.6px mobile), 14.4px bold PKR price, subtle compare-at price and a real percentage discount badge. Fit is shown below the title when a structured Fit attribute exists.
- Square 24px color markers inside 44px touch/keyboard targets, selected outlines, full accessible color names and hover/focus labels. A stored variant color hex supplies the actual swatch. When no hex is stored, a named marker is shown without inventing a shade.
- Minimal horizontal size controls with underlined selection. Sizes without purchasable stock are disabled; color choices remain available for viewing actual unavailable variants and their prices. The existing combination-matching rules and fresh availability requests are preserved.
- Single-value non-size/color options such as Gender render as compact text. Multi-value options remain selectable. Structured product attributes remain available in composition and Fabric & Care sections.
- Full-width uppercase Add to Basket, loading text/spinner, success confirmation and existing cart error feedback. Unavailable/unconfigured stock displays a disabled Out of Stock action. Cart, reservation and checkout services were not changed; the UI also guards against invalid submissions.
- Size Guide opens the existing accessible modal only when a guide is configured. Description remains readable; compact Size Guide, Product Details & Composition, Deliveries & Returns and Fabric & Care disclosures use actual product/public API content. Empty/unapproved policy sections are omitted.
- Approximately 60/40 desktop gallery/information layout, full-width mobile gallery, existing thumbnails, image navigation, zoom and swipe retained. Photos use contained frames to preserve garment details. The panel remains in document flow so long descriptions and keyboard controls remain reachable.
- Recommendations break out of the main constrained product area. **5 columns at 1440px+, 4 at 1024–1439px, 3 at 768–1023px, 2 below 768px**, with 5px desktop/tablet and 4px mobile gaps. Minimal YOU MAY ALSO LIKE heading, existing wishlist/Quick Add/quick view and truthful stock status.
- The existing category-based recommendation query now returns at most **five** public products instead of four. It retains current-product exclusion, publication/variant rules, deterministic ordering and real data. No recommendation engine, new endpoint or database migration was introduced.
- Recommendation frames use the requested **3:4** ratio; originals are preserved with `object-fit:contain`. Existing listing/homepage card proportions retain their prior defaults. Images remain lazy below the fold; the primary gallery image is eager/high priority. Responsive sizes now match the wider gallery and five-column recommendations.

## Screenshots and measurements

| View | Before | After |
| --- | --- | --- |
| Product desktop, 1440px | [Before](before/product-1440.png) | [After](after/product-1440.png) |
| Product mobile, 390px | [Before](before/product-390.png) | [After](after/product-390.png) |
| Recommendations desktop | [Before](before/recommendations-1440.png) | [After](after/recommendations-1440.png) |
| Recommendations mobile | [Before](before/recommendations-390.png) | [After](after/recommendations-390.png) |

Additional: [1760px product](after/product-1760.png), [1760px recommendations](after/recommendations-1760.png), [1024px product](after/product-1024.png), [1024px recommendations](after/recommendations-1024.png).

Isolated test-catalog demonstrations show configured stock, real stored color hex values and the active black purchase action: [desktop](fixture/purchasable-product-desktop.png), [mobile](fixture/purchasable-product-mobile.png). These records exist only in the disposable fixture, never in the real catalog.

| Viewport | Columns | Card image frame | Gap | Grid width |
| --- | --- | --- | --- | --- |
| 1760px | 5 | 348 × 464px | 5px | 1760px |
| 1440px | 5 | 284 × 378.66px | 5px | 1440px |
| 1024px | 4 | 252.25 × 336.33px | 5px | 1024px |
| 390px | 2 | 193 × 257.33px | 4px | 390px |

The five-column requirement reduces individual card width compared with the former four-column layout. The chosen 3:4 frames therefore are not taller at every viewport than the previous 2:3 catalog-style frames. Full-width alignment, narrower gaps, five products and preserved photo detail are the resulting priorities. The reference itself uses taller photographic framing; no product photos were cropped to imitate its photography.

Before recommendation captures contain native-lazy placeholders because they were taken immediately after scrolling; they demonstrate the previous layout, not broken product images. Final recommendation captures wait for actual visible images to decode. No before screenshots were reconstructed or edited.

## Verification

- Existing backend PostgreSQL suite: **166 passed**. New targeted recommendation regression: **1 passed**. All **167** unique backend tests exercised successfully; the new test verifies five unique recommendations, current-product exclusion and hidden draft/archive records.
- Full desktop/mobile catalog and product suite: **62 passed**, **4 deliberately skipped** large-catalog-only scenarios. Existing normal infinite-scroll tests pass.
- Shopping browser suite: **6 passed**, including real isolated cart writes, prices, quantities, variant stock, COD workflow/idempotency and reservation release.
- Customer/CMS/wishlist isolation browser suite: **4 passed**.
- Total: **72 browser checks passed**, zero remaining failures. Automated WCAG checks, SSR/hydration, gallery/zoom/swipe, focus restoration and responsive 5/4/3/2 geometry are covered.
- Real-browser visual/a11y checks at 1440, 1760, 1024 and 390px: no console errors, horizontal overflow or violations under axe WCAG 2 A/AA and 2.1 AA tags. Visible sampled images loaded successfully. Automated checks are not a complete manual screen-reader certification.
- Both Angular production builds pass. Storefront initial bundle **336.13kB**, estimated transfer **96.35kB**; admin **305.28kB**, transfer **85.72kB**. Existing 300kB warnings remain; budgets were not raised. No dependencies were added.

The gallery regression initially clicked immediately inside the existing 250ms post-swipe accidental-zoom guard. The test now respects that guard; gallery behavior was preserved. New recommendation test compilation needed an explicit catalog ProductVariant type because the test file also imports Redis's similarly named type. Both are corrected, with final checks passing.

The local API was briefly stopped to release Windows assembly locks during compilation and restarted with the same environment/addresses. PostgreSQL, Redis and Garage remain local. All test staff, products, stock and orders existed only in guarded disposable fixtures; their databases/storage namespaces were cleaned afterward.

Useful commands:

```powershell
node node_modules/@angular/cli/bin/ng.js build storefront
node node_modules/@angular/cli/bin/ng.js build admin
dotnet test tests/TheRipplers.Api.Tests/TheRipplers.Api.Tests.csproj -c Release --no-restore
$env:PW_BROWSER_CHANNEL = 'msedge'
node scripts/test-catalog-browser.mjs
node scripts/test-admin-browser.mjs --shopping
node scripts/test-admin-browser.mjs --engagement
node scripts/measure-product-details-performance.mjs
```

Actual results: [tests](test-results.json), [browser evidence](browser-evidence.json), [data preservation](data-preservation.json), [Lighthouse measurements/settings](performance.json).

## Performance

Lighthouse uses the normal real-product development storefront's production SSR build. Three fresh-browser simulated-mobile runs and one desktop-preset run are paced by 45 seconds; builds, browser regression suites and screenshot capture are finished first. The report records machine/browser versions and separate mobile/desktop throttle settings. Runtime errors and HTTP-429-affected trials are rejected.

Scores describe this product page and local lab environment. Real-user p75 LCP/INP are not available from an undeployed local application. No controlled before/after product-page Lighthouse experiment was performed, so historic phase scores are not treated as a comparable baseline.

| Metric | Mobile, three-run median | Desktop |
| --- | --- | --- |
| Performance | **96** (trials 97 / 96 / 96) | **100** |
| Accessibility | 100 | 100 |
| LCP | **2.607s** | **0.518s** |
| CLS | **0** | **0** |
| TBT | **94.5ms** | **0ms** |

The previously discussed 2.5s mobile lab LCP target is still slightly exceeded; no field Core Web Vitals claim is made. Results use Lighthouse 13.6.0 / Edge 157 on the local i7-14700HX machine, default simulated mobile throttling and the desktop preset. Raw reports are under `.local/phase15-lighthouse/`; the portable [summary](performance-summary.json) records the final measurements. No image quality reduction, catalog reordering, security relaxation or feature removal was used to obtain these scores.

## Remaining catalog/business limitations

- Imported stock is still unconfigured. Real products show Out of Stock and cannot be purchased; no quantities were invented to make the redesign look active.
- Most imported colors have names but no verified hex. Populate the actual color values through existing admin controls to obtain filled swatches; the UI does not guess missing hues.
- Fit/fabric/material metadata must be configured as structured attributes for dedicated attribute presentation. Existing descriptions may already mention these facts and are preserved verbatim; no facts are inferred from prose or invented.
- Size guides and approved shipping/returns information remain absent where not supplied/published. No promises, policies, installment options or contact information were added.
- Recommendations use existing category assignments. Broad legacy categories such as a general shop category can return mixed clothing/accessories. Refining the catalog's actual category assignments is a business task; products were not reassigned or renamed.
- The gallery retains one active image, thumbnails and zoom rather than copying the reference's multi-image desktop mosaic. Contained recommendation photos can have neutral whitespace when their original aspect ratio differs from 3:4.

## Modified files

- `apps/storefront/src/app/catalog/product.html`, `product.scss`, `product.ts`: page layout, attributes and public-information sections, full-width recommendations.
- `apps/storefront/src/app/catalog/product-selection.ts`, `product-selection.scss`: compact controls, real swatches, unavailable sizes, Size Guide, purchasing feedback.
- `apps/storefront/src/app/ui/cards.ts`, `image-frame.ts`, `product-card.scss`: optional contained photos and recommendation-only ratio; other card modes preserved.
- `services/api/Modules/Catalog/CatalogService.cs`: existing recommendation limit four → five.
- `tests/TheRipplers.Api.Tests/CatalogTests.cs`: recommendation visibility/cardinality regression.
- `tests/catalog-browser/product-polish.spec.ts`, `catalog.spec.ts`: UI, gallery, accessibility and selection checks; updated purchasing labels.
- `tests/shopping-browser/shopping.spec.ts`, `tests/engagement-browser/engagement.spec.ts`: current UI labels and disabled-size expectations.
- `scripts/measure-product-details-performance.mjs`: read-only reproducible product-page Lighthouse runner.
- `docs/phase-15/`: report and actual browser/test evidence.
- Existing `docs/verification/phase-10-*.json` reports were refreshed by the full backend tests. They are preserved: automatic approval review rejected restoring them to Git HEAD because it could overwrite working-tree changes. Fresh copies are also retained here.
- Existing `docs/phase-14-infinite/fixture/` screenshots and request/geometry evidence were also refreshed by the regression runners and left intact.

No deployment. Live checkout and provisional shipping settings remain disabled/unchanged. No real catalog, inventory, customer, account or order changes. Stop for visual review.
