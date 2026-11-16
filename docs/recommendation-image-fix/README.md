# You May Also Like — image and row alignment fix

Preview: [product page](https://localhost:7080/products/premium-white-t-shirt-with-logo), [polo page with T-shirt recommendations](https://localhost:7080/products/premium-white-polo).

## Root cause and fix

The previous redesign explicitly set `imageFit="contain"` on recommendation cards. The outer frames were already 3:4, but square cap photographs were letterboxed inside them and appeared shorter than model photos. Adding another frame-height override would not have fixed that painting behavior.

The recommendation fit override is removed. Cards now use the same ImageFrame and default centered `object-fit:cover` behavior as the working New Arrivals cards. A single shared aspect-ratio rule controls the image frame: New Arrivals and recommendations use 3:4; the existing catalog-listing variant retains 2:3 through a component CSS variable. No fixed image height or duplicate image wrapper was introduced.

An existing hover rule also scaled the frame itself. The full browser suite exposed a transient unequal bounding box under the pointer. That rule now applies only to other card modes; recommendation frames remain unscaled while their existing Quick Add/quick-view hover actions continue working. New Arrivals keeps its prior hover behavior.

Recommendation cards share CSS subgrid tracks for the photograph, title, price, colors and availability. Long titles, missing compare-at prices and wrapped color names can no longer shift neighboring prices or availability. Full names remain intact; no truncation or JavaScript height measurement is used in production. Quick-view overlays stay outside the row-sizing flow.

The responsive `sizes` hint accounts for cover cropping. A square photo covering a 3:4 frame needs source pixels for the frame's height, not just its width. At 1920px, the 380 × 506.66px cap frame now selects an existing 512px source instead of an undersized 384px source. Responsive srcsets and lazy loading are preserved. Original files and database media records were not modified.

Cover necessarily crops source edges; it uses centered, uniform scaling rather than stretching. The main product gallery retains its existing contained presentation. No original photograph was cropped or re-encoded.

## Before / after

| View | Before | After |
| --- | --- | --- |
| Desktop, 1440px | [Before](before/1440.png) | [After](after/1440.png) |
| Mobile, 390px | [Before](before/390.png) | [After](after/390.png) |

Additional captures: [1920px](after/1920.png), [1024px](after/1024.png), [768px](after/768.png), [real T-shirts and caps](after/tshirts-and-caps-1440.png).

## Measured verification

Playwright checked real cap, polo and T-shirt/model photographs, including square and portrait sources. An isolated transport fixture also exercises six distinct intrinsic image ratios, long titles, missing discounts and wrapped color labels. No fixture catalog/image/inventory records were written to the real database.

| Viewport | Columns | Image frame width × height | Within-row height difference |
| --- | --- | --- | --- |
| 1920px | 5 | 380 × 506.66px | 0px |
| 1440px | 5 | 284 × 378.66px | 0px |
| 1024px | 4 | 252.25 × 336.33px | 0px |
| 768px | 3 | approximately 252.66 × 336.88px | 0.015625px browser subpixel rounding |
| 390px | 2 | 193 × 257.33px | 0px |

Title, price and availability top positions differ by **0px within each measured real-product row** at all five widths. The assertions also verify rendered image boxes fill their frames, 3:4 proportions, centered cover fit, stable geometry under hover and no horizontal overflow. Subpixel rounding is tested with a tolerance below half a CSS pixel.

The real New Arrivals 1440px before/after geometry is exactly unchanged, including image widths/heights and cover fit: [comparison](new-arrivals-comparison.json). Automated New Arrivals checks cover all five requested widths.

Final real-page captures report no browser console/page errors or failed visible images. SSR/hydration, product gallery/zoom, variant selection, wishlist, overlays, cart and stock behavior pass the existing relevant browser regressions.

- Storefront Angular production build: **passed**. Initial raw bundle **336.13kB**, estimated transfer **96.37kB**. Existing 300kB budget warning remains; budgets were not changed.
- Full catalog/product browser suite: **66 passed**, four intentional large-catalog-only skips.
- Shopping/cart/stock browser suite: **6 passed**.
- Focused image-layout/homepage/overlay suite: **6 passed**, including two additional quick-view/wishlist cases added after the full run. Four cases overlap the full suite: **74 distinct browser cases passed**, zero remaining failures.
- Backend tests and Lighthouse were not rerun: this targeted fix makes no backend/API/database changes and makes no new Lighthouse claim. Admin was not changed or rebuilt.

Commands used (workspace Node executable can replace `node`):

```powershell
node node_modules/@angular/cli/bin/ng.js build storefront
$env:PW_BROWSER_CHANNEL = 'msedge'
node scripts/test-catalog-browser.mjs
node scripts/test-admin-browser.mjs --shopping
node scripts/test-catalog-browser.mjs recommendation-layout.spec.ts
```

Evidence: [measurements](measurements.json), [test results](test-results.json), raw before/after per-card rectangles under `before/` and `after/`.

An intermediate visual capture encountered mismatched browser chunks while the production output was being rebuilt. The local SSR preview was restarted after the final build and all final captures passed; this was not reported as a clean capture. No security setting or API rate limit was changed.

## Files changed for this fix

- `apps/storefront/src/app/catalog/product.html`: remove the recommendation-only contain override; use crop-aware responsive size hints.
- `apps/storefront/src/app/catalog/product.ts`: calculate those hints from existing source dimensions.
- `apps/storefront/src/app/ui/product-card.scss`: shared ratio rule, recommendation information subgrid and correctly scoped hover scaling.
- `tests/catalog-browser/recommendation-layout.spec.ts`: five-width row bounding-box assertions, mixed intrinsic image ratios, hover, New Arrivals, overlay and wishlist regressions.
- `docs/recommendation-image-fix/`: actual before/after captures and verification results.

Existing Phase 15 work and test-generated artifacts in the working tree were preserved. This fix does not alter the full-width grid breakpoints, homepage files, product data, prices, inventory, API contracts, media records, checkout, shipping configuration or admin. Nothing was deployed.
