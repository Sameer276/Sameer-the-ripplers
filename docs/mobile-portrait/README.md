# Taller mobile product photography

Verified locally on 18 November 2026. Preview: https://localhost:7080/products.

## Follow-up: remove mobile letterboxing

The owner rejected the uneven visible photograph heights caused by `contain`. Product cards now use centered **cover** again, filling the same 2:3 frames edge to edge. At 360px the cap, polo, T-shirt and second cap each fill **174 × 261px**, with no letterboxing. Responsive source-width hints account for the wider painted image when covering a portrait frame, preventing avoidable upscaling. Original files and media records remain untouched. Wider originals necessarily receive a centered crop; the earlier contained-image captures below document the rejected iteration.

[Corrected live mobile screenshot](filled-mobile-360.png). Storefront production build passed; all **14** targeted desktop/mobile image-layout, responsive-control, recommendation and wishlist tests passed. Live browser check found no horizontal overflow or page errors. The small heart/plus controls and taller frame dimensions were retained.

## Measurement-led change

The current cards already used **3:4**, so simply setting that ratio again would not increase their height. At the same 360px viewport, the public [Outfitters reference](https://outfitters.com.pk/collections/men-t-shirts) rendered its main product images at approximately **178.5 × 267.66px**, effectively **2:3**. The Ripplers previously rendered **168 × 224px**.

Mobile shared product cards now use **2:3**, 4px outer gutters and 4px column gaps. At 360px they measure **174 × 261px**: 37px taller than before (16.5%), and within approximately 2.5% of the reference dimensions. Exactly two columns remain on normal mobile widths. Desktop proportions and interactions are unchanged.

| Viewport | Each mobile media container | Columns | Horizontal gap |
| --- | --- | --- | --- |
| 320px | 154 × 231px | 2 | 4px |
| 360px | 174 × 261px | 2 | 4px |
| 375px | 181.5 × 272.25px | 2 | 4px |
| 390px | 189 × 283.5px | 2 | 4px |
| 430px | 209 × 313.5px | 2 | 4px |

Actual browser evidence: [before measurements](before/measurements.json), [after measurements](after/measurements.json), [reference image measurements](before/reference.json). The reference JSON also includes off-canvas image nodes; the main listing entries are the 178.5px-wide images at y=191px.

## Composition and image quality

Mobile product photographs use centered **contain** within the shared taller frame. Full-body source images already close to 2:3 fill it; square and wider originals retain their entire composition. Faces, footwear, garments and cap brims are not newly clipped to force a full-bleed layout. Other ImageFrame consumers retain their existing fit unless they opt into the new mobile-fit input; desktop product cards retain cover behavior.

A read-only audit inspected the 59 visible products: none lacked a primary image, 18 primary images were approximately square or landscape, and 15 were close to 2:3. See [source metadata audit](source-audit.json). Five real product cases were opened and visually inspected at 360px:

| Case | Frame | Entire painted source | Evidence |
| --- | --- | --- | --- |
| Cap | 174 × 261px | 174 × 174px | [Cap](after/cap-360.png) |
| T-shirt | 174 × 261px | 174 × 237px | [T-shirt](after/t-shirt-360.png) |
| Polo | 174 × 261px | 174 × 201px | [Polo](after/polo-360.png) |
| Trousers | 174 × 261px | 174 × 174px | [Trousers](after/trousers-360.png) |
| Full-body twinset | 174 × 261px | 174 × 261px | [Full-body](after/full-body-360.png) |

The space around wider originals is intentional. A wide photograph cannot fill a taller frame without either cropping or distortion. For a consistently full-bleed result like the reference, supply genuine 2:3 portrait photographs; this change does not manufacture missing framing or crop the originals. Any framing already present in the source image remains unchanged.

The original files and database media records were preserved. Existing optimized URLs, responsive sources and native lazy loading remain. Mobile `sizes` hints match the new card widths; recommendation hints no longer include a mobile crop enlargement. Loading skeletons use the matching mobile ratio to reserve stable space.

## Before/after at 360px

- [The Ripplers before](before/listing-360.png)
- [The Ripplers after](after/listing-360.png)
- [Outfitters reference](before/reference-360.png)

These are actual Edge browser captures at the same viewport width. Only the site's own assets are used in The Ripplers application. The reference screenshot is review evidence, not an imported brand asset. No exact visual parity is claimed because source compositions and store controls differ.

## Shared implementation

- `ui/image-frame.ts`: optional responsive mobile fit, leaving existing desktop/default consumers intact.
- `ui/cards.ts`, `ui/product-card.scss`: consistent taller product media and complete mobile source presentation.
- `catalog/product-grid.ts`, `catalog/listing.scss`, `catalog/grid-preference.ts`: two-column 4px-gap/gutter catalog geometry and matching responsive image hints. The same listing component serves all products, categories, collections and search.
- `home/home.scss`, `home/home.ts`: matching homepage product geometry for New Arrivals, populated Best Sellers, More to Explore and featured products. Taxonomy cards keep their own existing ratio.
- `catalog/product.scss`, `catalog/product.ts`: matching mobile related-product/recommendation geometry and image hints.
- `ui/skeleton.ts`: configurable placeholder ratio with unchanged default behavior elsewhere.
- `tests/catalog-browser/mobile-portrait.spec.ts`: five-width dimensions, whole-source fit and shared homepage checks. Existing mobile, homepage, recommendation and infinite-scroll expectations were updated for the intentional new ratio/gaps; desktop expectations remain.

Wishlist and quick-add retain their small visual controls and larger transparent touch areas. Availability, cart validation, filters, sorting and infinite-scroll code were not replaced. No product, price, stock, order, customer, credential, checkout or shipping configuration was changed; no deployment was performed.

## Verification

- Storefront Angular production build passed. Initial bundle remains **340.05kB**, estimated transfer **97.37kB**; the existing 300kB initial budget warning remains.
- All five actual mobile viewport captures: no horizontal overflow, console errors or Angular hydration errors.
- All five real composition cases: observed cumulative layout shift **0** during navigation/image loading in the local browser. See [composition measurements](composition.json). This is local evidence, not a field p75 CLS or Lighthouse performance claim.
- Automated coverage includes mixed square/landscape/portrait fixtures, equal media heights, product-information alignment, unchanged desktop proportions, SSR, lazy loading, infinite-scroll batches/deduplication, wishlist and stock-aware quick-add.
- Initial new tests assumed every fixture card had a photograph. The fixture's newest pagination records intentionally have none, so tests now distinguish valid image-less fallbacks and use its photo-bearing price-sorted catalog for composition checks. No production rule was relaxed.
- No backend code/schema changed, so no standalone backend suite was run. Browser workflows use isolated PostgreSQL/Garage fixtures; real catalog composition checks were read-only.

Final browser results: **98 catalog cases passed, 4 existing stress-fixture cases skipped; 10 shopping cases passed; 26 foundation cases passed**. Total: **134 passed, 4 skipped**. Fixture databases and owned object-storage files were cleaned up by their runners.
