# First real-product workflow verification

Reviewed **15 November 2026, Asia/Karachi**. This verifies the workflow using
isolated TEST ONLY records, not an actual approved launch garment. No real catalog
item, administrator credential or customer record is intentionally changed. No
checkout/rate activation, deployment or real order creation is authorized here.

## Gap found and targeted fix

The existing Add/Edit Product interface had media thumbnails and an SEO snippet,
but no private saved-product preview. A **Preview saved product** control now
reuses the existing authenticated product GET and staff media endpoints. No backend
entity, migration, service or public preview/token endpoint was added.

The dialog rereads the saved record and shows images, description, configurable
attributes, size guide, SEO and each variant's options/SKU/prices/weight/stock by
location. Unsaved form or media edits must be saved first. Preview is read-only;
it does not publish, reserve inventory or provide draft cart controls. Draft
products remain unavailable through public catalog endpoints. Text is rendered
with Angular escaping; untrusted product text is not inserted as HTML.

The new keyboard regression test caught focus not returning to the trigger after
Escape during implementation. Focus restoration was corrected and retested on
desktop/mobile. The native dialog provides modal focus containment, Escape/close
behavior and an accessible name. Automated axe checks cover the populated dialog.

The preview lives inside the existing lazy product-editor route. An unnecessary
additional defer wrapper was removed after bundle inspection. The admin production
initial bundle is **305.28 kB / 85.70 kB estimated transfer**, versus 305.00/85.65 kB
before this change; the 300 kB soft warning remains and the 350 kB hard budget was
not raised. The editor route is 434.26 kB raw. Storefront initial size remains
**336.52 kB / 96.46 kB estimated transfer**. No new package was added. Fresh
Lighthouse measurements are recorded separately below.

## Additional defect exposed by regression verification

The unchanged storefront's footer policy navigation failed once in the broad
suite and then **three times in six focused repeats**. Policy navigation used
buttons that required hydration. Those controls, including Privacy and Terms,
are now native links to the same destinations, with their existing styling
preserved. No policy body or publication state was changed.

A regression test verifies returns/privacy/terms navigation with JavaScript
disabled. The existing first-click policy test is retained with the correct link
semantics. **Twelve focused desktop/mobile repetitions passed** after the fix,
without increasing timeouts or weakening security. The footer remains server
rendered and policy pages still show pending-publication information when unapproved.

The catalog suite also found first-click wishlist failures in both viewport projects
on the previously deferred homepage grids. The nonessential grid hydration wrappers
from the earlier performance experiment were removed; the normal lazy home route
now hydrates its interactive cards normally. Responsive images, lazy below-fold
image loading, search/filtering, wishlist and quick view remain available. Existing
first-click behavior assertions were retained. This rolls back an optimization
that had not established an overall homepage performance benefit. This functional
correction does not establish a causal homepage LCP improvement.

The isolated shopping workflow additionally caught quantity resetting from **2 to
1** during early product-page hydration. Waiting for the first render alone was
insufficient: a stronger regression held the initial store configuration request
and reproduced controls enabling before Angular's initial stability/event replay.
Product purchasing controls now wait for `ApplicationRef.whenStable()` after the
first render, with a preparing-options status. A destruction guard prevents a
late callback updating a removed component. Product information and prices remain
server rendered; stock checks and server-side cart/reservation rules are unchanged.
The regression delays both the main script and initial configuration request,
verifies disabled controls, then checks quantity **2** through availability refresh.
Six focused desktop/mobile repetitions passed; both original shopping cases passed
twice in fresh databases. The original cart/checkout assertions are retained.

## What is verified

| Area | Evidence exercised in isolated data |
| --- | --- |
| Draft creation and editing | Actual admin form, PostgreSQL save/readback, stable variant identities and later edit/reload |
| Images | Two validated uploads, original download, saved alt text/order, primary and variant-specific images; actual decoded preview/public images |
| Clothing options | Eight combinations across Size/Color/Length plus configurable facts and size guide; the existing larger size/color case also runs |
| Prices, stock and weight | Individual SKUs, prices and compare-at prices; saved 0.35 kg test weights; distinct 7/0/3/1 stock quantities in the existing workflow |
| SEO | Saved title/description and public metadata/title after fixture publication |
| Private draft preview | Fresh authenticated read, saved-only guard, no version/status mutation, escaped text, private images, keyboard closure/focus and accessibility |
| Visibility | Draft detail returns 404 publicly, anonymous private product/media reads return 401, fixture publication exposes the product and unpublication/archival hides it |
| Storefront and cart | Real product images, option-specific PKR prices, variant availability, gallery/mobile gestures, related collection ordering and actual Add to bag integration |
| Updates | Changed product title/price/stock reflected after public reload through existing cache invalidation |
| Safety | Guarded disposable PostgreSQL databases and owned Garage namespaces; no mutation requests against the real admin/catalog |

All product names, prices, quantities, attributes and conceptual images in these
tests are fixtures. They are not recommended real-product values. Fixture product
publication exercises the authorized test workflow only. No real garment approval
is inferred from an automated pass.

## Verification results

| Check | Final result |
| --- | --- |
| PostgreSQL backend integration suite | **165 passed, 0 failed, 0 skipped** |
| Storefront foundation, desktop/mobile | **24 passed** |
| Public catalog, desktop/mobile | **34 passed** |
| Authenticated admin/product workflows, desktop/mobile | **12 passed** |
| Shopping, desktop/mobile | **4 passed** |
| Orders and inventory lifecycle, desktop/mobile | **4 passed** |
| Customer accounts/CMS, desktop/mobile | **4 passed** |
| Whole-journey visual/browser projects | **4 passed** at 1440, 768, 390 and 320 px |
| Complete browser total | **86 passed, 0 failed**, no automatic retries |
| Responsive/axe scan | **140 page states**, 0 automated violations, overflow, broken images or browser errors |
| Production Angular builds | **Both passed**; existing 300 kB soft warnings remain, 350 kB hard limits unchanged |
| Trusted local HTTPS preview | Homepage/readiness **200**, anonymous operations **401**, checkout **disabled**, currency **PKR** |

These are final full-run results after the fixes, rather than only targeted passes.
The initial footer/wishlist/quantity failures described above were genuine failures
and were not suppressed by retries or relaxed assertions. The scan also recorded
**214 small-control heuristic flags**, unchanged from the earlier review; these are
not equivalent to WCAG failures. Automated checks do not replace manual keyboard,
screen-reader, device and product-content review.

Backend TRX: `tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-15_22_19_33_net10.0.trx`.
Suite logs: `.local/first-product-test*.log`; raw visual captures/checks:
`.local/first-product-visual/`. [Product screenshots](visual-qa/first-product/README.md)
show the editor, variants, private preview and published fixture product. Historical
Phase 12/13/shipping images were preserved separately from this new evidence.

Machine-readable results: [checks and safety comparison](verification/first-product-checks.json),
[trusted storefront preview](verification/first-product-preview.json), and
[anonymous admin preview](verification/first-product-admin-preview.json).

## Real-data preservation and cleanup

The final comparison detected one additional draft product, two variants and one
image in the real development database. The audit records **Catalog.Duplicated**
at **15 November 2026, 22:55:09 Pakistan time**. The owner explicitly confirmed
making that duplicate while verification was running. It was preserved; no attempt
was made to delete, archive, publish or revert it.

The pre-existing TEST ONLY source product is **Active**; the owner's new copy is
**Draft**. These states were not changed. Review and archive unwanted TEST ONLY
merchandise before launch; this report is not approval to sell the fixture garment.

The original product and variant hashes still match the starting snapshot. Existing
stock, CMS and shipping-rate hashes match. User/customer/order counts, migrations
and stock totals are unchanged. Final counts are **1 user, 0 customers, 0 orders,
2 products, 5 variants and 2 media records**, with **0 on-hand/reserved stock**.
The count increases are the owner-confirmed duplicate, not fixture leakage.

All guarded test databases were removed (**0 remaining**) and the fixture runners
reported cleanup of their owned Garage objects. The development database remains
`ripplers`, with **11 migrations**, **checkout disabled**, **0 enabled rates** and
**0 approved rates**. No backend schema change, owner credential change, real
checkout/order request, or deployment was performed by this verification.

## Fresh performance measurements

Lighthouse **13.6.0**, Edge **157**, Windows, Intel **i7-14700HX**, Node **24.22.2**;
production Angular SSR build and warm isolated API processes. Each page has three
fresh-browser/cold-cache mobile runs with Lighthouse's default simulated network,
4x CPU slowdown and 412 × 823 viewport, plus one desktop-preset run. Listing and
detail trials overlapping a separate read-only preview check were discarded and
repeated serially. No builds or other browser suites ran during retained trials.

| Page | Mobile score median | Mobile LCP median | Mobile LCP range | Mobile TBT median | CLS | Desktop score / LCP |
| --- | --- | --- | --- | --- | --- | --- |
| Homepage | **96** | **2.728 s** | 2.727–2.735 s | 40 ms | 0 | **100 / 0.590 s** |
| Listing | **98** | **2.462 s** | 2.460–2.462 s | 3 ms | 0 | **100 / 0.584 s** |
| Product detail | **99** | **2.229 s** | 2.154–2.609 s | 0 ms | 0 | **100 / 0.621 s** |

Accessibility and best-practices scores were **100** on all retained Lighthouse
runs. The homepage still misses the **2.5 s LCP target**; one product-detail trial
also exceeded it. Earlier homepage 95/2.80 s is historical context, not a matched
control proving these functional fixes improved LCP. No further speculative
performance changes were made, and no field INP or real-catalog guarantee is claimed.
Retest with actual approved garment photographs before launch.

See [all samples and environment settings](verification/phase-13-first-product-metrics.json).
Raw reports: `.local/phase13-first-product-preview/`.

## Local review URLs

- [Storefront](https://localhost:7080/)
- [Administrator login](https://localhost:7080/admin/login)
- [Product list](https://localhost:7080/admin/products)
- [Add product](https://localhost:7080/admin/products/new)
- [Inventory](https://localhost:7080/admin/inventory)

The existing API and production-built storefront preview are running locally.
The real login renders over trusted HTTPS; unauthenticated Add Product navigation
returns to login. Saved product URLs contain their actual GUID. Fixture product
URLs/screenshots are not records to open in the real catalog after test cleanup.

## Manual first-product entry

Use your existing account at [Admin login](https://localhost:7080/admin/login).
Local links require the existing API and trusted development certificate.

1. Prepare your actual product facts, licensed photographs/alt text, size guide,
   category/collection, SEO and complete variant worksheet. Supply counted stock
   and physical weights; do not copy TEST values from screenshots.
2. Open [Add product](https://localhost:7080/admin/products/new). Enter the title,
   factual description and stable slug; keep **Draft** selected. Assign categories,
   collections, tags and relevant attributes.
3. Enter your sizes/colors and optional additional named option. Generate
   combinations and inspect every row. Enter each actual SKU, PKR price, legitimate
   optional compare-at price, physical weight and stock at the real location.
   Keep inventory tracking on for counted clothing stock.
4. Enter the approved size guide and SEO. **Save draft**. Reopen/reload to check
   persistence. Existing saved products use **Save changes**.
5. Upload your own photographs, add alt text, set primary/order and variant image
   assignments, then save again. Open **Preview saved product** and review all
   saved details. Use Close or Escape to return to editing.
6. Once the owner approves the exact saved garment, publish it. Publication makes
   it public even with checkout disabled. Open
   `https://localhost:7080/products/<your-approved-slug>` to review the actual
   customer layout, every size/color, PKR price, images and availability.
7. Add an available approved variant to the cart and check its selected options,
   price and quantity. This does not reserve stock. Keep checkout disabled and do
   not place a real order during this review. Save any corrections and reload the
   storefront; unpublish while corrections are unapproved. Archive discontinued
   merchandise to preserve its history.

Follow [the detailed first-product guide](phase-13-first-product.md) for upload
limits, option limits, stock/reservation semantics and merchandising. Shipping
coverage/charges and business policies still require separate approval.

## Preview scope and remaining requirements

The private preview is an admin saved-data dialog, not a pixel-identical storefront
replica, public draft URL, or checkout preview. Saved stock lines include their
location; storefront eligibility also depends on enabled locations and publication.
Rich description formatting and the full customer gallery/cart are reviewed on
the public product page only after approved publication. No shared preview token
or customer bypass was introduced.

Real product facts, photo rights, stock counts, size/fit accuracy, policy approval
and courier terms remain the owner's decisions. The earlier homepage LCP gap is
not considered resolved by these functional fixes. The fresh lab measurements above
apply to isolated fixture pages, not real garment photography or field traffic.
Stop after verification for owner review.
