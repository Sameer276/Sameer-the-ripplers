# Phase 13 — catalog, merchandising and storefront polish

Performance follow-up, **15 November 2026**:
[correction report](phase-13-performance-correction.md). Final verification passed,
but the homepage mobile LCP target remains unmet. The measurements below are the
historical Phase 13 results, not the follow-up's results.

Verified **13 November 2026 (Asia/Karachi)**. Phase 13 is complete for review.
Nothing was deployed. Live checkout remains disabled, all development shipping
rates remain disabled/unapproved, and no real product, inventory, customer, order
or administrator credential was changed.

## Scope and implementation

The existing catalog, inventory, media, CMS, storefront and design were extended.
See the [audit](phase-13-catalog-audit.md) for the existing-versus-missing feature
matrix. No duplicate catalog module, new package or clothing taxonomy was added.

Existing PostgreSQL product lifecycle, categories, collections, rich descriptions,
tags, SEO, size guides, individual variant SKUs/prices/compare-at prices/weights,
audited stock management, secure uploads, media ordering, filters, search, cart,
wishlist, responsive images and unpublished-product visibility rules were retained.

Targeted additions/fixes:

- Configurable clothing facts (such as fabric, fit, care and measurements), saved
  in PostgreSQL and displayed only on published product pages. Names/values are
  administrator supplied; no size system or garment facts are imposed.
- Additional arbitrary variant options through the existing three-option model.
  Variant readback now follows configured option/value order instead of GUID order.
  Explicit editor Unpublish/Archive controls retain stock and history.
- Exact validated original bytes retained privately for **new** uploads, with
  authorized attachment download. Public images remain optimized, metadata-stripped
  WebP derivatives. Copies own separate source objects; legacy masters stay intact.
- Transactional, versioned manual collection ordering, with paginated admin controls.
  Saving a product preserves existing collection positions. Public collection pages
  default to manual order and continue to filter hidden products.
- Real best sellers: all-time delivered units whose COD payment is collected.
  Pending, uncollected, cancelled, returned/refunded and nonpublic products do not
  rank. There are no invented rankings when qualifying sales are absent.
- Site CMS selection/sequencing of up to 12 homepage featured products, reusing its
  save/preview/approve/publish workflow. Featured categories/collections retain the
  configured sequence. Later unpublished products disappear from public curation.
- Mobile gallery swipes, keyboard arrows, and correct default variant imagery.
  Vertical scrolling, pinch zoom, thumbnail navigation and the existing zoom dialog
  remain available.
- Product-editor CSS moved to its lazy route, reducing the initial admin payload.

## Preview and administration

The local API/admin and SSR previews were left running after verification:

| Purpose | URL |
| --- | --- |
| Administrator login | https://localhost:7080/admin/login |
| Product list | https://localhost:7080/admin/products |
| Add a draft product | https://localhost:7080/admin/products/new |
| Edit an existing product | `https://localhost:7080/admin/products/<product-guid>` — use Edit on its list row |
| Categories | https://localhost:7080/admin/categories |
| Collections and manual order | https://localhost:7080/admin/collections — Edit a collection |
| Variant inventory/history | https://localhost:7080/admin/inventory |
| Homepage curation | https://localhost:7080/admin/content/site |
| Storefront | https://localhost:7080/ |
| Catalog | https://localhost:7080/products |
| Product details | `https://localhost:7080/products/<published-slug>` |
| Direct SSR preview | http://localhost:4200/ |

The real store was not populated for screenshots. Populated test pages used isolated
PostgreSQL/Redis/Garage fixtures, which have been removed. Their temporary product
URLs are deliberately not presented as permanent preview links. Use your existing
administrator account; no additional account or credential reset was performed in
the development store. HTTPS verification used the trusted certificate, without
ignoring TLS errors. Anonymous access to the protected operations API returned 401.

## Database and safety verification

Applied additive migration **`20261112220608_CatalogClothingAttributes`** to the
configured development database **`ripplers`**. It adds only the non-null jsonb
`products.attributes_json` column with an empty-array default. Migration history
now has **11 entries**. A repeat migration run reported the database up to date;
EF reported **no pending model changes**.

Before/after checks matched existing product field, complete variant, inventory,
CMS and shipping-rate digests. Counts remained: 1 staff user, 0 customers, 0 orders,
1 product, 3 variants, 1 media record, 0 on-hand and 0 reserved stock. Checkout is
false; enabled shipping rates = 0; approved shipping rates = 0. No disposable test
databases remained after fixture cleanup. Only the expected migration count changed.
These checks cover the development database, not an uninspected production system.

## Builds and tests

| Check | Final result |
| --- | --- |
| ASP.NET Core Release build | Passed; 0 warnings, 0 errors |
| Complete backend suite against real PostgreSQL | **165 passed, 0 failed, 0 skipped** |
| Storefront Angular production SSR/browser build | Passed |
| Admin Angular production build | Passed |
| Foundation browser suite | 22 passed |
| Catalog browser suite | 30 passed |
| Admin browser suite | 10 passed |
| Shopping/cart/checkout fixture browser suite | 4 passed |
| Orders/shipping/COD fixture browser suite | 4 passed |
| Engagement/customer/CMS fixture browser suite | 4 passed |
| Responsive visual suite | 4 passed |
| **Total browser cases** | **78 passed, 0 failed** |

Six new PostgreSQL tests cover configurable attributes/three-option variants and
ordering, validation, collection moves/stale versions/resaves, real sales ranking,
exact private original download/copy, and CMS curation/visibility. Existing security,
inventory reservation/concurrency, upload abuse, shipping, checkout, customer and
order regressions pass. A tracked-join issue found during implementation was fixed
with an untracked collection-position read; the complete suite subsequently passed.

The new desktop/mobile admin workflow creates isolated TEST ONLY merchandise,
configures eight variants and three option types, checks individual prices/SKUs/
weights/stock, uploads two images, reorders/assigns them, downloads the private
original, publishes, checks the public gallery/cart, orders collection members,
publishes fixture homepage curation, then unpublishes/archives the test product.
Mobile gallery gestures use real Chromium touch events. No real order was placed.

The responsive suite inspected **140 page states** at **1440, 768, 390 and 320 px**:
no horizontal overflow, broken images, captured page errors or automated WCAG
2/2.1 A/AA axe violations. New editor/product/collection workflows also ran axe.
Automated accessibility checks are not a complete manual accessibility certification;
the visual scanner still records small-control heuristics (including inline links
and native checkboxes) for later manual touch-target review.

Final backend TRX:
`tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-13_03_45_26_net10.0.trx`.
Local logs are `.local/phase13-backend-tests.log`, `.local/phase13-final-test*.log`,
`.local/phase13-*-build.log`; complete visual traces are `.local/phase13-visual/`.
Re-run through the existing repository SDK wrapper, npm build scripts and
`test`, `test:catalog`, `test:admin`, `test:shopping`, `test:orders`,
`test:engagement`, `test:visual` scripts. No production rate limit was relaxed.

## Performance measurements

Lighthouse **13.6.0**, Edge 157, Node 24.22.2, Windows/i7-14700HX. Three cold-cache,
fresh-browser mobile trials per page with Lighthouse's simulated mobile network
and 4× CPU slowdown; one desktop trial per page. SSR/API were warm. Catalog/detail
pages contained isolated test records and conceptual fixture images.

| Page | Mobile median score | Mobile median LCP | Mobile median TBT | CLS | Desktop score / LCP |
| --- | ---: | ---: | ---: | ---: | ---: |
| Homepage | 93 | 2736 ms | 185 ms | 0 | 100 / 614 ms |
| Product listing | 96 | 2513 ms | 116 ms | 0 | 100 / 596 ms |
| Product details | 98 | 2273 ms | 25 ms | 0 | 100 / 619 ms |

All measured runs scored 100 for automated accessibility and best practices.
Mobile score ranges were 92–93, 93–98 and 97–99 respectively. **Homepage and listing
mobile LCP do not meet 2.5 seconds in these median trials**. Field INP was not
measured; TBT is a lab metric, not an INP substitute. These local synthetic results
do not prove performance with the final photography, hosting, CDN or live traffic.

The remaining initial-bundle warnings were investigated through the actual static
import graphs, not hidden by raising budgets:

| App | Raw initial bundle | Estimated transfer | Result |
| --- | ---: | ---: | --- |
| Storefront | 336.52 kB | 96.47 kB | 36.52 kB above the 300 kB warning threshold |
| Admin | 305.00 kB | 85.65 kB | 5.00 kB above the 300 kB warning threshold |

Framework/router/common/RxJS dominate the initial graph; application contribution
is approximately 15 kB. The admin editor and rich-text library remain lazy
(425.56 kB raw editor chunk). Moving editor-only CSS saved **1.17 kB** against the
same Phase 13 build before deferral (306.17 → 305.00 kB); storefront initial size
remained unchanged. The 350 kB hard initial budgets remain intact. No new dependency
was added and no security, hydration or accessibility behavior was disabled.

Lighthouse flags approximately 28 KiB potentially unused JavaScript on the homepage;
this is mostly shared runtime code, not evidence it can safely be deleted. The
homepage hero already has responsive srcsets, eager loading and high fetch priority.
The listing LCP candidate can be a lazily loaded first-row product image; a future
carefully measured first-row priority change is preferable to making every card
eager. Re-measure with the approved real catalog and hosting before launch.

Machine evidence:
[checks](verification/phase-13-checks.json),
[metrics](verification/phase-13-metrics.json),
[storefront graph](verification/phase-13-storefront-bundle.json),
[admin graph](verification/phase-13-admin-bundle.json),
[trusted preview](verification/phase-13-preview.json).
Raw Lighthouse JSON is retained under `.local/phase13-preview/`.

## Screenshots and remaining owner requirements

[Screenshot index](visual-qa/phase-13/README.md) contains ten actual browser captures
of desktop/mobile product editing, variant editing, collection ordering and public
product/collection pages. All populated examples are explicitly TEST ONLY fixtures.
They are not published real merchandise or approved product photography.

Supply your real catalog facts, option systems, SKU matrix, prices, counted stock,
verified shipping weights, size/measurement guides, licensed photography and alt
text, campaign/collection choices, and approved SEO copy. Brand logo/favicon,
campaign/category assets, contact details and policies remain subject to the
[branding/content checklist](branding-content-checklist.md) and
[business launch checklist](business-launch-checklist.md).

Remaining limitations:

- Existing pre-Phase-13 optimized masters cannot reconstruct original uploaded
  bytes. Preserve your independent source/archive backups.
- Clothing facts are product-level text attributes, not variant-level custom facts
  or automatic facet definitions. Full-text search remains title/description based.
- Up to three option types, 30 values each and 100 combinations; weights have the
  existing 0.01 kg precision. Larger/more precise catalogs need a separate review.
- Homepage product picker currently lists the first 1000 published products;
  larger catalogs need picker pagination. Manual collection order itself is paged.
- Seasonal collections use existing manual membership/publication. Automatic rules,
  campaign scheduling and redirects for changed product slugs are not implemented.
- Best sellers are all-time qualifying units, with no date-range campaign ranking.
  Related products use categories. Wishlist remains browser-local as disclosed.
- Bundle warnings and the measured mobile LCP gaps remain; no field INP claim.
- Real product publication, legal/business approvals, verified courier tariffs and
  separate checkout/deployment approval remain launch decisions.

Follow [the first-real-product guide](phase-13-first-product.md) to prepare a draft
without changing checkout or publishing unapproved merchandise. Stop here for the
owner's Phase 13 review; no subsequent phase or deployment has started.
