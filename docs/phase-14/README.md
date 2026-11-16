# Phase 14 — catalog presentation review

Local review: 17 November 2026. No deployment or business-data migration.

## Preview and scope

- [Product listing](https://localhost:7080/products)
- [Search example](https://localhost:7080/search?q=shirt)
- [Collections directory](https://localhost:7080/collections): choose a collection to see the redesigned listing.
- [Categories directory](https://localhost:7080/categories): choose a category to see the redesigned listing.

The same listing component serves products, category details, collection details and search. The header, homepage, admin, product-detail and business workflows retain their existing designs. The earlier homepage New Arrivals improvements already present in the working tree are preserved.

## Implemented

- Full-width four-column desktop grid, two columns on mobile, two or three on tablet; 2:3 portrait image frames, 6px horizontal desktop gaps and 4px mobile gaps.
- Accessible 2/3/4-column controls with local preference persistence and viewport limits. Server-rendered CSS supplies the initial responsive layout before hydration.
- Right-side native modal filter drawer: dark backdrop, keyboard focus containment, Escape/close/backdrop dismissal, focus restoration, scroll locking, accordions and pinned actions. Before JavaScript loads, the same form remains operable through native details and GET submission. Form edits survive hydration.
- Existing backend search, category, collection, color, size, price, availability, featured and sort parameters remain URL-backed. Multi-value size/color filters, active counts, removable chips, reset and pagination use server results.
- Quick Add rechecks the current product. A single purchasable variant goes through the existing cart client; multiple purchasable variants open the compact existing variant selector. Stale availability produces an error rather than a cart write. Actual server cart validation remains authoritative.
- Touch-visible actions; desktop hover/keyboard actions; current PKR and compare-at prices; original wishlist; actual color swatches or named text when no verified color hex exists.
- Horizontal taxonomy links use existing database categories and collections; breadcrumbs and active states remain available.
- Existing optimized image URLs/srcsets, accurate responsive sizes, eager first-row image discovery, lazy later images and reserved frames.

## Screenshot comparison

The supplied brief referred to four screenshots, but none accompanied that message. The live rendered [Outfitters reference](https://outfitters.com.pk/collections/men-t-shirts) was inspected instead. Reference captures are in `reference/`; no reference imagery, logos or branding were copied.

| Viewport | Before | After | Filters |
| --- | --- | --- | --- |
| 1760px | [Before](before/1760.png) | [After](after/1760.png) | [Drawer](after/filters-1760.png) |
| 1440px | [Before](before/1440.png) | [After](after/1440.png) | [Drawer](after/filters-1440.png) |
| 820px | [Before](before/820.png) | [After](after/820.png) | [Drawer](after/filters-820.png) |
| 390px | [Before](before/390.png) | [After](after/390.png) | [Drawer](after/filters-390.png) |

Additional captures: [two columns](after/density-2.png), [three columns](after/density-3.png), [collection](after/collections.png), [category](after/categories.png), [search](after/search.png).

Measured default image frames (CSS pixels):

| Viewport | Columns | Image width × height | Horizontal gap |
| --- | --- | --- | --- |
| 1760 | 4 | 435.5 × 653.25 | 6 |
| 1440 | 4 | 355.5 × 533.25 | 6 |
| 820 | 2 | 407 × 610.5 | 6 |
| 390 | 2 | 193 × 289.5 | 4 |

## Verification

Production builds: storefront and admin pass. Initial raw bundles: storefront **336.09kB** (estimated transfer 96.41kB), admin **305.28kB** (85.72kB transfer). Existing 300kB budget warnings remain; budgets were not increased. The storefront was about 335.93kB before this work. No new dependency was installed and no new Lighthouse score is claimed.

Browser commands use the existing isolated fixture runners and Edge channel:

```powershell
$env:PW_BROWSER_CHANNEL = 'msedge'
node scripts/test-catalog-browser.mjs
node scripts/test-admin-browser.mjs --shopping
node scripts/test-admin-browser.mjs --engagement
```

The fixture databases, temporary fixture credentials and owned Garage objects are isolated from normal development data and cleaned by the runners. Checkout was exercised only inside that disposable fixture.

Backend APIs and server code were unchanged; standalone backend tests were not rerun for this presentation change. Browser tests exercise real PostgreSQL/API flows. See `verification-results.json` for the final counts and `browser-evidence.json` for viewport measurements, WCAG checks and console results.

Final results: **44 catalog + 6 shopping + 4 engagement = 54 passing browser tests**, zero failures. All four final viewport captures report no console errors, no horizontal overflow and no violations under the audited axe WCAG tags, both on the listing and in the open drawer. The repeatable browser accessibility test waits for the finite drawer entrance animation to finish before assessing text contrast.

Issues found and corrected during verification: filter summary semantics prevented role-based discovery; color group needed an explicit ARIA group role; filter footer needed a bounded scrolling field area. The multi-variant test initially used its literal title as a PostgreSQL web-search query: the standalone minus sign excluded the COD term. The fixture now uses a valid search phrase without changing search behavior or security.

Repeated rapid screenshot runs also reached the existing local request limiter. Final captures are paced; limits and CSP were not relaxed. Automated axe checks cover WCAG 2 A/AA and 2.1 AA tags, supplemented by keyboard, focus, responsive and no-JavaScript checks. These checks are not a complete manual screen-reader certification.

Read-only before/after hashes confirm products, variants, collections, media, inventory and user rows are unchanged; order count remains zero and checkout remains disabled: [preservation check](data-preservation.json).

## Deliberate limitations

- Product Type, Season, Gender and Fit Type filters are omitted because the public API has no supported query/facet contract for them. No local fake filtering was introduced.
- Optional second-image hover is omitted: the card DTO supplies one image; extra per-card requests would add unnecessary work.
- Imported colors without verified hex values display their actual names. Existing spelling differences such as `grey`/`Grey` and `L`/`Large` remain intact; normalizing catalog data requires a separate business decision.
- Imported products still have unconfigured stock and correctly remain unpurchasable. No inventory was invented. The original Active TEST ONLY product remains preserved and can still appear in the general listing (59 records including 58 imports).
- Selecting a saved desktop density can change the grid after hydration, since localStorage is unavailable to SSR. Initial default layout and image frames are reserved in CSS; no claim of a measured CLS/Lighthouse target is made.

## Modified files

All source paths below are under `apps/storefront/src/app/`:

- `catalog/listing.ts`, `listing.html`, `listing.scss`: shared listing composition, query handling and drawer form.
- `catalog/product-grid.ts`, `grid-density.ts`, `grid-preference.ts`: responsive grid and preferences.
- `catalog/active-filters.ts`, `catalog-tabs.ts`: URL chips and real taxonomy navigation.
- `catalog/card-quick-add.ts`, `quick-view.ts`: safe cart shortcut and compact variant selection.
- `ui/cards.ts`, `product-card.scss`, `color-swatches.ts`: opt-in catalog card presentation; default homepage card mode preserved.
- `ui/filter-drawer.ts`, `filter-drawer.scss`, `filter-accordion.ts`, `scroll-lock.ts`, `icon.ts`: drawer primitives and filter icon.
- `tests/catalog-browser/catalog.spec.ts`, `tests/shopping-browser/shopping.spec.ts`: catalog accessibility, hydration, preferences, drawer and real-cart regressions.
- `docs/phase-14/`: report, screenshots and verification evidence.

The earlier `home/home.html`, `home/home.scss` and `.arrivals-card` changes visible in the Git diff predate this Phase 14 work and were retained.

Stop point: ready for visual review. No deployment, administrator credential changes, publishing, shipping-rate activation or live-checkout activation was performed.
