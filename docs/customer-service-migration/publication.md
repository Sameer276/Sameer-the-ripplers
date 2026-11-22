# Approved source publication

The owner explicitly approved publishing the four copied source pages exactly as-is. The following routes are now published:

- `/pages/about-us`
- `/pages/shipping-policy`
- `/pages/returns-exchanges`
- `/pages/privacy-policy`

Only the migration's `DRAFT — NOT APPROVED FOR PUBLICATION` prefix was removed. All underlying source wording, conditions, prices, dates/placeholders and contact text were preserved. No shipping settings or commerce rules were changed. Other CMS drafts remain private.

Publication uses the existing validation, version checks, revision-based cache invalidation and audit events. The local operator command requires Development, the exact local `ripplers` database, all four verified source snapshots and matching current drafts before any publication. It does not add a public endpoint or bypass the normal HTTP authentication/approval requirements. Offline audit events use a null actor, consistent with the existing setup history; no administrator identity or credentials were changed.

The explicit command is:

```powershell
. ./scripts/load-api-environment.ps1
& .tools/node/node-v24.22.2-win-x64/node.exe scripts/import-customer-service-content.mjs --publish-approved
```

Pre-publication backup: `.local/backups/service-before-publication.dump`, with verified PostgreSQL archive listing.

Verification:

- Release backend build passed, zero warnings/errors.
- Ten focused PostgreSQL migration/CMS business tests passed, including approval-required publication, exact source preservation, safe repeat publication and rejection of changed drafts before writes.
- Actual browser/API checks passed for all four pages at localhost and the public ngrok origin: HTTP 200, exact source bodies, exact rendered text, no page errors, publication in footer metadata and no pending labels on the four links.
- Anonymous admin API still returns 401; checkout remains disabled.

See [publication-verification.json](publication-verification.json) and [published footer screenshot](screenshots/published-footer-public.png). Previously captured draft-only verification artifacts describe the earlier migration stage and remain as historical evidence.

The footer now hides unavailable/unpublished page links in both the Customer service column and bottom legal row, and hides the Contact & Social column when no approved information exists. CMS drafts are retained and links appear automatically after publication. Verified at 1440px and 375px on localhost and ngrok: only About, Shipping, Returns, Privacy and tracking are shown, with no approval placeholders or overflow. Storefront production build and six targeted desktop/mobile browser tests passed. [Desktop](screenshots/available-footer-1440.png), [mobile](screenshots/available-footer-375.png).

## About Us and Contact footer column

At the owner's subsequent request, About Us and Contact are now grouped under **THE RIPPLERS**, matching the old footer's organization. About uses the existing published page; Contact was updated and published using only the contact section of the already-approved returns policy. The email and WhatsApp number are unchanged; the national Pakistan WhatsApp number is normalized to its international form for the `wa.me` link. No address, business hours or form submission behavior was invented. Unpublished business settings were not published, and the empty supplemental support block is omitted from the Contact page.

The source-contact operator command (`scripts/import-customer-service-content.mjs --publish-contact`, after loading the existing API environment) requires the source returns policy to already be published unchanged. It preserves owner-modified Contact drafts and is safely repeatable. Backup: `.local/backups/before-contact-publication.dump`.

Storefront production build passed; eleven focused backend/CMS tests and six desktop/mobile customer-service/footer browser tests passed. Real browser navigation of both links was checked at desktop and mobile sizes on localhost and ngrok. [Company footer desktop](screenshots/company-footer-1440.png), [mobile](screenshots/company-footer-375.png), [Contact page](screenshots/contact-page-1440.png).
