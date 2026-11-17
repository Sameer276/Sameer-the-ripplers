# Homepage newsletter and footer polish

Verified locally on 17 November 2026. Preview: https://localhost:7080/.

## Follow-up color correction

At the owner's request, the main footer now uses its previous `#111` background with light text, muted gray links and dark separators. The light gray newsletter and refined layout remain. Storefront production build and both targeted desktop/mobile browser tests passed; the existing initial bundle warning remains. Updated captures are in [dark/](dark/). The white-footer screenshots below document the preceding iteration.

## Implemented

- Removed the homepage store-information strip and its markup, borders, spacing and responsive styles.
- Pakistan/PKR and COD remain available in the footer; contact, shipping and COD policy links remain accessible. No business information was invented.
- Newsletter sits directly above the footer on `#F7F7F7`, with balanced responsive padding, editorial typography and the requested “Stay in the loop.” heading.
- Extracted the existing subscription flow into a shared `NewsletterSignup` component, used on the homepage and newsletter preferences page. Its email input and black Subscribe button appear only with owner activation, published privacy information and HTTPS.
- Preserved explicit opt-in, CSRF-protected same-origin API requests, email confirmation, confirmation/unsubscribe token actions, and failure feedback. Added email/form validity guards, duplicate-submit protection and busy feedback. No optimistic success or fake subscription is created.
- Inactive signup shows a preferences link and explains that no address is collected. The real development store remains inactive; no settings or publication states were changed.
- White main footer, subtle separator, organized shop/customer-service/contact columns, responsive mobile disclosure controls, keyboard focus styles and muted policy approval indicators. Configured contact and social details still use the existing support component.

## Screenshots

| View | Before | After |
| --- | --- | --- |
| Desktop newsletter and footer transition | [Before](before/newsletter-1440.png) | [After](after/newsletter-1440.png) |
| Tablet newsletter and footer transition | [Before](before/newsletter-768.png) | [After](after/newsletter-768.png) |
| Mobile newsletter and footer transition | [Before](before/newsletter-390.png) | [After](after/newsletter-390.png) |
| Desktop footer | [Before](before/footer-1440.png) | [After](after/footer-1440.png) |
| Mobile footer | [Before](before/footer-390.png) | [After](after/footer-390.png) |

Enabled form, captured only in the disposable test environment: [Desktop](fixture/newsletter-enabled-desktop.png), [Mobile](fixture/newsletter-enabled-mobile.png). These use test-only addresses and approved fixture content, not real business data. Footer detail crops temporarily hide sticky navigation only during screenshot capture to prevent overlap artifacts; viewport screenshots retain normal navigation.

## Verification

- Storefront Angular production build passed. Initial bundle **336.13 kB**, estimated transfer **96.36 kB**; existing 300 kB budget warning remains. No performance score is claimed.
- Catalog browser suite: **90 passed, 4 existing skipped**. New checks cover removed strip, backgrounds, footer destinations, disclosure controls, preferences navigation and overflow at 1920, 1440, 1024, 768 and 390px.
- Foundation browser suite: **26 passed**, including SSR, policy navigation without JavaScript, secure newsletter entry and CSP protections.
- Engagement browser suite: **6 passed**, including the new real-API newsletter workflow on desktop and mobile. The test enables only disposable fixture CMS records, submits an `example.invalid` address with consent and CSRF, verifies HTTP 202 and feedback, checks validation and service-error recovery, then disables fixture signup. The runner cleans up the isolated PostgreSQL database and owned objects. Notifications use the Local adapter.
- After adding enabled-form screenshot capture, the two newsletter cases were rerun: **2 passed**. These are repeat executions, not two additional unique cases.
- Existing PostgreSQL newsletter integration test: **1 passed**, covering consent, published privacy, double opt-in and suppression after unsubscribe. An initial rebuild attempt encountered the running development API's locked binary; the unchanged compiled test passed with `--no-build` without interrupting the API.
- Initial new browser fixture CMS requests used string enums and were rejected by the strict API parser. Corrected the test payload to the existing numeric enum contract; the full engagement rerun passed. No production validation was changed.
- Actual local page checks at 1440, 768 and 390px: no horizontal overflow, console errors or Angular hydration errors; no store-information strip. Axe WCAG 2 A/AA and 2.1 AA checks passed. See [checks.json](after/checks.json). Automated accessibility checks do not replace manual assistive-technology review.

## Changed files

- `apps/storefront/src/app/home/home.html`, `home.scss`, `home.ts`: strip removal and newsletter integration/layout.
- `apps/storefront/src/app/customer/newsletter-signup.ts`: reusable consent-aware signup component.
- `apps/storefront/src/app/customer/newsletter.ts`: reuse the signup component; preserve token actions.
- `apps/storefront/src/app/ui/footer.ts`, `footer.scss`: remove redundant newsletter content and refine the main footer.
- `tests/catalog-browser/footer-polish.spec.ts`, `tests/engagement-browser/newsletter-footer.spec.ts`: layout, navigation and subscription regressions.
- `tests/e2e/storefront.spec.ts`: follow the preferences link using its correct semantic role.

## Remaining business setup

Approved privacy content, owner newsletter activation and production email delivery configuration remain prerequisites to real signup/delivery. Missing support contacts/social links remain unconfigured. Unapproved policies retain their approval labels and awaiting-publication pages.

Existing application records, credentials, products, inventory, checkout and shipping configuration were preserved. No deployment was performed. Unrelated existing changes were retained.
