# Phase 11 — Visual QA, usability and customer experience

Status: implemented and verified for review, 10 November 2026 (Asia/Karachi).
Production deployment and live checkout remain disabled. No real administrator
credentials or customer records were changed. No real messages or orders were
created. No application schema or approved technology-stack changes were introduced.

## Review scope and reference

The running production Angular builds were inspected in Microsoft Edge through
Playwright at desktop 1440 × 1000, tablet 768 × 1024, mobile 390 × 844 and narrow
mobile 320 × 740. Additional development-store smoke captures use 900 px height.
These are real browser executions with device emulation, not physical-device or
Safari verification.

The [Kotton Fruit homepage](https://www.kottonfruit.com/),
[collection listing](https://www.kottonfruit.com/collections/new-in) and
[product page](https://www.kottonfruit.com/products/kotn-legacy-faux-leather-jacket)
were opened in the browser. The comparison covered the announcement/header,
centered identity, dropdown navigation, large campaign banner, product-grid
density, gallery/variant controls, prices, mobile navigation and footer.
One repeat homepage request timed out; the initial three-size inspection and
subsequent exact listing/product URLs succeeded. Private reference captures and
inspection metadata are under `.local/phase11-reference/`.

The Ripplers retains its ivory/charcoal/olive palette, original textile study,
text identity, editorial sections, real catalog integration and explicit preview
labels. The reference uses a white promotional streetwear layout, campaign
photography, sales strips and third-party widgets. Its imagery, logo, product
claims, reviews, contact details and promotional terms were not copied into this
application. The Shopify screenshots supplied earlier guided the admin review:
dark sidebar, white cards, media workspace, organization column, variants,
inventory/shipping controls and sticky save actions remain intact.

## Findings and improvements

| Finding | Resulting behavior |
| --- | --- |
| Admin helper text failed AA contrast on the canvas | Muted text and eyebrows use darker colors, with existing styling retained. |
| Mobile admin navigation inserted a full-height sidebar above the page | A native modal drawer opens above the current page, makes background content inert, locks body scrolling, supports outside click/Escape, loops keyboard focus and restores the menu trigger. |
| Dashboard status rows consumed excessive vertical space | Three consistent metric cards, compact readable status labels and a responsive status grid bring recent orders and operations higher on the page. |
| Tablet/mobile product organization preceded the title and description | The product title/description card appears first; status and organization remain accessible in the single-column flow. Desktop organization stays beside the editor. |
| Several admin data tables had unnamed action headers or keyboard-inaccessible horizontal scrolling | Action columns are named; scrolling table regions are labeled and focusable. Action buttons have larger hit areas. |
| Checkout relied on one general error message | Required fields and optional email/postal fields show specific errors, expose `aria-invalid` and error descriptions, and focus the first invalid field. |
| Checkout review links ran together | Confirmation and edit/back actions have separate spacing and adequate touch areas. |
| Mobile delivery charges appeared below the order-confirmation button | The reviewed order summary, shipping, COD fee and final total appear above the confirmation action on small screens. A browser assertion checks this order. |
| Short-screen hero footer sat behind bottom navigation | Hero height responds to the available viewport; the scroll cue remains visible on the checked 320 × 740 screen. Mobile text/navigation labels are more legible, with bottom safe-area clearance. |
| Announcement content lacked a landmark; some empty/confirmation states skipped heading levels | The announcement is a named region; relevant headings follow the page hierarchy. |
| Product editor described inventory rules as future functionality | Help text now accurately explains physical-stock enforcement, unsupported backorders and separate checkout approval. |

No existing working product, inventory, account, marketing, CMS, order or COD
functionality was removed. Existing authentication, RBAC, CSRF, CSP, upload
validation, SSR and hydration behavior remain in place.

## Customer and administration journeys

The new visual test performs secure fixture-admin login; uploaded image/alt-text
editing; overview, product editor/list, inventory, orders, shipping, COD,
customers, discounts, CMS, banners, navigation, newsletter and notification views;
mobile menu keyboard navigation; homepage/search/filter views; size and stock
selection; cart add/update; invalid checkout submission; delivery review; COD
order placement and confirmation; and customer entry, tracking and directory
views.

The isolated order uses a clearly labeled TEST ONLY garment and original
conceptual textile image. The checked review shows PKR 1,000 merchandise,
PKR 250 shipping, PKR 50 COD charge and PKR 1,300 total before confirmation.
These are synthetic fixture fees, not approved Pakistan business rates. An
out-of-stock size cannot be added. Cart quantities recalculate against PostgreSQL.

Existing browser tests additionally exercise product creation, editing,
size/color generation, distinct inventory quantities, publishing/draft visibility,
secure image uploads, inventory idempotency/audits, customer registration/profile
and address/order journeys, wishlist isolation, discounts, CMS publication,
order fulfillment/cancellation/returns and COD cash reconciliation. Loading,
empty/error states, quick view, image zoom, filters, SSR without JavaScript,
hydration and SEO are covered by the foundation/catalog suites.

All authenticated changes and checkout activity use generated test accounts in
guarded `ripplers_test_<uuid>` PostgreSQL databases and owned Garage namespaces.
The runner cleans both up. The existing development administrator was never
reprovisioned or used by automation. The development store's existing published,
out-of-stock TEST product was inspected without editing or archiving it.

## Screenshots and browser evidence

Open [the visual gallery](visual-qa/index.html) for side-by-side before/after
comparisons and the required homepage, listing, detail, cart, checkout, dashboard,
product editor and orders screenshots. The [capture README](visual-qa/README.md)
explains the files, viewports, fixture isolation and reproduction commands.

- [Desktop homepage](visual-qa/after/home-desktop.png)
- [Mobile homepage](visual-qa/after/home-mobile-viewport.png)
- [Product listing](visual-qa/after/product-listing-desktop.png)
- [Product details](visual-qa/after/product-details-desktop.png)
- [Cart](visual-qa/after/cart-desktop.png)
- [Checkout](visual-qa/after/checkout-desktop.png)
- [Mobile reviewed charges](visual-qa/after/checkout-review-mobile-viewport.png)
- [Admin dashboard](visual-qa/after/admin-dashboard-desktop.png)
- [Admin editor](visual-qa/after/admin-product-editor-desktop.png)
- [Admin product with uploaded media](visual-qa/after/admin-product-edit-desktop.png)
- [Admin orders](visual-qa/after/admin-orders-desktop.png)

The [manifest](visual-qa/manifest.json) records 136 final page/state accessibility
checks across four widths, with zero detected axe violations, horizontal
overflow, broken visible images or captured console/runtime errors. An additional
24 existing-development-page checks returned HTTP 200 with no overflow or console
errors. Baseline checks identified five rule categories: contrast, empty table
headers, landmarks, heading order and keyboard-accessible scrolling regions.

Image-background contrast and some native-control checks require manual
judgment; incomplete results remain in the manifest. Keyboard operation,
Escape/focus return, modal tab containment and layout screenshots were reviewed.
This evidence does not establish full WCAG conformance, screen-reader coverage or
cross-browser/device certification.

## Builds and tests

| Verification | Result |
| --- | --- |
| Release backend solution build | Passed; 0 warnings, 0 errors |
| Backend tests, real PostgreSQL | 144 passed; 0 failed, 0 skipped |
| Storefront production build | Passed; 333.94 kB initial / 95.19 kB estimated transfer |
| Admin production build | Passed; 302.72 kB initial / 84.94 kB estimated transfer |
| Foundation/CSP browser suite | 22 passed |
| Catalog browser suite | 30 passed |
| Admin/product/inventory browser suite | 4 passed |
| Shopping browser suite | 4 passed |
| Orders/COD/lifecycle browser suite | 4 passed |
| Customer/marketing/content browser suite | 4 passed |
| New visual/accessibility/responsive journeys | 4 passed |
| Total distinct browser tests | 72 passed; 0 remaining failures |
| npm audit | 0 reported vulnerabilities |

Backend TRX:
`tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-10_22_53_32_net10.0.trx`.
Command logs are `.local/phase11-*.log`. The pinned axe-core dependency is used
only by development tests; no browser runtime library was introduced. The new
`npm run test:visual` gate is also included in CI; remote CI was not executed.

During implementation the new test harness needed corrected catalog/cart
selectors and distinct synthetic phones to respect abuse limits. A temporary
checkout typing error was fixed before the successful build. The stricter
keyboard loop and heading checks exposed actual UI issues, which were corrected
and rerun successfully. All affected suites passed after the final UI build.

Both applications remain below the unchanged 350 kB hard budget. The storefront
300 kB soft warning remains. The admin now has a 2.72 kB soft-budget warning from
the accessible menu and shared UI improvements; no warning threshold was raised.

## Performance and bundle investigation

See [Phase 11 Lighthouse measurements](verification/phase-11-metrics.json) and
[initial bundle attribution](verification/phase-11-bundle.json). Lighthouse uses
three fresh-browser mobile trials and one desktop trial per page, warm production
SSR/API processes, cold browser caches and default simulated mobile throttling.
Other builds, browser suites and load tests were stopped during measurement.

| Page | Phase 10 mobile score | Phase 11 mobile score | Median mobile LCP | Median CLS | Median TBT | Desktop score / LCP |
| --- | --- | --- | --- | --- | --- | --- |
| Homepage | 100 | 100 | 1.81 s | 0 | 13 ms | 100 / 0.47 s |
| Listing | 98 | 98 | 2.48 s | 0 | 19 ms | 100 / 0.60 s |
| Product | 99 | 99 | 2.16 s | 0 | 6.5 ms | 100 / 0.63 s |

All twelve runs scored 100 for Lighthouse accessibility and best practices.
The checked mobile trials stayed below 2.5 s LCP and every run had zero CLS.
Performance scores match Phase 10; small timing differences are not evidence of
a causal improvement. TBT is a lab diagnostic and does not establish field INP.

The homepage uses the actual local HTTPS development origin; populated listing
and product pages use the disposable HTTP loopback catalog preview and original
conceptual test images. The development homepage now has an existing published
TEST product, whereas Phase 10's homepage measurement had no published products;
that is a comparison limitation. This is a local lab sample, not field p75 LCP,
INP, a hosting capacity test or a production network measurement.

The storefront initial total rose from 333.50 to 333.94 kB (about 445 bytes), with
estimated transfer rising from 95.13 to 95.19 kB. Static import analysis finds
330,146 bytes of initial JavaScript; about 95% of attributable code comes from
Angular, RxJS and tslib. Application contributions are 13,542 bytes. Forms,
catalog routes, cart client, customer pages, overlays and rich editing remain
outside the initial storefront graph. No animation framework or extra storefront
dependency was added. Removing required router/hydration/HTTP behavior or raising
budgets to suppress the warning would not be a justified Phase 11 optimization.

## Preview and navigation

| Page | Exact local URL |
| --- | --- |
| Storefront | https://localhost:7080/ |
| Product listing | https://localhost:7080/products |
| Categories / collections | https://localhost:7080/categories / https://localhost:7080/collections |
| Cart / checkout | https://localhost:7080/cart / https://localhost:7080/checkout |
| Customer account | https://localhost:7080/account/login |
| Admin login / overview | https://localhost:7080/admin/login / https://localhost:7080/admin/ |
| Products / new product | https://localhost:7080/admin/products / https://localhost:7080/admin/products/new |
| Inventory / orders | https://localhost:7080/admin/inventory / https://localhost:7080/admin/orders |
| COD / shipping | https://localhost:7080/admin/cod / https://localhost:7080/admin/shipping |
| Customers / discounts | https://localhost:7080/admin/customers / https://localhost:7080/admin/discounts |
| CMS | https://localhost:7080/admin/content/pages |
| OpenAPI JSON | https://localhost:7080/openapi/v1.json |
| Existing HTTP public preview | http://localhost:4200/ |

Use the header's catalog menu, product cards, category/collection links and bag
control to explore the store. On mobile use the menu and bottom navigation. Sign
in with your existing administrator in your browser, then use the sidebar or
mobile modal menu for administrative pages. No password is needed in chat or
scripts for this review. Temporary populated fixture URLs are stopped and their
data removed after verification; the real development checkout stays disabled.

## Remaining issues and recommendations before deployment

1. Supply approved logo/campaign photography, category/collection imagery,
   product media/size guides and final promotional copy. Conceptual image and
   preview labels remain intentional and some secondary labels remain small.
2. Supply approved business contact details, legal/privacy/returns/shipping
   content, delivery geography, charges, COD rules and delivery estimates. The
   current empty states do not invent these decisions. Public best-seller
   ranking remains unavailable; no sales or review data is fabricated.
3. Connect and verify an approved notification/recovery provider. Live recovery
   delivery and customer email confirmation remain a launch dependency.
4. Perform physical iOS/Android and Safari/Firefox checks, screen-reader and
   keyboard-only assistive-technology review, and representative product/content
   testing before making accessibility or field-performance claims.
5. Track both soft bundle warnings and measure real-host performance and field
   INP when an approved staging environment exists. Keep SSR, hydration, security
   and accessible controls intact.
6. Complete the [Phase 10 release conditions](phase-10-results.md): approved
   hosting/TLS/secrets/admin MFA or access boundary, monitoring/alert delivery,
   off-host coordinated database/media/key recovery, operational ownership,
   residual vendor vulnerability review and remote CI/staging verification.

Stop after Phase 11 for owner review. Deployment, public access, real messaging
and live checkout activation are separate future decisions.
