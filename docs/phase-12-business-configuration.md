# Business configuration and policy publishing

Phase 12, **12 November 2026 (Asia/Karachi)**. The store remains a local preview.
Checkout is disabled; shipping rates and couriers remain inactive. No credentials,
products, inventory, orders or customer records are changed by preparing CMS drafts.

## Where to configure the store

| Workspace | Local URL | Access |
| --- | --- | --- |
| Sign in | https://localhost:7080/admin/login | Existing staff account |
| Business and branding | https://localhost:7080/admin/settings/business | Administrator |
| Policy/contact/FAQ pages | https://localhost:7080/admin/content/pages | Administrator or ContentEditor |
| Navigation, footer and homepage featured groups | https://localhost:7080/admin/content/site | Existing CMS permissions; business-bearing publication requires Admin |
| Campaign banners | https://localhost:7080/admin/content/banners | Existing CMS permissions |
| Shipping | https://localhost:7080/admin/shipping | Administrator; separate from business settings |
| Notification status | https://localhost:7080/admin/notifications | Administrator; no production provider is enabled |
| Storefront | https://localhost:7080/ or http://localhost:4200/ | Public preview |

The existing CMS stores business fields in the main Site document's JSON.
There is no duplicate settings database or new migration. Existing site/navigation
fields are preserved when the business screen saves; optimistic concurrency
rejects competing edits instead of overwriting them.

The approved identity remains **The Ripplers**, dispatch city **Lahore**, market
**Pakistan only**, currency **PKR**, payment **Cash on Delivery only**. Brand and
dispatch fields show those fixed approved values. A future identity/origin change
needs a separate reviewed change so it cannot silently conflict with shipping.

## Entering business information

1. Open **Business and branding**. Supply verified contact email, Pakistan support
   phone/optional WhatsApp in `+92` format with ten national digits, the address
   you approve for public display, and business hours including timezone. Leave
   unknown fields blank. Distinguish public business details from private pickup
   and return instructions in the relevant approved policies.
2. Supply official social profiles as `Label | https://...` lines. Supported
   hosts are Instagram, Facebook, TikTok, YouTube, X, LinkedIn and Pinterest.
   Unrecognized/impersonating hosts, credentials, query strings, fragments and
   insecure URLs are rejected. No social URL is invented. Links open with
   `noopener noreferrer`; no third-party widget or tracking SDK is installed.
3. Enter an owner-approved homepage SEO title and description. Page/product SEO
   remains in each existing editor. Production canonical origin/DNS/indexing
   remain operator settings outside this phase; localhost is not a launch domain.
4. **Save business draft**. This changes private draft data only. Save outstanding
   edits before uploading images, then upload original/licensed logo/favicon
   files through **Upload business image**. Select each purpose, supply meaningful
   logo alt text, and save again. Unselected and draft-only images stay private.
5. Image rules reuse the established upload pipeline: JPEG, PNG or WebP, maximum
   8 MiB, minimum 64 × 64, maximum 8000 per side and 20 megapixels. Images are
   re-encoded to WebP; SVG/ICO and private originals are not publicly served.
   Use a square favicon source. A Site document supports up to ten uploaded images
   through the existing CMS quota; bulk asset lifecycle management is not new here.
6. Use **Preview saved draft** and **View modification history**. Preview is an
   authenticated inline review and is not a public preview URL. Image thumbnails
   show private uploads; publication still requires selecting their purpose and
   reviewing alt text, dimensions and contrast in both storefront and admin.
7. Review **Navigation and footer** because both editors address the same Site
   document. Publishing business settings publishes that complete saved document,
   including navigation/footer, featured groups and existing newsletter preference.
   Newsletter retains its approved-privacy prerequisite. Policies have independent
   publication states; checkout and courier approvals are completely separate.
8. Check the exact-content approval box and publish only after owner approval.
   **Unpublish site settings** removes the public snapshot and keeps the draft.
   The header/admin logo, favicon, support links and homepage metadata use only
   published settings. Blank/unpublished support information stays explicitly pending.

Business changes/publication/archival/unpublication require Admin, while existing
ContentEditor access to ordinary CMS pages/banners is preserved. All CMS requests
retain HTTPS, authorization and unsafe-request CSRF checks; private responses are
`no-store`. Edits require `If-Match`. Audit events contain action, timestamp and
staff identifier rather than raw contact data, passwords or tokens.

## Eight prepared drafts

All eight were created as **unpublished drafts**. Titles are usable editor labels;
body outlines are marked `DRAFT — NOT APPROVED FOR PUBLICATION` and
`[APPROVAL REQUIRED: ...]`. They contain confirmed identity facts and questions for
the owner, not invented legal rights, deadlines, refund promises or guarantees.
Publishing is rejected while those template markers remain, even if the approval
box is checked.

| Draft | URL key / future public URL | Owner information needed |
| --- | --- | --- |
| Shipping and Delivery Policy | `/pages/shipping-policy` | Verified coverage, exclusions, approved fees, handling/windows/day definitions, delays/tracking/failed delivery |
| Returns and Exchanges Policy | `/pages/returns-exchanges` | Eligibility/condition, process/deadlines, damaged/wrong goods, exchanges, inspection/refunds, delivery costs and return instructions |
| Privacy Policy | `/pages/privacy-policy` | Legal identity, data purposes/sharing, cookies/consent, retention/deletion/backups, contact/rights/complaints and legal review |
| Terms and Conditions | `/pages/terms-and-conditions` | Seller identity, order acceptance, price/tax treatment, corrections, obligations and approved legal terms |
| Cash on Delivery Policy | `/pages/cash-on-delivery` | Verification/payment/receipt procedure, approved fee, cash handling/refusal, parcel restrictions and support |
| Cancellation Policy | `/pages/cancellation-policy` | Request channel, accepted stages, treatment after dispatch, any charges and notification procedure |
| Contact Us | `/pages/contact` | Approved monitored contact channels, public address, hours and official profiles |
| Frequently Asked Questions | `/pages/faq` | Final answers consistent with shipping, COD, size, cancellation, returns and support policies |

Open **CMS pages**, select **Edit** beside a title, replace all approval placeholders
with owner/legal-reviewed plain text, add SEO fields, and **Save content draft**.
HTML is displayed as text. Review the saved preview and history, then explicitly
approve/publish that exact saved draft. Editing a published page changes its private
draft first; the old public snapshot remains until another approved publication.

**Unpublish content** removes the public snapshot and keeps the saved draft.
**Archive content** also hides it, using the pre-existing archive workflow. Changes
invalidate CMS cache revisions, public page listings and sitemap visibility.
Unpublished policy URLs return a useful HTTP 404 with `noindex,follow`; they expose
no draft body. Footer links/mobile contact/FAQ navigation and checkout disclosures
identify pending information rather than presenting unapproved policy text.

Modification history is a paginated view of existing audit events, including earlier
saves/uploads/publications and new unpublish events. It does **not** retain every
earlier text version or offer rollback/diff restoration; keep owner-reviewed legal
copies in your document control process.

## Safe preparation and repeatability

The **Prepare missing business policy drafts** button requires Admin. The existing
offline pattern is also available in VS Code PowerShell:

```powershell
Set-Location -LiteralPath 'C:\Projects\the-ripplers'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\prepare-business-drafts.ps1
```

It requires an existing Release backend build and the existing private development
configuration. It creates only missing Page/Site drafts under a CMS transaction
lock. It never replaces an existing document, publication state, account, customer,
order, product or shipping setting. It has already run; repeated execution is a
no-op once all nine records exist. No admin email/password is needed by this script.

## Before launch

Use the [asset/content checklist](branding-content-checklist.md) and the broader
[business launch checklist](business-launch-checklist.md). Required owner decisions
remain open: final reviewed policies, legal/public identity and working support,
real brand/campaign/product assets, courier terms and weights/windows, stock-hold
and COD processes, transactional email delivery, hosting/domain/security/recovery
readiness. No production email/SMS transport is added or activated in this phase.

See [Phase 12 results](phase-12-results.md) for test results, evidence and remaining
launch blockers. Publication, deployment and live checkout are separate approvals;
none is inferred from creating drafts.
