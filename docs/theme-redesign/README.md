# Storefront theme redesign

Completed locally for owner review, 17 November 2026 (Asia/Karachi). No deployment,
DNS change, checkout activation, shipping-rate activation or real order creation.

## Preview

- [Homepage](https://localhost:7080/)
- [Products](https://localhost:7080/products)
- [Product details](https://localhost:7080/products/premium-grey-trouser)
- [Collections](https://localhost:7080/collections)
- [Cart](https://localhost:7080/cart)
- [Checkout — still disabled](https://localhost:7080/checkout)
- [Customer sign-in](https://localhost:7080/account/login)
- [Admin — existing design preserved](https://localhost:7080/admin/login)

The local API and SSR storefront remain running. Refresh with Ctrl+Shift+R if an
older stylesheet is cached.

## Design review and implementation

Inspected the **rendered** [Kotton Fruit website](https://www.kottonfruit.com/) in
Edge at 1440×1000, 820×1180 and 390×844. Also inspected its rendered menu, listing
and product page. Reference screenshots are in [reference/](reference/); some
reference third-party widgets and lazy media were blank during capture. No
reference logo, photography, copy, offers, ratings or contact details were used
in The Ripplers application.

| Area | Earlier design | Updated implementation |
| --- | --- | --- |
| Theme | Ivory/green surfaces and warm fabric art | White #fff, ink #111, secondary #666, borders #e8e8e8, surfaces #f7f7f7; reusable storefront-only SCSS tokens |
| Header | Tall masthead with preview/logo-placeholder copy | Compact white sticky header, centered Ripplers wordmark, thin black announcement, existing functional icons |
| Navigation | Generic catalog menu | New arrivals, best sellers, collections, data-driven Tops/Bottoms menus, full catalog, conditional source Sale collection when verified discounted products exist |
| Homepage | Categories first, fabric editorial placeholders | Owner-supplied winter banner, new arrivals first, categories, honest best-seller state, featured collections, configured CMS promotions, spotlight/more products, service information and newsletter |
| Product cards | Warm surfaces, smaller text | Consistent 3:4 real photography, uppercase titles, PKR/compare-at prices, actual discount and unavailable badges, wishlist, quick view and subtle desktop hover |
| Product details | Softer editorial typography | Large gallery, restrained uppercase title, black selected options, clear pricing and bordered purchase controls; zoom/swipe/thumbnails preserved |
| Listings | Warm title area | White compact heading, clear filters/count/sorting, responsive grid and existing pagination |
| Other customer routes | Warm accents inherited through tokens | Cart, checkout, confirmation, customer accounts, wishlist, search, dialogs and empty/loading states inherit the new neutral system; semantic validation colors retained |
| Footer | Preview identity and green-black background | Black footer, shop/service links, existing policy status disclosures, approved business/social settings only and consent-aware newsletter link |

Real collection-card photos come from a published product in each collection.
Category cards use their own published product photo where available. Categories
without photography use clean text panels instead of fabricated images or the old
fabric artwork. Existing category names and assignments were not changed.

CMS Hero and Promotion placements remain supported. The owner's supplied winter
banner remains the default hero when no CMS Hero is published. Its responsive
preload exactly matches the rendered image. Desktop preserves the complete 16:9
artwork; mobile adds a touch-friendly collection link below it. A portrait mobile
campaign asset has not been supplied, so the reference's taller mobile crop was
not imitated by cutting off The Ripplers banner text or models.

## Functional and data protection

No backend schema, API, authentication, admin permissions or business-rule changes
were needed. Products, prices, descriptions, images, variant relationships,
inventory, accounts and checkout configuration matched read-only database hashes
before and after this work. **58 imported Active products, 175 variants and 14
Active collections** remain intact. See [data-preservation.json](data-preservation.json).

Unavailable/unconfigured variants remain unavailable. Existing inventory and
server-side cart/order validation are unchanged. The shopping regression exposed
an early-interaction timing issue: purchase controls now wait through the first
stable browser frame after hydration. This preserves quantities entered immediately
after selecting a variant. Tests still assert quantity 2, exact totals, stock
reservations, ownership and idempotency; the fixture explicitly waits for verified
availability before entering quantity. No arbitrary sleeps or relaxed assertions
were added to those tests.

Initial viewport-only rendering of taxonomy sections failed their SSR regression;
this was corrected to incremental hydration, preserving server-rendered links and
content. An unused template import was removed. Final storefront builds have no
new component-style budget warnings.

## Verification

| Check | Result |
| --- | --- |
| Storefront Angular production build | Passed; initial 335.93 kB raw / approximately 96.4 kB estimated transfer |
| Admin Angular production build | Passed; existing 305.28 kB raw initial bundle |
| Catalog desktop/mobile browser suite, including delayed-menu SSR state | 36 passed |
| Foundation/navigation/security desktop/mobile suite, including touchscreen widths | 26 passed |
| Shopping desktop/mobile suite | 4 passed |
| Customer accounts/CMS/consent desktop/mobile suite | 4 passed |
| Shipping/order lifecycle desktop/mobile suite | 4 passed |
| Browser regressions total | **74 passed** |
| Actual local-store visual review | 14 page/viewport combinations; no overflow or broken images detected |
| axe WCAG A/AA automated scans | Nine homepage/listing/product viewport scans; zero detected violations |
| Browser page/console errors in the local-store review | Zero |
| Real checkout | Remains disabled |

All write-based browser workflows used disposable PostgreSQL databases and isolated
Garage objects. Their fixture records were cleaned up. Real store data and admin
credentials were not used for those workflows. Backend code was unchanged by this
redesign; the backend suite was not rerun for these frontend-only changes.

Automated accessibility scans are a partial check, not a compliance certification.
axe flagged some checks for manual review; keyboard menu focus/Escape restoration,
mobile drawer operation and visible layouts were also checked. More detailed
results: [browser-review.json](browser-review.json).
Supplementary true touch-emulated mobile scans and the real-data tablet menu
check are in [touch-review.json](touch-review.json), with a
[tablet menu screenshot](after/tablet-touch-menu.png). Public navigation data has
its own per-page SSR transfer snapshot so delayed hydration does not replace the
first tapped link or refetch its catalog. Bubbling mouseover supports first-hover
replay; touch compatibility events are suppressed so a tap toggles only once.

The final collection-page scan found an inaccessible inner scroll area in a long
description. Long descriptions now use a native keyboard-operable disclosure with
all original text retained. Its final keyboard/axe check passed with zero violations:
[collection-review.json](collection-review.json),
[collection screenshot](after/mobile-collection.png).

## Screenshots and comparison

| View | Before | After |
| --- | --- | --- |
| Desktop homepage | [Before](before/desktop-home.png) | [After](after/desktop-home.png) |
| Tablet homepage | [Before](before/tablet-home.png) | [After](after/tablet-home.png) |
| Mobile homepage | [Before](before/mobile-home.png) | [After](after/mobile-home.png) |
| Desktop listing | [Before](before/desktop-listing.png) | [After](after/desktop-listing.png) |
| Desktop product | [Before](before/desktop-product.png) | [After](after/desktop-product.png) |

Homepage before captures were made at the start of this redesign. Listing/product
before images are preserved from the preceding real-store publication review.
After captures are real Edge screenshots of https://localhost:7080/ and its routes.

Additional screenshots: [mobile listing](after/mobile-listing.png),
[mobile product](after/mobile-product.png), [tablet listing](after/tablet-listing.png),
[tablet product](after/tablet-product.png), [cart](after/mobile-cart.png),
[disabled checkout](after/mobile-checkout.png), [customer login](after/mobile-account.png),
[collections](after/mobile-collections.png), [search](after/mobile-search.png).

## Performance and remaining limits

Measured Lighthouse results and environment are recorded in
[performance.json](performance.json). Three cold-browser mobile trials and one
desktop-preset trial are run per homepage/listing/product route on the normal
populated local store, after builds and browser regressions finish. Raw reports
remain under `.local/theme-performance/`. These are lab measurements; no field INP
or production performance guarantee is made.

| Route | Mobile median / 3 trials | Mobile LCP median | Desktop | Desktop LCP | CLS |
| --- | ---: | ---: | ---: | ---: | ---: |
| Homepage | **94** (range 92–100) | **3.08 s** | **100** | 0.55 s | 0 |
| Product listing | **90** | **3.63 s** | **100** | 0.69 s | 0 |
| Product details | **98** (range 98–99) | **2.43 s** | **100** | 0.51 s | 0 |

Mobile homepage/listing **do not meet** the requested 95 score / 2.5-second LCP
targets. Product details and desktop meet those lab targets. Median mobile TBT
was 9 ms, 12.5 ms and 4 ms respectively; this is not a field INP measurement.
Lighthouse accessibility was 100 in every included trial.

Actual LCP elements were the winter banner on the homepage and the first real
product image on the listing. Early discovery, eager loading and high priority
checks passed. Representative unthrottled trace TTFB was about 107 ms (home) and
99 ms (listing), with roughly 12–13 ms resource discovery delay and 46–51 ms
element render delay. These trace timings differ from Lighthouse's simulated
slow-mobile values and must not be added to claim a 0.2-second simulated LCP.
The real listing's selected cap image transferred about **108 kB**; Lighthouse
also flagged compression/responsive-size savings on several real photos. This is
an identified follow-up for the existing image derivative pipeline, not permission
to replace or degrade original product photography. Further image delivery and
framework boot profiling is needed before claiming mobile targets are achieved.

Two initial audits affected by HTTP 429 were excluded and retained separately.
The runner was paced with 30-second gaps and kept valid slower samples. Production
rate limits were neither increased nor disabled. A later deferred-menu pointer
handling fix only distinguishes mouse hover from touch taps; its separate
touchscreen regressions and final homepage smoke measurement are recorded with
the final verification evidence.

The final-build single mobile homepage smoke audit measured **98**, **2.40 s LCP**,
**CLS 0**, **9.5 ms TBT** and accessibility **100**:
[final-home-smoke.json](final-home-smoke.json). This is an additional sample after
the menu hydration corrections, not a replacement for the earlier medians or a
claim that every mobile run meets the targets. The final collection-description
disclosure changes only collection detail presentation; shared initial bundle
size stayed at 335.93 kB.

The storefront initial bundle is slightly smaller than the immediately preceding
336.52 kB banner build. Its **300 kB warning remains** (335.93 kB). The admin's
pre-existing 300 kB warning also remains. Budget thresholds were not raised.
No UI/animation library, external font, tracking widget or competitor dependency
was introduced. Existing route splitting, responsive WebP images, native lazy
loading, hero preload, CSP, SSR and hydration remain enabled.

No directly comparable pre-redesign Lighthouse baseline was captured in this run;
earlier phase measurements used different content/fixtures and should not be
presented as a controlled before/after performance experiment.

Remaining business/design needs: approved contact details/social links and policy
content; real stock and missing shipping/SKU information; optional category artwork
and a portrait campaign image. Best-seller rankings and unconfigured promotions
remain absent until backed by real order data and published CMS content. No
shipping offers, reviews, delivery guarantees or inventory quantities were invented.
The original Active TEST ONLY product remains in the general listing (59 products
including the 58 imports); owner review is still needed. Existing category
assignments were preserved, so legacy categories without appropriate product
assignments or photography may show text panels or honest empty selections.
