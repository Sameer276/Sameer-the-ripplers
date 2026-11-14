# Phase 12 — business configuration, policies and branding

Completed **12 November 2026, Asia/Karachi**. The application remains a local
preview. No deployment, live checkout, provisional courier-rate activation,
credential change, real order creation or modification of existing products,
inventory, orders or customer information occurred.

## Completed features

- Prepared eight editable **unpublished** CMS Page drafts: Shipping and Delivery,
  Returns and Exchanges, Privacy, Terms and Conditions, Cash on Delivery,
  Cancellation, Contact Us and FAQ. Each body is clearly labeled unapproved and
  contains specific owner/legal decision placeholders, without invented deadlines,
  addresses, phone numbers, refund commitments or delivery guarantees.
- Added idempotent administrator preparation and an offline preparation script.
  Existing documents and publication states are retained. The actual database
  originally had no CMS documents; it now has eight private Page drafts and one
  private main Site draft. No business contact details or real logo were supplied.
- Extended the **existing Site CMS JSON** with contact email, Pakistan support
  phone, WhatsApp, public business address, hours, official social profiles and
  logo/favicon selection. Homepage SEO reuses existing Site SEO fields. No duplicate
  settings store, new entity or migration was needed. The confirmed brand and
  Lahore origin remain fixed to avoid conflicting identity/shipping settings.
- Added **Business and branding** to desktop/mobile administration. It preserves
  other Site fields and uses existing concurrency, HTTPS, CSRF and image upload
  protections. Only Admin may change or publish business settings; ContentEditor
  access to ordinary CMS pages and banners remains available.
- Added saved-draft inline preview, explicit **Unpublish** retaining the draft,
  and paginated modification history from existing audit events. Draft saves do
  not replace published snapshots. History records actions/times/staff identifiers;
  it does not offer historical body restoration or text diffs.
- Added publication rejection for unresolved draft approval markers, even when
  the existing approval checkbox is selected. Blank policy bodies and image/alt
  requirements remain enforced. All policy publication still requires exact-content
  owner approval; the software does not supply legal approval.
- Connected **published-only** logos/favicon to storefront/admin and business
  support details to the footer/contact experience. Draft/unselected images remain
  private. Contact/FAQ mobile links, pending footer labels and six checkout policy
  disclosures make missing information explicit. Unpublished pages expose no
  draft text, return HTTP 404 and carry `noindex,follow`.
- Preserved The Ripplers, Pakistan/PKR/COD branding in account, cart, checkout,
  confirmation and existing notification templates. Corrected duplicate brand
  suffixes in SEO titles when a CMS title already ends with ` | The Ripplers`.
  Existing notification transports remain Disabled/Local; no real email/SMS was sent.
- Created the [asset/content replacement worksheet](branding-content-checklist.md),
  [business operator guide](phase-12-business-configuration.md), and updated the
  earlier [business launch checklist](business-launch-checklist.md).

## Local URLs and workflow

| Purpose | URL |
| --- | --- |
| Existing admin sign-in | https://localhost:7080/admin/login |
| Business and branding | https://localhost:7080/admin/settings/business |
| Policy/contact/FAQ management | https://localhost:7080/admin/content/pages |
| Navigation/footer/site settings | https://localhost:7080/admin/content/site |
| Hero/promotional banners | https://localhost:7080/admin/content/banners |
| Storefront | https://localhost:7080/ |
| Direct SSR preview | http://localhost:4200/ |

Open CMS pages and select **Edit** beside a prepared title. Replace approval
placeholders with reviewed copy, save, preview and inspect history, then publish
only after the owner has approved that exact saved draft. Business settings and
policy pages publish independently. Publishing the Site publishes its entire
saved navigation/footer/business snapshot; inspect all of it first. Neither
publishes checkout or courier approval. The operator guide describes each field,
upload limits, URL key and required owner input.

## Database and safety verification

Development database: **`ripplers`**. All ten existing migrations remain applied;
EF reports no pending model changes. Business settings use existing JSON columns
and CMS assets/audit tables, with no unnecessary schema change. Repeating
`scripts/prepare-business-drafts.ps1` returned `created: []`.

Before/after existing-record counts match: users **1**, customers **0**, orders
**0**, products **1**, variants **3**, stock on hand/reserved/movements **0/0/0**.
Eight Page drafts and the Site draft are unpublished; all eight policy bodies
retain approval markers. No rates are approved or enabled, no zones/couriers/cities
are enabled, and checkout remains false in the database and activation configuration.
The existing TEST product was not edited, deleted or archived by this phase.

All synthetic published contacts, test artwork, policies and orders used for tests
were confined to guarded disposable PostgreSQL fixtures and owned Garage objects.
Those fixtures cleaned up successfully; zero guarded test databases remained.

## Builds and tests

| Verification | Final result |
| --- | --- |
| Release backend solution build | Passed; 0 warnings, 0 errors |
| Complete backend suite | **159 passed, 0 failed, 0 skipped**; real PostgreSQL, Redis/Garage where required |
| New CMS/business PostgreSQL cases | 5 passed within the full suite |
| Foundation browser suite | 22 passed, desktop/mobile |
| Catalog browser suite | 30 passed, desktop/mobile |
| Admin browser suite | 8 passed, desktop/mobile; products/uploads, inventory, shipping and new CMS/business flow |
| Shopping browser suite | 4 passed; real fixture cart/quote/reservation/COD/idempotency flow |
| Order browser suite | 4 passed; fulfillment, cancellation/returns, stock and COD reconciliation |
| Engagement browser suite | 4 passed; accounts, coupons, CMS, local notifications and session isolation |
| Full visual browser suite | 4 passed at 1440, 768, 390 and 320 pixels |
| **Distinct browser suite cases** | **76 passed; no remaining failures** |
| Actual local public browser review | Desktop/mobile passed with trusted TLS; all eight policy APIs 404, no leaked draft body, pending contact/FAQ and mobile FAQ navigation verified |

Catalog and full admin suites were rerun after the final SEO suffix correction;
both remained passing, including an explicit single-suffix policy title assertion.
Admin screenshots were also refreshed with the page scrolled to the top so fixed
navigation is correctly represented in the full-page capture.

New backend checks cover idempotent preparation and existing-document retention,
private drafts, approval-marker rejection, stale versions, publish/unpublish state,
modification events without raw bodies, business role restrictions, CSRF/no-store,
URL/contact validation, asset ownership and draft image privacy. Existing
authentication, inventory concurrency/reservations, shipping, orders, catalog,
customer account, cache and recovery tests remain passing.

The new business/policy editor browser checks include axe WCAG 2 A/AA and 2.1 AA
checks. The complete visual journey covered **140 page/state captures** with
**0 automated accessibility violations, 0 horizontal overflows, 0 broken images
and 0 unexpected console/page errors**. This is automated evidence, not a claim
of complete manual accessibility certification. Expected rejected publication
requests and unpublished HTTP 404 states are explicitly asserted.

| Production build | Initial raw | Estimated transfer | Result |
| --- | --- | --- | --- |
| Angular storefront + SSR | 336.52 kB | 96.47 kB | Passed |
| Angular admin | 305.56 kB | 85.85 kB | Passed |

Both retain the existing nonblocking 300 kB warning-budget notice. Budgets were
not raised. Business settings remain a lazy admin route (13.21 kB route chunk).
No new Lighthouse measurement or production performance claim is made.

Resolved during verification: nullable/UUID compile typing, cross-device fixture
state, and console accounting for a deliberately rejected HTTP 422 publication.
The standalone Node HTTP client did not inherit the browser's development TLS
trust; actual preview checks used verified browser fetches rather than disabling
TLS validation. No production limit or security control was weakened.

Evidence: [machine-readable checks](verification/phase-12-checks.json),
[actual public preview](verification/phase-12-public-preview.json),
`.local/phase12-backend-build.log`, `.local/phase12-backend-tests.log`,
`.local/phase12-production-builds.log`, `.local/phase12-final-test*.log`,
`.local/phase12-visual/checks-*.json`, and backend TRX
`tests/TheRipplers.Api.Tests/TestResults/LOQ_SAMEER_2026-11-12_02_13_40_net10.0.trx`.
Earlier Phase 10/11 evidence was preserved separately from new verification outputs.

## Screenshots

[All screenshots and provenance](visual-qa/phase-12/README.md):

- [Business settings desktop](visual-qa/phase-12/business-draft-desktop.png)
- [Business settings mobile](visual-qa/phase-12/business-draft-mobile.png)
- [Policy editor/history desktop](visual-qa/phase-12/policy-editor-desktop.png)
- [Policy editor/history mobile](visual-qa/phase-12/policy-editor-mobile.png)
- [Actual contact pending state](visual-qa/phase-12/contact-awaiting-desktop.png)
- [Actual mobile FAQ pending state](visual-qa/phase-12/faq-awaiting-mobile.png)

Admin screenshots show **TEST ONLY isolated fixture values**, not the owner's
business details or real logo. The actual development store has no published
business snapshot, legal policies or contact information.

## Remaining launch blockers and owner input

1. **Business/legal content:** provide final reviewed text for all eight drafts,
   legal/trading identity, monitored contact email, support/WhatsApp decisions,
   public address, hours/timezone and official profiles. No return/refund window,
   cancellation promise, delivery guarantee or address is inferred.
2. **Assets and copy:** provide licensed logo/favicon/campaign/product images,
   alt text, final homepage/footer/editorial copy and SEO. Original conceptual
   fabric imagery and preview language remain clearly labeled. Editorial and
   category/collection artwork still have the limitations recorded in the asset
   worksheet; no nonexistent upload control is claimed.
3. **Courier/operations:** approved merchant coverage/exclusions, actual weight/COD
   charges, delivery windows, verified weights, Lahore pickup/return arrangements,
   pending-confirmation hold and manual confirmation/return/reconciliation process.
   All provisional shipping configuration remains inactive.
4. **Notifications:** select and later integrate a production transactional provider,
   verified sender/reply-to and real delivery/recovery evidence. Production email/SMS
   transport is still absent; no credentials or provider activation were invented.
5. **Production operations:** hosting/domain/TLS, secret ownership, remote CI,
   backup/recovery and monitoring evidence, real launch catalog/stock, disposition
   of TEST merchandise, and explicit deployment/indexing/checkout approvals.

Operational limits retained: modification history is event-based rather than
full text-version restoration; one selected logo/favicon rather than theme variants;
existing CMS asset quota; plain-text policies and no automatic translation/legal
compliance system. The two bundle warnings remain. No test failure or pending
migration blocks Phase 12 review. Launch readiness still depends on the business
and operations decisions above. Work stops after Phase 12 for review.
