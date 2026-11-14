# Branding and customer-content replacement checklist

Audited **12 November 2026, Asia/Karachi**. This is a supply/approval worksheet;
unchecked entries are not approved. No competitor imagery, logo or trademark was
copied, and no real product photography or business contact data was invented.

| Item | Current state / location | Provide or approve | Where to replace / remaining work |
| --- | --- | --- | --- |
| Brand identity | The Ripplers text identity throughout storefront/admin, accounts, cart, checkout, confirmation and existing notification subjects | Official logo, usage rights, meaningful alt text; approve text-only identity if preferred | [Business and branding](https://localhost:7080/admin/settings/business): private upload, select logo, save/review/publish; header and admin use published asset |
| Favicon | Empty `data:,` fallback until a favicon is published | Square original/licensed PNG/WebP/JPEG, at least 64 × 64; verify clarity at small sizes | Business settings upload/select; processed WebP is linked in both storefront and admin |
| Header announcement | “A first look at The Ripplers”; factual Pakistan/PKR/COD context | Final announcement wording, or approve keeping the preview until launch | Preview wording remains in `apps/storefront/src/app/app.ts`; later approved copy change needed |
| Hero campaign | Original conceptual fabric study and explicit campaign placeholder text | Licensed final campaign photography, title/body/CTA/local destination, alt text and narrow/wide crops | [Banners](https://localhost:7080/admin/content/banners), Hero placement; upload and publish approved banner |
| Editorial block | Conceptual material study, “The collection is taking shape”, “Campaign content awaiting approval” | Final original editorial art/story or approved omission | Still in `apps/storefront/src/app/home/home.html`; CMS does not replace the complete editorial block |
| Supporting promotions | CMS supports ordered Promotion banners; no real campaign invented | Actual offer terms and licensed assets, or explicitly omit promotions | Banners; avoid unverifiable discount/sales claims |
| Category/collection visuals | Generated visual placeholders/empty states; real names/memberships use existing catalog | Approved imagery or deliberate text-only presentation | Existing taxonomy has no image uploader; image-card integration remains follow-up in `ui/cards.ts` |
| Product photography | Existing TEST garment remains unchanged; conceptual art is not product photography | Real SKU front/back/detail/color/fit images, rights and accurate alt text | [Products](https://localhost:7080/admin/products); phase-5 secure upload and variants; archive TEST merchandise only with separate approval |
| Contact/support | No approved email/phone/WhatsApp/address/hours/social profiles supplied; pending messages are intentional | Monitored business channels, public address decision, hours/timezone, verified official social profiles | Business settings; contact page is a separate unpublished draft. Confirm every link manually after approval |
| Footer copy/navigation | Editable Site CMS; fallback “A first look at our upcoming storefront” and missing-policy labels | Approved footer text, navigation/featured groups, disposition of About link and newsletter preference | [Navigation and footer](https://localhost:7080/admin/content/site). Contacts/social links now use published business settings |
| Eight policy/contact/FAQ bodies | Draft outlines with explicit approval tokens; none public | Final owner/legal-reviewed wording, review date and approver | [CMS pages](https://localhost:7080/admin/content/pages), saved preview/history, independent explicit approval; template markers block publishing |
| About/story | Footer still links About; no invented heritage or brand story | Original approved story, or remove the link in a future approved copy change | Existing CMS can create `about-us`; not one of the eight requested prepared policies |
| Homepage SEO | Editable Site SEO with existing preview fallback | Final title/description; verified production canonical host later | Business settings or Site CMS; per-page/product SEO remains in their editors |
| Search/social assets | Product media/metadata use actual catalog; no invented rating/review metadata | Correct share assets, naming and canonical domain; indexing approval | Existing SEO and deployment configuration. Robots/preview indexing gates are retained; no deployment/indexing activation here |
| Email/customer messaging | Existing account/recovery/newsletter/order templates consistently identify The Ripplers and PKR/COD where relevant | Verified sender/reply-to, approved message wording and actual transport/provider evidence | Notification adapters remain Disabled/Local only. [Delivery status](https://localhost:7080/admin/notifications) is not production provider setup |
| Currency/payment/delivery claims | PKR and COD only; Lahore origin; zone-based delivery subject to verified coverage | Confirm final operating wording and courier-approved eligibility/windows | Existing shipping settings and policy drafts; do not claim all Pakistan localities are serviceable |
| Best sellers/reviews | Delivered + COD-collected unit ranking now exists; empty states remain honest and returns/refunds are excluded. No review engine is added | Retain the empty state until real qualifying orders exist; never invent testimonials | Ranking uses PostgreSQL order data; homepage curation is separate and does not manufacture popularity |

Asset handover should include filename, intended slot, rights/approval reference,
alt text, crop/focal point, applicable SKU/color, final copy/CTA, approver and date.
Verify logo contrast in the light storefront and dark admin sidebar. Keep a copy
of approved originals outside the public bucket. The current CMS supports one
selected business logo and favicon, not a separate theme-specific logo manager.

Use real-browser previews at desktop/tablet/mobile/narrow sizes after replacing
assets. Confirm that conceptual material studies and TEST labels never imply real
garment photography or inventory. Empty product/collection states should remain
honest until actual catalog records and stock are separately approved.

Content supplied by the owner must not include passwords, tokens, private provider
keys or personal data unrelated to public business support. Drafts are private to
authorized CMS staff; published business fields are intentionally public.
