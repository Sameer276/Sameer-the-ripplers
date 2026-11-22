# Shopify customer-service content migration

**Publication update:** the owner subsequently explicitly approved publishing all four copied pages as-is. About, Shipping, Returns and Privacy are now public locally and through the existing temporary ngrok tunnel. Only the migration's draft marker was removed; source wording, including its original placeholders, was preserved. [Publication verification](publication-verification.json) confirms exact API and rendered text matches, published footer entries, protected admin APIs and disabled checkout. The report below records the original draft-only migration stage.

Source: https://theripplers.store/  
Local admin: https://localhost:7080/admin/content/pages  
Local storefront: https://localhost:7080/

**Four complete source pages are now saved in the existing CMS as unpublished drafts.** Three existing drafts were updated; one About page was created. No legal policy was published. The footer will continue to identify unapproved pages as awaiting approval until the owner reviews and publishes their exact content.

## Source inspection and page-by-page outcome

The current public footer, its linked pages, the Shopify policy URL and the page sitemap were inspected. Direct public HTML retrieval was used when unrelated Shopify browser scripts delayed full page loading. No authentication or protection was bypassed.

| Old page | HTTP / actual content | New destination and result |
| --- | --- | --- |
| [Privacy Policy](https://theripplers.store/pages/private-policy) | 200; custom privacy text, including unresolved `Last Updated: [add date]`; ends after cookies/personalized offers | Updated existing `/pages/privacy-policy` draft with the full source body |
| [Shipping Detail](https://theripplers.store/pages/shipping-details) | 200; shipping charges, delivery times, processing and damaged/missing-item terms | Updated existing `/pages/shipping-policy` draft with the full source body |
| [Return and Exchange Policy](https://theripplers.store/pages/return-and-exchange-policy) | 200; full eligibility, time limit, exclusions, exchange/refund process, fees, cancellation clauses and contact section | Updated existing `/pages/returns-exchanges` draft with the full source body |
| [About Us](https://theripplers.store/pages/about-us) | 200; brand description, offerings, differentiators, promise and leftover drafting text | Created one missing `/pages/about-us` draft; no duplicate existing page was found |
| [Contact](https://theripplers.store/pages/contact) | 200; a contact form containing Name, Email, Phone and Comment fields, with no informational body or published support hours/address | Existing `/pages/contact` draft retained. No contact details or fake form submission behavior invented |
| [Shopify Privacy policy](https://theripplers.store/policies/privacy-policy) | 200; a separate, much longer policy dated October 30, 2026, with Shopify-specific terms | Full alternative preserved in [policies-privacy-policy.md](policies-privacy-policy.md) and the source manifest. Not merged into the custom privacy draft or duplicated as a second CMS privacy page |
| [Terms of Service](https://theripplers.store/policies/terms-of-service) | 404; not listed in the inspected footer or pages sitemap | Existing `/pages/terms-and-conditions` draft retained; no terms invented |
| [Cash on Delivery policy candidate](https://theripplers.store/pages/cash-on-delivery) | 404; no standalone source link found in footer/sitemap | Existing `/pages/cash-on-delivery` draft retained |
| [Cancellation policy candidate](https://theripplers.store/pages/cancellation-policy) | 404; no standalone source page found. Cancellation clauses do exist within the returns page and were preserved there | Existing `/pages/cancellation-policy` draft retained; no separately composed policy |
| [FAQ candidate](https://theripplers.store/pages/faq) | 404; no standalone source link found | Existing `/pages/faq` draft retained |
| [Track Your Order candidate](https://theripplers.store/pages/track-your-order) | 404; no source tracking page linked | Existing new-platform `/track` functionality retained; order privacy/token requirements unchanged |
| [Shopify shipping policy](https://theripplers.store/policies/shipping-policy) | 404 | Custom Shipping Detail page above is the actual available source |
| [Shopify refund policy](https://theripplers.store/policies/refund-policy) | 404 | Custom Return and Exchange Policy above is the actual available source |
| [Shopify contact-information policy](https://theripplers.store/policies/contact-information) | 404 | No replacement contact details inferred |
| [AI Lookup](https://theripplers.store/pages/find-your-colours) | 200; shopping/color tool linked in Quick Links, not a service/legal policy | Inspected and recorded; tool not migrated because it is unrelated functionality |

The sitemap also lists a mens-twinsets merchandising page, which is not customer-service content. A 404 above refers to the exact inspected URL; absence from footer/sitemap is not a claim about every possible unlisted Shopify URL.

## Source preservation

- [discovery.json](discovery.json) records original/resolved URLs, status codes, complete extracted bodies, visible source text, source-text comparison results, hashes, footer links and sitemap pages.
- The four imported pages passed normalized visible-text comparison after accounting for HTML line breaks. All wording, numbers, exclusions, placeholders and source contact details were retained. Headings/lists were converted to a safe readable text format; no conditions were rewritten.
- CMS drafts contain `DRAFT — NOT APPROVED FOR PUBLICATION` before the complete source body. The existing publishing guard rejects this marker until an authorized administrator reviews and removes it and explicitly confirms approval.
- [persistence-verification.json](persistence-verification.json) confirms the four database bodies still match the full expected UTF-8 text after application restart, have distinct existing/canonical slugs and remain unpublished.
- A second apply run returned `unchanged` for every imported page. Existing owner edits are protected on future runs. Unrelated CMS records matched their pre-import fingerprint.
- The backup `.local/backups/customer-service-before-import.dump` was created before writes; its PostgreSQL archive listing was verified. No database schema migration was necessary.

## Decisions required before publication

1. **Shipping conflict:** the old page specifies flat PKR 200, free shipping above PKR 3,000, 3–5 working days for most cities, 5–7 for remote areas, processing within 24–48 hours and damaged/missing-item contact within 24 hours. These were copied only as source text. They conflict with or require reconciliation against the new zone-based shipping model and provisional courier setup. The old homepage announcement also uses Rs. 2,990 rather than the policy's Rs. 3,000 threshold. No shipping rates, free-shipping rule, delivery guarantee or checkout setting was changed.
2. **Returns:** the original includes a seven-day request window, eligibility restrictions, exchange-only discounted items, a Rs. 200 exchange delivery fee and merchant-paid shipping for merchant errors. It still contains `[your WhatsApp / email]` and `Bank transfer / JazzCash / Easypaisa (choose one to include)`. Review these exact source conditions before approving them.
3. **Privacy:** choose/reconcile the short custom policy and the separate Shopify-generated policy. The custom page has a missing date and limited scope; the other contains Shopify, advertising, payment and international-processing statements that must be checked against the new platform. Neither was represented as an approved new-platform policy.
4. **About:** the original ends with `If you want, I can also create:` and a list of proposed brand materials. This leftover drafting copy was preserved for review rather than silently removed. Review the source's men-only brand wording against the intended catalog as well.
5. **Contact:** confirm the email and WhatsApp information published in the old returns/privacy text is still monitored and approved, and supply any desired public address/business hours. Global business settings were not filled automatically from those sources.
6. **Missing pages:** provide approved standalone Terms, COD, cancellation and FAQ text. Tracking continues to use the new platform's existing private tracking flow; no Shopify order/customer information was copied.

## Footer and CMS behavior

- Privacy Policy and Terms and Conditions were already linked in the footer's bottom row. They are now also present in the Customer service column, with the same approval indicators as other policy links.
- Public policy/about/contact links use Angular `RouterLink`, avoiding unnecessary full-document reloads. The secure tracking entry is retained.
- The black footer, existing typography, layouts, support settings and social links are unchanged. Existing links go to the established canonical slugs, not duplicate Shopify-style paths.
- The CMS remains the source of truth. A small shared text renderer displays headings, paragraphs, lists and safe links in both the admin's private saved-draft preview and the public page after approved publication. Raw HTML/scripts remain escaped text; executable link schemes are not rendered as links.
- No additional customer contact form, notification provider, policy commitment, product feature or public draft-preview endpoint was introduced.

## Review and publish manually

1. Sign in at **https://localhost:7080/admin/content/pages**.
2. Open Privacy Policy, Shipping and Delivery Policy, Returns and Exchanges Policy or About The Ripplers. Existing titles are retained where the page already existed.
3. Select **Preview saved draft**. Read the full source conditions and the issues above. **View modification history** includes the migration save as an offline setup action.
4. Make the business/legal decisions, edit the text, remove unresolved placeholders and the draft approval marker, and save.
5. Only when the exact saved text is approved, check the owner-approval checkbox and select **Publish approved content**. This migration did not check or invoke that action.
6. Verify `/pages/{slug}` and its footer approval indicator after publication. No redeployment is needed for CMS content changes.

## Reusable migration commands (VS Code PowerShell, repository root)

```powershell
# Refresh the public source snapshots and source-text verification report only.
& .tools/node/node-v24.22.2-win-x64/node.exe scripts/prepare-customer-service-migration.mjs

# Load existing private development configuration without printing it.
. ./scripts/load-api-environment.ps1

# Preview proposed draft changes; this performs no writes.
& .tools/node/node-v24.22.2-win-x64/node.exe scripts/import-customer-service-content.mjs

# Apply only after reviewing the source report and backing up the target database.
& .tools/node/node-v24.22.2-win-x64/node.exe scripts/import-customer-service-content.mjs --apply
```

The offline command requires Development and the local `ripplers` database, validates every mapped source before writing, verifies UTF-8 hashes, uses existing draft validation/version checks and refuses to overwrite archived pages or owner-modified drafts. It exposes no new HTTP import or publishing endpoint. Restore the pre-import backup only as an intentional database recovery operation, since a full restore would also revert subsequent unrelated work; prefer normal CMS draft editing for content corrections.

## Verification results

- Release API/test-host builds: passed, zero warnings/errors.
- Complete backend PostgreSQL suite: **191 passed, zero failed/skipped**. Includes draft-only migration, integrity rejection before writes, idempotency, persistence, owner-edit/publication preservation and existing CMS security/approval tests.
- Admin desktop/mobile browser tests: **4 passed**, covering imported wording previews, draft persistence, approval controls, history and existing business configuration behavior in isolated data.
- Complete storefront desktop/mobile browser suite: **144 passed, 4 existing large-catalog-only skips**. Includes safe text rendering, literal HTML/script handling, blocked executable links, non-reloading footer navigation, unpublished states, responsive layout and WCAG A/AA checks.
- Both Angular production builds passed. Existing 300kB budget warnings remain: storefront 345.93kB, admin 304.31kB. No Lighthouse score is claimed.
- Live local checks at 1440/768/375px: black footer preserved, no page errors or horizontal overflow, no full-page reload for policy navigation, all four migrated public API pages remain 404 until approved, anonymous admin content API returns 401.

Screenshots: [Live desktop footer](screenshots/live-footer-1440.png), [live mobile footer](screenshots/live-footer-375.png), [private admin preview desktop](screenshots/private-preview-desktop.png), [private admin preview mobile](screenshots/private-preview-mobile.png), [formatted synthetic page](screenshots/formatted-page-desktop.png). Public formatting screenshots use isolated synthetic approved text, not publication of the real migrated policies.

No deployment, credential changes, customer/order migration, checkout activation or provisional shipping-rate activation was performed.
