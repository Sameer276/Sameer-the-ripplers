# Premium mobile storefront redesign

Verified locally on 18 November 2026 (Asia/Karachi). Preview: https://localhost:7080/products.

## Implemented

- Compact sticky white mobile header: centered The Ripplers identity, hamburger left, search/bag right. Header including its separator is 57px high, previously 65px. The redundant static country/currency announcement is hidden on mobile; desktop and existing CMS promotion configuration/content remain unchanged. There is no new announcement-management subsystem.
- Single-line truncated breadcrumb; compact collection/category/search heading with result count; one Filters / Sort entry point into the existing drawer. Mobile layout-density buttons and duplicate count/currency row are hidden visually. The live result status remains available to assistive technology. Desktop density controls remain functional.
- One-row horizontally scrolling taxonomy links, subtle active underline, no decorative scrollbar. Actual taxonomy routing is preserved.
- Shared mobile cards across homepage, catalog, category/collection/search listings, recommendations and wishlist: consistent 3:4 images, centered cover cropping, two-line names, bold PKR prices, muted genuine compare-at prices, existing colors and understated unavailable text.
- On mobile, stock/discount image badges, magnifiers and large quick-view/add/stock bars are hidden. Only the wishlist heart and an available-only 40px plus remain over photographs. Unavailable cards have no quick-add action. Desktop overlays and hover behavior remain.
- The plus reuses `CardQuickAdd`: fetch current product availability, validate stock and pricing, add a single valid variant or open the existing options dialog. Busy/success/error feedback and server/cart validation remain. No stock or reservation logic changed.
- Two-column mobile grids with 8px gaps and small gutters, including homepage and recommendations. Responsive image `sizes` hints match the new homepage/listing dimensions; original media files, lazy loading and responsive sources remain intact.
- Bottom navigation reduced to a compact 52px content area with safe-area padding, reserved page space and active Home/Collections states. Modal filter actions remain in the browser top layer, above bottom navigation, with safe-area padding.
- Existing infinite-scroll implementation retained: 12-item batches, request cancellation, deduplication, retry, end detection and Back restoration. No eager all-product fetch or new dependency was added.

## Measured layout

Actual local Edge viewport captures, device scale factor 1. The same product listing was used before and after. See [before measurements](before/measurements.json) and [after measurements](after/measurements.json).

| Measurement | Before, 390px | After, 390px |
| --- | --- | --- |
| Sticky header including separator | 65px | 57px |
| First product image top | 260.92px | 177px |
| First product media | 193 × 289.5px | 183 × 244px |
| Media ratio | 2:3 | 3:4 |

The first image starts approximately **84px earlier** (32% less space above the grid). At 1440px, header height, image start and media dimensions match the before baseline: 125px header, 336.92px image start, 355.5 × 533.25px media. The existing desktop four-column design is retained.

Verified 320, 375, 390, 430, 768, 1024 and 1440px: no horizontal overflow or browser/Angular hydration errors. Mobile media containers are equal within each row. Images use centered cover without distortion; original framing naturally determines the crop. No fabricated fit/fabric metadata was added to cards whose catalog DTO does not supply it. Colors without configured hex values retain their actual text labels in catalog cards.

## Screenshots and reference review

| Page | Before | After |
| --- | --- | --- |
| Mobile listing, 390px | [Before](before/listing-390.png) | [After](after/listing-390.png) |
| Desktop listing, 1440px | [Before](before/listing-1440.png) | [After](after/listing-1440.png) |
| Mobile homepage products | [Before](before/home-390.png) | [After](after/home-390.png) |
| Desktop homepage products | [Before](before/home-1440.png) | [After](after/home-1440.png) |

Filter drawer: [320px](after/filters-320.png), [390px](after/filters-390.png), [Desktop](after/filters-1440.png).

The public [Outfitters men's T-shirts listing](https://outfitters.com.pk/collections/men-t-shirts) was opened in Edge and captured at 390px: [reference screenshot](before/reference-390.png). Both the reference and The Ripplers before/after captures were visually reviewed. The result adopts image-first proportions, compact taxonomy and a small available-only plus; it does **not** claim visual parity. The Ripplers retains a centered logo, its own images, explicit availability, consent/policy behavior and compact bottom navigation. No Outfitters branding, product photography, policies or payment integrations were copied into the application.

## Verification

- Storefront and admin Angular production builds passed. Storefront initial bundle: **340.05 kB**, estimated transfer **97.37 kB**, versus 336.13 kB / 96.36 kB before. Admin: **305.28 kB / 85.72 kB**. Existing 300 kB budget warnings remain. No dependencies were added.
- Catalog desktop/mobile browser suite: **96 passed, 4 skipped**. Existing skipped cases are the separate 500-product stress-fixture scenarios. Normal real-pagination, cancellation, duplicate prevention, retry and end-of-results tests passed.
- Foundation desktop/mobile suite: **26 passed** (SSR, hydration, navigation, secure entry, CSP, missing/error states).
- Shopping desktop/mobile suite: **6 passed**. Covers actual single-variant quick-add, stale-stock refusal with zero cart writes, variant selection, prices, cart persistence and isolated checkout/inventory recovery. All PostgreSQL data and storage objects created by the fixture runner were disposable; no real orders or catalog records were created.
- Axe WCAG 2 A/AA and 2.1 AA: actual listing and drawer passed at 320, 390 and 1440px; isolated product/home accessibility regressions also passed. [Audit results](accessibility.json). The drawer audit waits for its entrance animation to finish so transient opacity does not produce false contrast failures. Automated checks do not replace a full assistive-technology audit.
- New tests cover seven-width image geometry, two-line titles, no mobile overlays, stock-derived plus visibility, wishlist, mobile filter/sort keyboard flow, safe-area bounds and active bottom navigation.
- Initial failures in new tests were corrected: optional missing-image records are valid; the default unfiltered fixture has no unavailable products, so the stock test now uses its actual out-of-stock size/color filter; sort is located by its accessible combobox role; Escape waits for the asynchronous drawer to open. A gallery regression test now waits for responsive image loading before decoding after a resize. Production security and stock validation were not weakened.
- Backend code was unchanged, so no standalone backend suite was rerun. Existing backend behavior was exercised by PostgreSQL-backed browser fixtures.

Read-only Lighthouse results and environment are recorded in [performance.json](performance.json). These are after-only local samples, not a matched before/after performance benchmark or field p75/INP evidence.

| Listing lab sample | Performance | Accessibility | LCP | CLS | TBT |
| --- | --- | --- | --- | --- | --- |
| Mobile | 89 | 100 | 3.71s | 0 | 30.5ms |
| Mobile repeat | 89 | 100 | 3.72s | 0 | 35.5ms |
| Desktop | 100 | 100 | 0.69s | 0 | 0ms |

**Remaining performance limitation:** mobile lab LCP still exceeds 2.5s. The identified LCP is the existing Vogue Baseball Cap photograph, requested from SSR as an eager, high-priority 640px WebP (approximately 108kB). The audit flags no render-blocking resource; main-thread blocking and layout shift are low. No original images, database media records or server caching/security rules were changed to improve a score. Historical Lighthouse results used other builds/content and are not a matched baseline; performance parity is not claimed. Further image delivery/encoding and cold-load analysis should be reviewed separately rather than hiding content or degrading image quality in this visual change.

## Changed implementation files

- `app.ts`, `store-shell.scss`: compact shell and active/safe-area bottom navigation.
- `catalog/listing.html`, `listing.scss`: compact mobile heading/toolbar and drawer action spacing.
- `ui/filter-drawer.ts`, `filter-drawer.scss`, `catalog/catalog-tabs.ts`: mobile labels and compact navigation.
- `ui/cards.ts`, `product-card.scss`, `catalog/card-quick-add.ts`: shared mobile card treatment and reuse of stock-aware plus actions.
- `catalog/product-grid.ts`, `grid-preference.ts`, `catalog/product.scss`: mobile grid gaps/gutters and responsive image sizing hints.
- `home/home.ts`, `home.scss`: matching homepage mobile card dimensions.
- `tests/catalog-browser/mobile-storefront.spec.ts`: new mobile regression coverage; existing catalog/home/recommendation/infinite/gallery tests updated for intentional mobile behavior while retaining wider-screen interaction coverage.

No database, product data, original images, inventory, customer records, administrator credentials, checkout activation, courier rates, backend APIs or production deployment were changed. The black main footer and light gray newsletter remain as approved.
