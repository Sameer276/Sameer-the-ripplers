# Homepage full-width visual consistency

Verified locally on 17 November 2026. Preview: https://localhost:7080/.

## Changes

The category, featured collection and More to Explore grids inherited the global centered container maximum width, while New Arrivals already had its own full-width geometry. They now share the homepage merchandising container and breakpoints:

- Desktop outer gutters: 16px; mobile: 12px.
- Desktop/tablet card gap: 20px; mobile: 12px.
- Products and collections: four columns from 1200px, three from 1024px, two below 1024px.
- Categories: three desktop columns with the current three categories, or four when at least four categories exist; the same tablet/mobile breakpoints apply.
- Shared existing ImageFrame component, portrait 3:4 media, centered cover cropping, responsive image candidates and lazy loading. Original files and media records are unchanged.
- More to Explore reuses the New Arrivals card information spacing and title reservation. Optional populated featured-product and Best Sellers grids also use the shared geometry.
- Consistent white section backgrounds, aligned heading gutters and reduced section spacing. New Arrivals, header, hero and footer appearance remain unchanged.

Best Sellers now renders only when the existing API reports popularity support **and** returns products. No empty section or sales rankings are fabricated. Its default navigation/footer links open `/products?sort=best-selling`, avoiding a dead homepage anchor when the section is absent. Backend ranking rules are unchanged.

Category and collection images retain the existing mapping to a real product in that taxonomy. Missing category photography keeps the intentional labeled fallback. The existing category schema/admin contracts do not expose category-image uploads; this task does not add a new backend feature or assign unrelated photographs.

An existing color-swatch container now has an explicit group role for its accessible label. No new dependencies were introduced.

## Measured geometry

Measured in Microsoft Edge against the running local storefront, device scale factor 1. Exact measurements and loaded-image checks are saved in [measurements.json](measurements.json).

| Viewport | Grid width | Product/collection columns | Media width × height | Category columns |
| --- | --- | --- | --- | --- |
| 1920px | 1888px | 4 | 457 × 609.33px | 3 |
| 1440px | 1408px | 4 | 337 × 449.33px | 3 |
| 1024px | 992px | 3 | 317.33 × 423.09px | 3 |
| 768px | 736px | 2 | 358 × 477.33px | 2 |
| 390px | 366px | 2 | 177 × 236px | 2 |

The 1920px category media are 616 × 821.33px; at 1440px they are 456 × 608px. Four-category desktop behavior is covered with an isolated browser response fixture. New Arrivals card/media dimensions at 1920px and 390px are asserted exactly equal to the saved [before baseline](before/new-arrivals.json).

## Screenshots

These are actual captures of the local application, using its existing catalog. Before/after pairs use the same viewport widths.

| Section | Desktop before | Desktop after | Mobile before | Mobile after |
| --- | --- | --- | --- | --- |
| Categories | [Before](before/categories-1920.png) | [After](after/categories-1920.png) | [Before](before/categories-390.png) | [After](after/categories-390.png) |
| Featured collections | [Before](before/collections-1920.png) | [After](after/collections-1920.png) | [Before](before/collections-390.png) | [After](after/collections-390.png) |
| More to Explore | [Before](before/more-1920.png) | [After](after/more-1920.png) | [Before](before/more-390.png) | [After](after/more-390.png) |

Full updated homepage: [Desktop](after/homepage-1920.png), [Mobile](after/homepage-390.png).

## Verification

- Catalog browser suite: **88 passed, 4 skipped** (existing intentionally skipped cases). Includes desktop/mobile homepage geometry at all five widths, equal media heights, fallback/link behavior, four-category configuration, Best Sellers visibility conditions, wishlist and quick view.
- Foundation browser suite: **26 passed**. An initial desktop API-failure test timed out because it opened the filter drawer only on mobile. The test now opens the existing drawer on both layouts; the complete rerun passed.
- Shopping browser suite: **6 passed**, including cart and guarded isolated checkout workflow tests. The runner removed its disposable database and owned storage objects.
- Both Angular production builds passed. Storefront initial bundle: **336.13kB**, estimated transfer **96.38kB**. Admin: **305.28kB**, estimated transfer **85.72kB**. Existing 300kB budget warnings remain; no Lighthouse performance score is claimed by this visual change.
- Live homepage: all five viewport measurements passed; no horizontal overflow, browser console errors or Angular hydration errors. Visible product/collection images decoded successfully.
- Axe WCAG 2 A/AA and 2.1 AA checks passed on the real desktop/mobile homepage and isolated four-category fixture. Automated checks do not replace a full manual accessibility audit.
- Backend tests were not rerun: no backend code, API contracts or database schema changed.

Browser tests used isolated fixture data. The live page captures and measurements were read-only. No production deployment, business-data modification, inventory change, checkout activation or provisional-rate activation was performed.

## Modified implementation files

- `apps/storefront/src/app/home/home.html`: shared wrappers, responsive image hints, conditional Best Sellers, More to Explore identifier.
- `apps/storefront/src/app/home/home.scss`: shared responsive grids, gutters and spacing.
- `apps/storefront/src/app/home/home.ts`: reusable responsive image sizes.
- `apps/storefront/src/app/ui/cards.ts`: optional taxonomy image-size inputs and swatch accessibility semantics.
- `apps/storefront/src/app/ui/product-card.scss`: reuse existing New Arrivals information layout for other homepage products.
- `apps/storefront/src/app/ui/navigation.html`, `ui/footer.ts`: functional Best Sellers destinations; unchanged appearance.
- `tests/catalog-browser/homepage-width.spec.ts`: new responsive and interaction regressions.
- `tests/catalog-browser/catalog.spec.ts`, `tests/e2e/storefront.spec.ts`: updated empty Best Sellers expectations.
- `tests/e2e/foundation.spec.ts`: open the existing filter drawer at both test viewport types.

Existing unrelated work was preserved. Browser runners also refreshed their existing historical fixture screenshot artifacts; those are not changes to application behavior.
