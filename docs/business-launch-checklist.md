# The Ripplers — business launch configuration checklist

> **Priority review — 15 November 2026:** use the
> [prioritized launch checklist](launch-priorities.md) for the current next decisions
> and the homepage performance disposition. The public snapshot below was recorded
> on 11 November; its empty geography and visible TEST-product observations are
> historical, not a fresh statement of today's application state. Later shipping,
> CMS and catalog work supersedes them. No settings are changed by this review.

Reviewed **11 November 2026, Asia/Karachi**. This is a business decision and
configuration checklist, not a new development phase or deployment instruction.
**Live checkout must remain disabled.** No application records, credentials,
shipping rates, policies, notification settings, domains or infrastructure were
changed during that original review. Only this document was created then;
the later authorized shipping setup is recorded in the update below.

> **Shipping update — 12 November 2026:** the separately authorized nationwide
> shipping setup now contains seven Pakistan regions, 34 disabled starter cities,
> three disabled zones and three disabled courier candidates. Provisional zone
> charges Rs. 200/250/350 are saved as inactive drafts, not courier quotations.
> Weight/COD tariffs, verified coverage and locality overrides now have admin
> controls. No coverage is verified and checkout remains disabled. See the
> [current shipping guide](nationwide-shipping.md) and
> [verification results](shipping-verification-results.md). The original
> read-only observations below describe the earlier business review.

> **Phase 12 update — 12 November 2026:** eight policy/contact/FAQ outlines and
> a main business-settings draft are prepared, all unpublished. Administrators
> now have secure contact, social, business-hours, logo/favicon and homepage SEO
> controls at [Business and branding](https://localhost:7080/admin/settings/business).
> CMS pages now offer saved-draft preview, explicit unpublication and paginated
> modification events. Approval placeholders prevent policy publication. See
> [the operator guide](phase-12-business-configuration.md) and
> [asset/content worksheet](branding-content-checklist.md). No legal text,
> contact detail, asset or launch capability is approved by these drafts.

> **Phase 13 catalog update — 13 November 2026:** configurable clothing
> name/value attributes, custom variant option controls, stable variant ordering,
> private original-image retention for new uploads, collection ordering and
> explicit homepage product curation now extend the existing catalog. Best sellers
> use delivered units with recorded COD collection; no qualifying orders are
> invented. Existing catalog/stock/business records are retained. See the
> [catalog audit](phase-13-catalog-audit.md) and
> [first real product workflow](phase-13-first-product.md).

## Start here: current position and how to use this checklist

Read-only requests to the running local public APIs on the review date confirmed:

| Area | Observed public state |
| --- | --- |
| Checkout | Disabled; pending-confirmation hold has no configured value |
| Delivery geography | No provinces or cities configured |
| Published catalog | One product, `test-only-oversized-t-shirt`; two categories, `pants` and `t-shirts`; no published collections |
| Published business content | No published pages, banners or site-settings record; privacy policy not published |

Private drafts, shipping-zone records, staff permissions and provider accounts
were not inspected through an authenticated owner session. Public absence does
not prove that an unpublished draft is absent. Review those records yourself in
the relevant admin screens. Source configuration keeps notifications disabled;
the application currently registers only Disabled and Local test adapters.

All admin links below are for your existing local environment. Sign in at
[Admin login](https://localhost:7080/admin/login) with your existing account.
Production URLs are not configured. These links require the local services and
trusted development certificate; this review did not start or deploy services.

Work through steps 1–7 in order. Record non-secret business decisions first.
After you approve them, enter supported values through the listed admin screens
in a separately authorized setup session. An unchecked item is not approved.

**Labels:** **BLOCKER** prevents the corresponding live capability from launching.
**CONDITIONAL** blocks only a feature you choose to offer. **OPTIONAL** can stay
disabled or be explicitly omitted from the launch scope. **TECHNICAL FOLLOW-UP**
cannot be completed by filling an existing admin form; it requires a separately
authorized integration or change. Nothing in this checklist authorizes that work.

### Launch blocker register

| ID | Decision or missing evidence | Who must supply/approve it |
| --- | --- | --- |
| B1 | Real launch catalog, licensed images, variant prices and verified physical stock; disposition of the visible TEST product | Owner + catalog/inventory operator |
| B2 | Courier coverage, approved shipping/COD charges, delivery windows and fulfillment procedures | Owner + fulfillment operator + chosen courier |
| B3 | Approved policies, legal business identity and working contact/support details | Owner, with chosen Pakistan legal/tax adviser where appropriate |
| B4 | Working production transactional email/recovery integration and delivery evidence | Owner selects provider; technical operator implements/verifies it later |
| B5 | Approved brand assets/copy and disposition of hardcoded preview content | Owner + designer; technical operator for items without admin controls |
| B6 | Hosting/domain/TLS/private networking, storage durability, secret ownership and measured capacity | Owner + infrastructure operator |
| B7 | Staff access, backups and complete recovery, monitoring/alert delivery, remote CI and staging evidence | Owner + security/operations/release operator |
| B8 | Separate future approval for public deployment and, later, live checkout | Owner only; not granted by this checklist |

Marketing and SMS are not automatically mandatory for launch. If included, they
have their own consent, provider and integration prerequisites below. Customer
account recovery must not be presented as working production email delivery
before B4 is resolved.

## 1. Prepare the real product catalog — B1

**Implemented:** PostgreSQL-backed products, categories/subcategories,
collections, Draft/Active/Archived visibility, variant combinations and PKR
prices, secure image upload/re-encoding, galleries, search/filtering, SEO fields,
variant stock, adjustments and reservation history. Draft and archived products
are excluded from public shopping. Costs are private administrative data.

**Missing/unapproved:** an approved launch assortment and stock counts. The
visible TEST garment is not evidence of approved merchandise. No published
collections were returned. Only you can determine whether existing categories
and any unpublished drafts belong in the launch catalog.

**Admin:** [Products](https://localhost:7080/admin/products),
[Add product](https://localhost:7080/admin/products/new),
[Categories](https://localhost:7080/admin/categories),
[Collections](https://localhost:7080/admin/collections),
[Inventory](https://localhost:7080/admin/inventory),
[Reservations](https://localhost:7080/admin/inventory/reservations).

### Product information to provide for every garment

- [ ] **P1.1** Approve the launch category/subcategory hierarchy and collection
  names, descriptions, membership and featured selections.
- [ ] **P1.2** Supply product title, final unique URL slug, factual description,
  fabric/composition, fit, care instructions, relevant product type/vendor/tags
  and approved size guide. State measurement units, measurements and tolerances
  only where you have verified them. The product editor now has configurable
  Clothing attributes for fabric/care/fit/material/measurements or your own labels;
  searchable marketing details should also appear in the description. Size-guide
  content remains text-based.
- [ ] **P1.3** Supply each actual size/color combination, unique SKU, optional
  barcode, selling price in PKR, legitimate compare-at price if applicable,
  optional private cost, tax-treatment decision, weight and packed dimensions.
  Supply origin/HS code where relevant. Do not create nonexistent combinations.
- [ ] **P1.4** Supply the real stock-location names and counted stock for every
  variant/location, plus low-stock thresholds and the person responsible for
  adjustments. New variant combinations start without stock/SKUs. Reservation
  quantities are protected; verify balances instead of copying aggregate totals.
- [ ] **P1.5** Approve stock-adjustment reasons, damaged/unsellable stock handling,
  stock-count frequency and reorder ownership. Backorders/overselling are not
  supported merely by selecting the stored continue-selling preference.
- [ ] **P1.6** Supply product SEO title and description. Current limits are title
  200 characters, slug 200, SEO title 70 and SEO description 320. Choose stable
  slugs: automatic redirects from changed product slugs are not implemented.

### Images to prepare and the existing workflow

- [ ] **P1.7** Provide original/licensed images of the actual garment: main/front,
  back, fabric/detail, relevant side/fit views and each materially different
  color. Confirm image/model usage rights. State which image represents each
  variant and provide meaningful alt text; do not use conceptual fabric studies
  as if they photographed a sale item.
- [ ] **P1.8** Prepare JPEG, PNG or WebP files, **up to 8 MiB each**, with up to
  **20 images per product**. Server validation also requires at least 64 × 64,
  at most 8000 pixels per side and at most 20 megapixels. Aim for a consistent
  3:4 product crop and sufficient detail for zoom; roughly 1536–2560 pixels on
  the source's longer useful dimension is a preparation suggestion, not a new
  upload requirement. Check the crop yourself. The server creates WebP sizes;
  you do not have to upload every responsive derivative.
- [ ] **P1.9** When setup is later authorized: create/inspect a **Draft**, save it,
  upload images, enter alt text/order/primary image, generate sizes/colors, fill
  individual prices/SKUs/stock and save. Review before publishing. Publishing
  makes a product publicly visible even while checkout remains disabled.
- [ ] **P1.10** Approve whether the existing TEST product should be archived and
  how real records will be introduced into a clean production database. Nothing
  was archived or migrated in this review. Preserve movement/order history;
  archive history-bearing records instead of deleting them to tidy the list.

**Completion evidence:** owner-approved product worksheet, matched image files,
verified stock count and draft preview for every launch item; later authorized
publication checks on `/products/<slug>` confirm PKR prices, images, sizes,
colors and availability. **BLOCKER B1:** no saleable assortment or reliable stock.
Missing optional compare-at prices, costs, barcodes or featured collections need
not block launch when they are intentionally omitted.

## 2. Approve Pakistan delivery and COD operations — B2

**Implemented:** seven Pakistan regions and a maintainable starter city/locality
directory, city-to-zone assignment with courier/locality zone overrides,
enable/disable controls, courier-specific verified coverage and approved tariff
controls, weight slabs, fixed/percentage COD charges, optional free shipping,
delivery windows, server-side quotes and reservation policy. Three inactive
provisional zones/rates and disabled Leopards/PostEx/TCS candidates are prepared
for Lahore dispatch, PKR and COD. There is no pre-approved Pakistan-wide coverage
list. See [the shipping guide](nationwide-shipping.md) for current saved state.

**Missing:** no cities, zones, couriers or rates are enabled; no locality coverage
is verified. Packaging/weight/COD terms, delivery windows and the
pending-confirmation window still need approval. Supported localities, actual
courier terms and delivery promises must come from your courier and operating
team. Provisional Rs. 200/250/350 charges remain inactive. Live activation is
separately locked.

**Admin:** [Shipping settings](https://localhost:7080/admin/shipping),
[Orders](https://localhost:7080/admin/orders),
[COD management](https://localhost:7080/admin/cod).

- [ ] **P2.1** Name the courier(s), dispatch/return address and pickup arrangement.
  Provide their confirmed coverage by **province/region → exact city**. Decide
  which of Punjab, Sindh, Khyber Pakhtunkhwa, Balochistan, Islamabad Capital
  Territory and any other regions you intend to serve; a name here is not an
  assertion of coverage. Supply locality/postcode exclusions and remote-area
  restrictions. Do not promise all-Pakistan service from an empty list.
- [ ] **P2.2** Supply the matrix below using your approved values. State the
  shipping charge and COD charge separately, even if an approved charge is zero.
  A blank threshold means no free-shipping rule; zero is an explicit rule, not
  a placeholder. Free-shipping eligibility uses the amount after discounts.
- [ ] **P2.3** Decide whether quoted delivery days are business or calendar days,
  what starts the clock, dispatch cutoff/handling time and holiday/remote-area
  exceptions. Supply minimum and maximum estimates per zone and matching policy
  wording. The form stores numeric days; explanatory wording belongs in the
  shipping policy. Do not treat these estimates as guaranteed delivery dates.
- [ ] **P2.4** Supply approved **courier-specific weight and COD terms** and
  locality/postcode coverage. Weight tiers and remote-zone overrides are now
  implemented, but volumetric pricing, separate tax/fuel surcharges, automatic
  booking/labels, courier webhooks and settlement imports are not. Approve a
  compatible manual process or record required technical follow-up; do not
  treat provisional customer charges as courier contract prices.
- [ ] **P2.5** Approve the pending-confirmation hold in minutes and who will
  confirm orders within it. Expired pending orders cancel and release reserved
  stock. Confirmation commits stock; later fulfillment/cancellation/return
  actions follow the existing order lifecycle. Quote validity and cart retention
  also need review; current editor defaults of 10 minutes and 30 days are
  implementation defaults, not approved business policy.
- [ ] **P2.6** Approve manual COD confirmation, dispatch, failed delivery, customer
  refusal, cancellation, inspected return/restocking, collection, refund and
  courier settlement procedures. Name the operator and reconciliation schedule.
  The COD ledger records staff-entered cash events; it is not an automatic bank
  or courier reconciliation service.
- [ ] **P2.7** In a later authorized setup, save the policy with checkout still
  **disabled**, enter geography, assign cities to approved zones and save rates
  and delivery windows. Review the readiness warnings; do not select live
  activation. Test eligible/ineligible destinations and totals in isolated data
  before any customer orders are accepted.

| Province/region | Exact cities | Zone | Shipping PKR | COD PKR | Free-shipping threshold or none | Min–max days and definition | Exclusions / courier approval |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Owner to provide | Owner to provide | Owner to provide | Owner to approve | Owner to approve | Owner to approve | Owner to approve | Owner to provide |

**Completion evidence:** signed-off coverage/rate/window matrix, courier
agreement, written COD/fulfillment procedure and later isolated quote/order
checks. **BLOCKER B2:** missing eligible destinations, approved charges, delivery
estimates, stock-hold window or an operating process. No shipping amount or
courier policy has been invented in this checklist.

## 3. Supply and approve store policies/contact details — B3

**Implemented:** CMS drafts, separate published snapshots, explicit approval
before publication, archival, SEO metadata and safe plain-text content. Draft
edits do not immediately change published pages. Product shipping/return text
uses the published policy records. A privacy policy is also required before
newsletter collection can be enabled.

**Missing:** no policy/contact/about page is currently public. Eight requested
policy/contact/FAQ drafts now exist, with explicit owner/legal approval placeholders.
Legal commitments are not generated or approved by the application. Have your chosen Pakistan legal/tax
adviser review applicable business, consumer, privacy and invoicing obligations;
this checklist makes no legal determination or tax-rate assumption.

**Admin for every row:** [CMS pages](https://localhost:7080/admin/content/pages).
Use these exact URL keys because the existing footer/product integrations expect
them. Returns, exchanges and refund arrangements can share the combined page.

| Checklist item / URL key | Exactly what you must provide or approve | Public review URL | Launch status |
| --- | --- | --- | --- |
| P3.1 `shipping-policy` | Coverage, exclusions, dispatch/handling time, approved shipping/COD charges, free-shipping conditions if any, day definitions, delays and failed-delivery handling; match step 2 | https://localhost:7080/pages/shipping-policy | BLOCKER B3 |
| P3.2 `returns-exchanges` | Eligibility, condition/tags, request deadline, damaged/wrong-item handling, size exchanges, exclusions, approval/contact steps, return address, who pays each delivery leg, inspection and refund method/timing; no deadline is assumed | https://localhost:7080/pages/returns-exchanges | BLOCKER B3 |
| P3.3 `privacy-policy` | Business/controller identity, data collected and purposes, hosting/courier/email/SMS sharing, retention by data type, account-deletion review, contact/rights process, necessary cookies and any optional analytics/marketing consent | https://localhost:7080/pages/privacy-policy | BLOCKER B3; also blocks newsletter collection |
| P3.4 `terms-and-conditions` | Legal seller identity, PKR/tax presentation, order acceptance/confirmation, COD obligations, stock/pricing corrections, cancellation, delivery/return cross-references and customer complaint process | https://localhost:7080/pages/terms-and-conditions | BLOCKER B3 |
| P3.5 `contact` | Approved trading/legal name, public business address if appropriate, monitored support email/phone, hours/timezone, response expectation and separate return address/process if needed; approved social links | https://localhost:7080/pages/contact | BLOCKER B3 |
| P3.6 `about-us` | Original brand story and factual claims you approve; no invented heritage, reviews or guarantees | https://localhost:7080/pages/about-us | CONDITIONAL: linked from the footer; supply content or approve technical removal of the link |
| P3.10 `cash-on-delivery` | Approved order verification/payment/receipt, COD charges, courier cash handling and refusal/support procedures | https://localhost:7080/pages/cash-on-delivery | BLOCKER B3; prepared draft only |
| P3.11 `cancellation-policy` | Request channel, accepted order stages, dispatched-order handling, any charges and notifications | https://localhost:7080/pages/cancellation-policy | BLOCKER B3; prepared draft only |
| P3.12 `faq` | Reviewed answers consistent with approved shipping, sizing, returns, cancellation, COD and contact information | https://localhost:7080/pages/faq | Prepared draft; linked customer information needs approval |

- [ ] **P3.7** Supply final plain-text copies, titles, URL keys, SEO descriptions,
  owner approver and approval date/version. Decide whether another language is
  required; an automatic translation workflow is not implemented.
- [ ] **P3.8** Later, save each draft, review the exact text, then use **Publish
  approved content** only after authorization. Check all footer links and product
  policy sections. Archiving a linked policy can make its URL unavailable.
- [ ] **P3.9** Choose retention/deletion periods, who handles complaints and
  account-deletion requests, and how legally required records are retained.
  The customer request/review foundation is not automatic legal compliance or
  complete automated erasure of orders, backups and third-party copies.

**Completion evidence:** approved versioned copies, working support channels and
later published-page/link checks. **BLOCKER B3:** missing approved operating/legal
terms or a reachable responsible business. No return window, refund promise,
tax rate or contact detail is supplied on your behalf.

## 4. Decide production notifications — B4

**Implemented:** durable encrypted outbox messages, retry/backoff and timeout
handling, delivery status, customer recovery/newsletter flows, consent and
unsubscribe foundations, and a local adapter for isolated tests. Order email
is queued when an order contains an email address. Optional email at checkout
does not imply an SMS will be sent to the customer's mobile number.

**Missing / TECHNICAL FOLLOW-UP:** there is **no registered production email or
SMS transport**, provider-account setup UI, verified sender or completed real
delivery test. Only Disabled and Development/Testing Local modes are implemented.
Setting `Notifications__Mode` to a provider name currently fails startup; API
keys alone will not connect a provider. SMS templates, routing and receipts also
need an explicit approved integration if SMS is chosen.

**Admin:** [Notification delivery status](https://localhost:7080/admin/notifications)
is for monitoring/retry status, **not provider credential setup**.
[Newsletter](https://localhost:7080/admin/newsletter) manages consent/campaign
drafts. Provider accounts, DNS and secrets are operator work outside admin.

- [ ] **P4.1** Choose a transactional email provider, monthly budget/volume,
  billing owner, region/data-processing requirements, sender display name,
  sending domain/address and a monitored reply-to/support inbox. Obtain written
  limits and production-access requirements. No provider is selected or purchased.
- [ ] **P4.2** Provide DNS control and approve sender verification, DKIM,
  SPF/MAIL FROM and DMARC configuration appropriate to the provider, including a
  monitored feedback/bounce route. For example, SES needs verified identities
  and production access outside its sandbox before general recipient delivery;
  this is an option to evaluate, not an existing integration.
  [SES identity setup](https://docs.aws.amazon.com/ses/latest/dg/creating-identities.html),
  [SES production access](https://docs.aws.amazon.com/ses/latest/dg/request-production-access.html).
- [ ] **P4.3** Approve the exact transactional events and content: recovery,
  newsletter confirmation, placed/updated/cancelled orders as supported, approved
  brand wording, live HTTPS links and contact details. Separately decide whether
  staff low-stock alerts need external delivery; current alert views do not prove
  email/SMS alert delivery exists.
- [ ] **P4.4** Choose **SMS required for launch / deferred / not offered**.
  If required, supply a provider that confirms delivery to your intended Pakistan
  networks, approved sender identity/registration, transactional versus marketing
  rules, consent/opt-out handling, delivery receipts, permitted content/language,
  budget and failure fallback. Pakistan operator/sender constraints differ;
  verify the chosen provider's current requirements. See
  [Twilio's Pakistan guidance](https://www.twilio.com/en-us/guidelines/pk/sms)
  as one provider's reference, not a guarantee of delivery or an endorsement.
- [ ] **P4.5** Later authorize the provider adapter, protected secret injection,
  signed/validated callbacks where used, durable idempotency, suppression and
  bounce/complaint handling. New provider secrets must go to an approved secret
  store, not this document, source code, screenshots or chat. The current secret
  file allowlist does not include mail/SMS credentials.
- [ ] **P4.6** After separate authorization, verify owner-designated test inboxes
  and numbers, recovery-link expiry, retry/timeout behavior, duplicates and
  failure handling. Keep marketing independent of transactional approval; local
  test deliveries are not successful real provider deliveries.
- [ ] **P4.7** Keep campaigns and newsletter collection disabled unless you approve
  privacy/consent wording, audience, provider and dispatch. A privacy page plus
  site-setting switch alone cannot deliver confirmation emails.

**Completion evidence:** selected provider/account owner, approved templates,
verified DNS/sender, later reviewed integration and controlled delivery/bounce
tests. **BLOCKER B4:** production customer recovery/transactional delivery remains
unverified. **CONDITIONAL:** SMS blocks launch if you promise SMS; marketing can
remain off. Do not claim automated phone verification or WhatsApp support.

## 5. Finish branding, content and search presentation — B5

**Implemented:** the existing responsive visual design; product SEO/canonicals
and structured data when sufficient product data exists; CMS Hero/Promotion
banners; site SEO, footer text, navigation links and featured taxonomy selections.

**Missing:** approved brand assets/final copy, public site settings and banners.
Some visible placeholders are source-controlled, so uploading CMS content cannot
replace every preview element.

| Item | Already implemented / missing | What you must provide or approve | Admin or technical location | Launch status |
| --- | --- | --- | --- | --- |
| P5.1 Identity/logo/favicon | Approved text identity exists; new private upload/select/publish controls wire a logo and favicon into storefront/admin; none supplied or published yet | Approved logo, usage rights/alt text, square favicon and whether text-only identity is final; verify contrast in both shells | https://localhost:7080/admin/settings/business | BLOCKER B5 for unresolved placeholder identity |
| P5.2 Hero/promotional banners | CMS image/title/body/link/order and alt text are supported; no published banners returned | Licensed campaign assets, approved heading/body/CTA/local destination and order; review both narrow and wide crops | https://localhost:7080/admin/content/banners | BLOCKER B5 for an unfinished preview; optional promotions may be omitted |
| P5.3 Editorial block and preview language | Original fabric study exists; editorial image/story, market strip, several preview labels and newsletter introduction remain hardcoded | Final editorial image/copy and approved disposition of every remaining preview label; confirm launch COD wording without activating it | TECHNICAL FOLLOW-UP: `home/home.html`, shell/footer; CMS cannot replace the entire block | BLOCKER B5 unless explicitly approved as intentional final content |
| P5.4 Category/collection artwork | Names/relationships exist, but current cards render generated placeholders; taxonomy models/forms have no connected image field | Approved image per category/collection or explicit choice of a final text-only presentation | Groups: https://localhost:7080/admin/categories and https://localhost:7080/admin/collections; imagery is TECHNICAL FOLLOW-UP in `ui/cards.ts` | CONDITIONAL on using image cards; do not promise an existing upload control |
| P5.5 Navigation/footer | Site CMS publishes links, footer text and featured selections; published business settings now supply contact/social links; missing policies are marked pending | Approved navigation labels/local URLs, footer/contact copy, social destinations, featured groups and newsletter decision | https://localhost:7080/admin/content/site and https://localhost:7080/admin/settings/business; residual preview/editorial copy remains follow-up | BLOCKER B5 for unresolved contact/preview text |
| P5.6 Page/product search metadata | Product/page SEO exists; homepage has preview defaults and no approved site SEO | Final homepage title/description and per-page/product SEO; approve social-share assets and canonical domain | Site CMS above, https://localhost:7080/admin/content/pages and product editor | BLOCKER B5 for incorrect domain/preview metadata |
| P5.7 Search-engine visibility | Public `robots.txt` disallows all; root HTML retains preview `noindex`; public route SEO may remove that tag; private/unpublished pages remain nonindexable. Dynamic sitemap endpoints exclude drafts | Approve indexing scope and canonical host; decide sitemap/search-console ownership and social-share presentation | TECHNICAL FOLLOW-UP: public robots/index/SEO; no indexing switch in admin | CONDITIONAL for accepting orders, but blocks the intended searchable public launch |
| P5.8 Best sellers/reviews | Best sellers now rank delivered units with recorded COD collection; returned/refunded and hidden products are excluded. No customer-review publishing system is added | Keep the truthful empty state until qualifying orders exist; never invent sales or reviews | Homepage/query ranking is automatic from real orders; product curation is separate at https://localhost:7080/admin/content/site | OPTIONAL until real order data exists |

- [ ] **P5.9** Deliver an asset/copy folder with filenames mapped to the item or
  CMS record, rights confirmation, alt text, CTA target and owner approval.
  Include mobile crop/focal guidance; there is no separate mobile hero-artwork
  selector. Do not replace the approved design or copy the reference's imagery.
- [ ] **P5.10** Later review homepage, category/collection cards, product detail,
  footer, account pages, email templates and search/social previews together.
  Preserve private/admin noindex protection. Keep public indexing blocked until
  a separately approved public release; do not index the current test catalog.

**Completion evidence:** approved brand/content package and a later preview showing
that every placeholder has either been replaced or deliberately accepted. Source
follow-up items are recorded, not implemented by this review.

## 6. Choose hosting, capacity, domain and production dependencies — B6

**Implemented:** Docker build/preparation files for the existing Angular SSR,
static admin, ASP.NET Core API, PostgreSQL, Redis, Garage and TLS gateway;
private networks, mounted secrets and Data Protection key configuration. See
[production preparation](production-deployment.md),
[`compose.production.yaml`](../compose.production.yaml) and
[`infra/production.env.example`](../infra/production.env.example).

**Missing:** chosen host/region/budget, registry, approved production topology and
storage redundancy, actual domain/DNS/TLS, protected production secrets and
host-specific staging/capacity evidence. The prepared gateway binds only
`127.0.0.1:8443`; it is not an internet deployment. Existing example image tags
are Phase 10 tags and must later be rebuilt from the approved final source and
identified by immutable digests.

**Admin:** no hosting, DNS, certificate or secret-management screen.
[System](https://localhost:7080/admin/system) shows application connectivity;
it does not provision infrastructure.

### Capacity planning estimate — not a measured requirement or purchase approval

For an initial **staging/budget discussion**, allow approximately **4 vCPU,
8–12 GiB RAM and 100 GB SSD** for a shared application/database node at modest
assumed traffic. This is an engineering estimate, not a promised safe production
size, traffic capacity or vendor recommendation. Real media volumes, upload
concurrency, catalog size, backups and campaign peaks can change it substantially.
Builds and large test workloads should run in CI rather than competing with orders.

| Component | Preliminary planning allowance / dependency | What must be approved or measured |
| --- | --- | --- |
| API + Angular SSR | Roughly 2–3 GiB combined with CPU headroom; start with one API replica because rate limits are process-local | Representative browsing, upload and order concurrency; p95 latency, CPU, peak RSS and request limits |
| PostgreSQL | Roughly 2–3 GiB on the shared node, durable SSD, bounded connections and WAL space | Real dataset/query load, role separation, IOPS, disk growth and availability needs |
| Redis | Existing plan suggests a 256 MB cache bound; allow roughly 0.5–1 GiB process/container headroom initially | Actual overhead, eviction and persistence/replication choices; `maxmemory` is not a process RSS ceiling |
| Garage | Initial per-node memory allowance roughly 0.5–1 GiB plus filesystem cache and measured object capacity | Approved redundant topology, metadata durability, private bucket/keys, throughput and object growth |
| Gateway/admin/OS/agents | Allow roughly 1–2 GiB combined and operational headroom | Actual monitoring/log-agent footprint and concurrent peaks; allowances overlap and are not container limits |
| Storage/backups | 100 GB SSD is a discussion allowance, not proof the catalog fits; independent backup capacity is additional | Database/WAL, masters + all derivatives + versions, logs, temporary uploads and free-space reserve; size off-host retention separately |

PostgreSQL's memory guidance distinguishes dedicated database servers from shared
hosts; do not allocate a percentage of the entire host as if the database were
alone. Redis also needs overhead beyond its configured dataset bound.
[PostgreSQL resource guidance](https://www.postgresql.org/docs/18/runtime-config-resource.html),
[Redis memory clarification](https://redis.io/faq/doc/1jbxid5qq7/is-maxmemory-the-maximum-value-of-used-memory).

**Storage durability is a separate blocker:** current Garage configuration has
replication factor 1. Garage's own guide says its single-node tutorial has no
redundancy and should not be used for production; its cluster guide recommends
at least three nodes for three-way replication. The node estimate above does
not include or approve a durable multi-node production cluster. Decide the
Garage topology/failure domains and obtain a complete quote before purchase;
several containers on one machine do not supply independent failure protection.
[Garage quick-start scope](https://garagehq.deuxfleurs.fr/documentation/quick-start/),
[Garage cluster guidance](https://garagehq.deuxfleurs.fr/documentation/cookbook/real-world/).

- [ ] **P6.1** Provide expected catalog/image volume, normal and campaign traffic,
  peak orders and simultaneous upload operators, uptime needs, growth horizon,
  monthly budget and the person accountable for infrastructure. Select region
  based on measured Pakistan access latency and your data-handling requirements.
  Include database/storage, backup egress, registry, DNS/domain, email/SMS,
  monitoring and operator time in the quote. No current vendor prices are assumed.
- [ ] **P6.2** Approve the existing-stack topology, redundant Garage storage and
  database availability/recovery arrangements. Do not replace PostgreSQL, Redis,
  Garage or Angular SSR simply by choosing a different host product. Approve
  resource limits and test them in a separately authorized staging environment.
- [ ] **P6.3** Provide the domain you own, registrar/DNS account owner, preferred
  apex or `www` canonical host and approved redirects. The current app expects
  storefront, accounts, API and `/admin` on one HTTPS origin. Multiple account or
  admin subdomains require review; they are not a DNS-only change.
- [ ] **P6.4** Later configure approved DNS targets, valid TLS/full chain,
  automatic renewal and expiry alerts. Create A/AAAA records only for working
  approved endpoints; choose any canonical redirect explicitly. Keep PostgreSQL,
  Redis, Garage S3/admin/RPC and operational interfaces private. Any deliberate
  public port/firewall change requires the later deployment approval.
- [ ] **P6.5** Have the operator prepare `PUBLIC_HOST`/`PUBLIC_ORIGIN`, matching
  storefront/admin/shopping origins, `SITE_ORIGIN`, media URLs and exact allowed
  hosts/proxies. Keep the server-only shopping proxy secret out of browser assets.
  If a CDN is chosen, approve the hostname, exact image-origin allowlist and media
  visibility/cache behavior; it is optional and not already purchased.
- [ ] **P6.6** Approve production secret custody, file permissions and access:
  separate database migrator/runtime/backup roles, Redis authentication, scoped
  Garage keys, proxy key, TLS keys and durable Linux Data Protection keys with
  key-encryption certificate/password. Provider secrets require their future
  adapter's protected configuration. Do not copy the local `.env`, development
  database wholesale or Windows DPAPI key store into production.
- [ ] **P6.7** Approve clean production data initialization and future owner/staff
  account setup, separately from the unchanged development account. Choose how
  approved business records will transfer without TEST records or private test
  deliveries. Do not rerun provisioning on the existing local account.
- [ ] **P6.8** Later rebuild/scan/sign immutable images, review migrations using
  the migrator identity, test secret mounts/TLS/networking and measure the whole
  staging stack. No automatic migrations in each replica, and no `compose up`,
  public DNS pointing or registry push is authorized by this document.

**Completion evidence:** approved architecture/cost/resource worksheet, domain
ownership, production secret/role plan and later successful representative
staging validation. **BLOCKER B6:** unapproved host/domain/TLS, insufficient
durability or capacity, or unverified production dependencies.

## 7. Approve security and operating procedures — B7

**Implemented:** role-based access, secure separate admin/customer cookies, CSRF,
validation, audit/movement history, concurrency/idempotency protection, health
checks, sanitized telemetry, worker/backlog counters, prepared CI/image scans
and encrypted PostgreSQL backup/guarded restore tooling. Prior Phase 11 evidence
records 144 backend and 72 browser tests; those suites were not rerun for this
documentation-only review. See [Phase 11 results](phase-11-results.md).

**Missing:** approved staff access/MFA operations, active production backups and
monitoring, full off-host recovery, remote CI execution, production-host evidence
and incident ownership. An implemented feature or a prepared file is not an
operating service.

| Item | Existing capability / missing part | Provide or approve | Admin / operator location | Gate |
| --- | --- | --- | --- | --- |
| P7.1 Staff roles/access | Admin, CatalogManager, Fulfillment, CustomerSupport and ContentEditor checks exist; no complete staff-management or MFA enrollment/challenge UI | Named staff/task/role matrix, least privilege, account recovery/offboarding, password-manager use and production access/MFA boundary; accounts with MFA enabled are refused by current login rather than bypassed | Login and role-limited admin pages; identity/access infrastructure and any missing MFA workflow are operator/technical follow-up | BLOCKER B7 before public admin exposure |
| P7.2 Backups | Encrypted PostgreSQL dump/restic and isolated database restore passed previously; real schedule/off-host repository not activated | Backup owner, independent encrypted location, frequency, retention, deletion protection, budget and separately escrowed keys | No admin backup UI; [recovery runbook](disaster-recovery.md), `infra/backup/` | BLOCKER B7 |
| P7.3 Complete recovery | DB-only drill exists; coordinated off-host PostgreSQL + Garage + Data Protection recovery remains unverified | Maximum acceptable data loss and downtime, complete recovery checkpoint/media manifest, key recovery, restore operator and drill schedule | Operator runbook and isolated restored environment | BLOCKER B7 |
| P7.4 Monitoring | Liveness/readiness, OpenTelemetry and worker/backlog signals exist; collector/alerts are prepared, not operating | Monitoring account/receiver, on-call person, thresholds, retention, privacy approval and successful test alert; error tracking/RUM are separate choices | https://localhost:7080/admin/system; Admin-only https://localhost:7080/api/v1/admin/operations; `/health/live`, `/health/ready`; `infra/observability/` | BLOCKER B7 for operational alerting; optional analytics may stay off |
| P7.5 Daily business operations | Inventory adjustments/reservations, customer deletion review, notification status and COD ledger exist | Opening/closing checks, adjustment approver, order-confirmation operator, cash reconciliation, return inspection, support escalation and deletion/retention owner | https://localhost:7080/admin/inventory, /admin/inventory/reservations, /admin/orders, /admin/cod, /admin/customers and /admin/notifications on the same HTTPS origin | BLOCKER B2/B3/B7 for unowned work |
| P7.6 CI/release | Local builds/tests and workflow gates exist; remote CI and selected-host staging not demonstrated | Private repository/registry ownership, protected branch/review rules, CI secret boundaries, operator and approved immutable release | `.github/workflows/ci.yml`; no admin release button | BLOCKER B7 |
| P7.7 Security maintenance | Pinned dependencies/images and earlier scan evidence exist; previous API image had a LOW ICU advisory and Garage package-inventory coverage was limited | Refresh scans of final release, review remaining vendor risks/provenance, patch cadence, emergency contact and risk ownership | [Phase 10 security review](phase-10-security-audit.md), CI/image scanning | BLOCKER for unreviewed release risks; prior scan is not a current guarantee |
| P7.8 Final customer verification | Responsive/SSR/checkout tests passed in isolated data; no production field INP or physical-device certification | Later authorized staging tests on actual Pakistan networks, iOS/Android and assistive technology; verify approved products, policy links, charges, recovery and complete return/COD workflow | Public preview plus isolated test/staging environment | BLOCKER B7 for unresolved functional failures |

- [ ] **P7.9** Approve or replace the prior **proposed**, unapproved recovery
  objectives: one-hour RPO and four-hour RTO. The prior proposed retention of
  14 daily / 8 weekly / 12 monthly points is also not an owner decision. Cost and
  representative restore timing must support whichever values you select.
- [ ] **P7.10** Approve coordinated media/database/key backup and a drill that
  restores into an isolated environment, checks images, stock, reservations,
  orders, roles and key availability, and reconciles already-delivered outbox
  jobs before workers resume. Garage replication is not a deletion/corruption
  backup; a same-host copy is not protection against host loss.
- [ ] **P7.11** Name who receives alerts for service health, errors/latency, disk
  pressure, database pool/deadlocks, stale workers, expired holds, failed/old
  notification jobs, backup age and TLS expiry. Test alert delivery rather than
  just publishing a dashboard. Keep tokens, emails and addresses out of logs.
- [ ] **P7.12** Require future remote CI to pass real PostgreSQL, upload/storage,
  inventory races, role/CSRF, browser/a11y, dependency/secret/image and migration
  checks against the approved source. Preserve the existing performance baseline
  and record the soft warnings (333.94 kB storefront, 302.72 kB admin in Phase 11).
  Do not weaken SSR/security/accessibility or raise budgets merely to hide them.

**Completion evidence:** named owners and procedures, protected access,
independent verified backups, successful complete restore and alert drill,
passing remote CI and approved staging/release records. All remain decisions
and later verification work; no backup schedule or integration was activated.

## Final boundary: keep activation off — B8

- [ ] Record completion evidence and the owner decision for B1–B7, or explicitly
  defer optional features without advertising them as available.
- [ ] Request a separate review of the production activation boundary only when
  the business configuration and required integrations are ready. Current
  `ProductionConfiguration.cs` deliberately refuses live checkout/notification
  flags in Production. Business approval alone does not make an environment
  variable toggle sufficient; future guarded code/configuration review is needed.
- [ ] Treat permission to deploy publicly, permission to send real transactional
  messages, permission to enable marketing, and permission to accept real COD
  orders as separate explicit owner decisions. None is granted here.

Current safety settings must stay:

```text
Checkout:ActivationApproved = false
Checkout policy enabled = false
Notifications:Mode = Disabled
Notifications:TransactionalEnabled = false
Notifications:CampaignsApproved = false
```

## Business decisions worksheet — return non-secret answers only

| Decision package | Your answer / attached approved file | Owner / approval date |
| --- | --- | --- |
| Launch products, variant/SKU/price/stock worksheet and image folder; existing TEST product disposition | To provide | To provide |
| Coverage/rate/delivery-window matrix, courier and dispatch/return process | To provide | To provide |
| COD confirmation/hold, collection/reconciliation, failed delivery, cancellation/refund process | To approve | To provide |
| Legal identity, contact/support hours, policy copies and retention/deletion decisions | To provide | To provide |
| Logo/campaign/editorial/category assets, navigation and SEO; accepted/removed optional sections | To provide | To provide |
| Transactional email provider/sender/budget; SMS required or deferred; marketing deferred or approved | To decide | To provide |
| Owned domain/canonical host, hosting region/budget, traffic estimate and durable storage topology | To decide | To provide |
| Staff role/access/MFA approach, backup RPO/RTO/retention and monitoring/on-call owner | To approve | To provide |
| Required technical follow-up scope and staging/release review owner | To approve separately | To provide |

Do not include passwords, API keys, tokens, private certificates, connection
strings or customer information in this worksheet. Provider/account access is
handled later through the approved secure operator process.

**Stop here.** Await the owner's business decisions. Do not start another phase,
alter existing data or credentials, deploy, send real messages or enable checkout.
