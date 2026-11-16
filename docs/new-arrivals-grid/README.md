# Homepage New Arrivals — viewport-width grid

Verified locally on 17 November 2026 (Asia/Karachi).

Preview: https://localhost:7080/#new-arrivals

Only the homepage New Arrivals layout changed. Its heading stays centered. The
header, hero, other homepage sections, catalog data, backend, admin and checkout
were not changed by this adjustment.

## Measured desktop comparison — 1760px viewport

| Measurement | Before | After |
| --- | ---: | ---: |
| Grid width | 1440px | **1728px** |
| Outer margin, each side | 160px | **16px** |
| Columns | 4 | **4** |
| Column gap | 24px | **20px** |
| Each product image | 342 × 456px | **417 × 556px** |
| Image aspect ratio | 3:4 | **3:4** |
| Card width | 342px | **417px** |
| Full card height | 575.05px | **691.45px** |

Image width and height increased by about **21.9%**, with no fixed desktop image
height. Product titles reserve two lines in this section so prices align even
when a name wraps. No titles are clipped. Actual names, prices, discounts, stock
badges, wishlist and quick view remain intact.

- [Before desktop](before-desktop.png)
- [After desktop](after-1760.png)
- [Rendered reference at 1760px](reference-desktop-full.png)
- [Raw before measurements](before.json)
- [Raw after measurements](after.json)

## Responsive measurements

| Viewport | Columns | Each image | Gap |
| --- | ---: | ---: | ---: |
| 1760px | 4 | 417 × 556px | 20px |
| 1200px | 4 | 277 × 369.33px | 20px |
| 1199px | 3 | 375.66 × 500.88px | 20px |
| 1024px | 3 | 317.33 × 423.09px | 20px |
| 820px | 2 | 384 × 512px | 20px |
| 768px | 2 | 358 × 477.33px | 20px |
| 767px | 2 | 365.5 × 487.33px | 12px |
| 390px | 2 | 177 × 236px | 12px |
| 320px | 2 | 142 × 189.33px | 12px |

Screenshots: [1024px tablet](after-1024.png), [820px tablet](after-820.png),
[390px mobile](after-390.png). No horizontal overflow or page errors were detected
at any of these widths. Desktop prices share the same vertical position, and
images retain their portrait proportions.

## Image delivery and verification

The card component accepts a responsive `sizes` input with its previous value
retained as the default. Only New Arrivals supplies the new viewport/grid-specific
sizes. Existing product URLs and `srcset` are used; no images were generated,
resized, replaced or reimported. Existing 3:4 containers reserve space before the
images load, and every New Arrivals photo retains `loading="lazy"`.

The selected desktop files were decoded to check actual pixel dimensions against
the displayed images: [image-quality.json](image-quality.json).

- Angular storefront production build: **passed**.
- Existing desktop/mobile catalog browser regressions: **36 passed**.
- Nine viewport geometry/proportion/lazy-loading/overflow checks: **passed**.
- Existing initial bundle warning remains: **335.93 kB** against a 300 kB budget.
- No new Lighthouse score is claimed for this focused layout adjustment.

No backend APIs, database records, inventory, administrator settings or checkout
logic were changed. Nothing was deployed.
