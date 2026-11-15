# The Ripplers — prioritized launch checklist

Reviewed **15 November 2026, Asia/Karachi** against the current code, Git diff,
performance artifacts and existing business/operations guides. This review changes
documentation only. No services were restarted, application builds run, production
settings changed, credentials changed or orders created.

Brand: **The Ripplers**. Dispatch: **Lahore, Pakistan**. Market: **Pakistan only**.
Currency: **PKR**. Payment: **Cash on Delivery only**.

## Performance decision: preserve the current implementation

The homepage's measured LCP element is
`rip-home > section.hero > rip-image-frame.hero-image > img`. It is already eager,
high priority and responsively preloaded. In the latest median-LCP trace, observed
TTFB was **64.3 ms**, image discovery delay **16.1 ms**, transfer **7.7 ms**, and
element render delay **253.6 ms**. These observed trace values are distinct from
the **2.80 s simulated mobile LCP**.

Reviewing all three saved homepage audits narrows the bottleneck to browser
execution/layout around painting the hero:

- Lighthouse reports **222–260 ms script evaluation** and **236–277 ms style/layout**.
- The shared **219,361-byte Angular/core/common chunk** accounts for approximately
  **199–239 ms scripting** in the boot-up audit. Its framework filename contains
  `_debug_node`, but this alone does not indicate that the build is a development
  build; these are the existing production build's module names.
- Simulated TBT ranges from **31 to 226 ms** across the same three trials.
  Significant work is also recorded as unattributable/document work. These audit
  totals cover the recording and do not isolate every task before the LCP paint.
- No external web fonts are requested. The hero is the existing 44,922-byte WebP.
  Its transfer is not the dominant measured delay. The audits report no flagged
  render-blocking-resource opportunity. Initial storefront size remains **336.52 kB**.

**Limit of attribution:** saved Lighthouse summary JSON is available, but no
corresponding CPU profile/DevTools trace with call stacks is retained. It is not
possible to name a particular application function as the proven remaining cause.
Framework attribution does not justify deleting framework code, security, event
replay or accessibility features. A separately controlled CPU/paint capture would
be needed to establish that causal link.

**Decision:** no further application optimization is justified by the available
evidence in this review. Existing attempts at custom module preloads and synchronous
decoding already lacked reliable benefit and were reverted. Preserve current
functionality; keep the homepage target open. Prioritize the business and operational
blockers below. Revisit profiling with the intended HTTPS transport, representative
approved catalog/campaign assets, a recorded CPU/power state and same-session A/B
trials. Do not reopen broad bundle or image rewrites solely to chase a score.

The latest recorded verification remains **165 backend tests, 80 browser tests,
140 responsive states, and both production builds passing**. Mobile scores were
95/97/98, with LCP 2.80/2.37/2.21 seconds for homepage/listing/details; desktop
scored 100. These tests and measurements were **not rerun** during this documentation
review. See [the performance report](phase-13-performance-correction.md) and
[this evidence review](verification/homepage-performance-review.json).

## Priority and dependencies

All six workstreams below are launch requirements. Ordering indicates dependencies;
owner decisions and asset gathering can run in parallel. Checkboxes stay unchecked
until an owner, approval date and evidence reference are recorded.

| Order | Workstream | Required outcome | Dependency |
| --- | --- | --- | --- |
| 1 | Real catalog and brand assets | Approved garments, licensed images, SKU/price/weight matrix and counted stock | Can start immediately as an offline worksheet |
| 2 | Courier quotations and coverage | Dated merchant tariffs, exact eligible destinations and fulfillment/COD procedure | Needed before final shipping policy and quotes |
| 3 | Business identity and policies | Approved public contacts and all customer-facing policy text | Shipping wording depends on step 2 |
| 4 | Hosting and domain | Approved topology, capacity/budget, domain ownership and secret custody | Needed for sender DNS, live links and host-specific recovery |
| 5 | Production transactional email | Selected provider, implemented adapter and controlled delivery proof | Domain/sender decisions from steps 3–4 |
| 6 | Recovery, monitoring and release evidence | Complete off-host restore, delivered alerts, reviewed staff access and remote CI | Requires the approved production design and final source |
| Final review | Customer journey and performance | Approved content/charges, physical-device/accessibility checks and a decision on remaining homepage LCP | Uses the intended assets and host; no activation is authorized |

### 1. Prepare the real launch assortment

**Implemented:** draft/publish/archive workflow, configurable clothing facts,
variants, per-variant prices/SKUs/weights/stock, secure multi-image uploads,
collection ordering, homepage merchandising and public visibility checks.

**Missing evidence:** owner-approved saleable merchandise and reliable launch stock. The
last recorded development snapshot had one product, three variants, one image
record and zero on-hand/reserved stock. Counts do not prove publication or approval.
No fresh authenticated catalog/database inspection was performed in this review.

- [ ] Provide a worksheet per garment: title/slug, factual description, category,
  collection, fabric/fit/care/measurements, size guide and SEO text.
- [ ] Supply every offered size/color/other combination with a unique SKU, PKR
  selling price, legitimate optional compare-at price, counted stock/location,
  actual shipping weight and packaging information.
- [ ] Supply licensed original photography, variant-to-image mapping, image order
  and alt text; approve logo, favicon and campaign copy/assets. Resolve remaining
  placeholders using the [asset worksheet](branding-content-checklist.md).
- [ ] Later review drafts on desktop/mobile and approve publication separately.
  Confirm the final launch dataset excludes TEST merchandise; preserve its history
  in the development environment rather than deleting records to tidy a list.

**Admin:** [Products](https://localhost:7080/admin/products),
[Add draft](https://localhost:7080/admin/products/new),
[Inventory](https://localhost:7080/admin/inventory),
[Collections](https://localhost:7080/admin/collections),
[Homepage curation](https://localhost:7080/admin/content/site).
Follow [the first real product guide](phase-13-first-product.md) when entry is
separately authorized. **Evidence:** approved worksheet, source-image rights,
stock-count sign-off and reviewed draft preview.

### 2. Obtain courier-specific merchant terms

**Implemented:** seven Pakistan regions, a maintainable starter directory, Zone
A/B/C, courier/locality coverage, weight/COD pricing, overrides and backend quote
validation. Leopards, PostEx and TCS are prepared candidates. Provisional
**Rs. 200 / 250 / 350** drafts remain inactive and are not courier quotations.

**Missing:** signed/dated merchant terms and verified destination eligibility.
Nationwide is the intended market; the directory does not prove all localities
are serviceable.

- [ ] Request written Lahore-origin merchant quotations from your candidates:
  service name, rate validity, actual courier cost and the approved customer charge.
- [ ] Obtain city/locality/postcode coverage, exclusions, remote overrides, weight
  brackets/rounding, maximum weight and any volumetric-weight rules.
- [ ] Record COD fixed/percentage/minimum charges, taxes/fuel/other surcharges,
  failed-delivery/return costs, remittance timing, pickup/return process and claims.
- [ ] Approve dispatch cutoffs, handling/delivery estimates, day definitions,
  holidays and refusal/return/COD reconciliation procedures. Do not invent guarantees.
- [ ] Compare the contract with supported calculations. Automatic booking, labels,
  volumetric calculations and settlement imports are not established by the current
  workbench; approve a supported manual process or record a later technical task.
- [ ] Later enter reviewed drafts and test supported, unsupported, remote, overweight
  and missing-rate destinations against server quotes. No rate/coverage activation
  is authorized by this checklist.

**Admin:** [Shipping](https://localhost:7080/admin/shipping),
[Orders](https://localhost:7080/admin/orders), [COD](https://localhost:7080/admin/cod).
**Evidence:** dated quotation/coverage reference, approved customer tariff worksheet
and isolated quote results. See [the shipping guide](nationwide-shipping.md).

### 3. Approve policies and public business information

**Implemented:** editable private policy drafts, previews, approval/publishing,
unpublishing and modification history; business contact/logo/favicon/SEO controls.

**Missing:** approved business/legal identity, monitored contact channels and final
policy text. Draft placeholders are not public commitments.

- [ ] Provide business/trading identity, approved public address, support email,
  phone/WhatsApp choice, hours/timezone, social links and return-contact process.
- [ ] Review all eight pages: shipping/delivery, returns/exchanges, privacy, terms,
  COD, cancellation, contact and FAQ. Obtain appropriate professional review where
  needed. Supply deadlines, charges, eligibility and guarantees only if approved.
- [ ] Align delivery/COD wording with the actual contract and operating process;
  align privacy text with the selected host, courier and messaging providers.
- [ ] Later preview footer links and checkout disclosures, and explicitly approve
  each exact revision before publishing. Keep unapproved pages unpublished.

**Admin:** [Business and branding](https://localhost:7080/admin/settings/business),
[CMS pages](https://localhost:7080/admin/content/pages),
[Navigation/footer](https://localhost:7080/admin/content/site).
**Evidence:** approver/date per revision and approved public contact/asset package.

### 4. Approve hosting, domain and operational ownership

**Implemented:** preparation files for Angular SSR/admin, ASP.NET Core, PostgreSQL,
Redis, Garage and a TLS gateway; private networking, secrets and production checks.

**Missing:** host/region/budget, final capacity/durability design, domain/DNS/TLS,
registry ownership and host-specific staging evidence. Current Garage preparation
uses replication factor **1**; production storage failure protection is unapproved.

- [ ] Provide your owned domain, registrar/DNS owner, canonical apex/`www` choice,
  monthly budget, expected catalog/media growth, normal/campaign load and uptime needs.
- [ ] Obtain a complete topology quote covering durable PostgreSQL and Garage,
  Redis, application capacity, off-host backups, monitoring, email and operator time.
  Existing resource estimates are planning inputs, not measured purchase requirements.
- [ ] Preserve the existing single HTTPS-origin design for storefront/accounts/API/
  admin unless a separate architecture review approves changes. Plan valid TLS,
  renewal, private service endpoints and exact trusted-host/proxy configuration.
- [ ] Assign infrastructure, registry, DNS, secret and incident owners. Plan scoped
  database/storage roles and durable protected Data Protection keys. Do not copy
  the development database, `.env` or Windows key store wholesale to production.
- [ ] Obtain separate authorization before provisioning, changing public DNS,
  pushing images or starting the production stack.

**Location:** operator/hosting accounts; [System](https://localhost:7080/admin/system)
shows connectivity only. **Evidence:** approved architecture/cost/capacity worksheet,
domain ownership, durability plan and secret/access plan. See
[production preparation](production-deployment.md).

### 5. Complete production transactional notifications

**Implemented:** encrypted durable outbox, retries/timeouts, delivery-status UI,
local test delivery and account-recovery/order-message foundations.

**Missing — technical integration required:** the application registers Disabled
and development/testing Local adapters only. No production email transport exists.
Providing an API key or changing `Notifications__Mode` does not integrate a provider.
Production startup also deliberately rejects live notification/checkout flags.

- [ ] Choose the provider, account/billing owner, volume/budget, sender domain/name,
  monitored support/reply-to inbox and approved transactional message types.
- [ ] Arrange provider-required sender/domain verification and DNS authentication.
  Actual provider requirements must be verified during the later integration.
- [ ] Separately authorize an adapter using protected secret injection, durable
  idempotency, retries, suppression and verified callbacks where applicable. Review
  the preparation guard explicitly during an authorized release change.
- [ ] Require controlled delivery evidence for recovery links and approved order
  events, including expiry, failures, duplicate prevention and bounce handling.
  No real recipients are contacted in this review.
- [ ] Decide the process for COD orders without email. A phone number does not
  imply SMS delivery. SMS and marketing/newsletter dispatch may remain deferred;
  do not advertise either as working without its integration and consent approval.

**Admin:** [Notifications](https://localhost:7080/admin/notifications) monitors
delivery; it is not a provider-credential setup page. **Evidence:** approved provider
and templates, verified sender/DNS and later controlled real-provider delivery tests.
Never put provider secrets in this checklist, source, screenshots or chat.

### 6. Prove recovery, monitoring, access and release controls

**Implemented:** guarded encrypted PostgreSQL backup/restore tooling, health checks,
sanitized telemetry, example alerts and CI workflows; local regression evidence.
The saved recovery test explicitly records
`objectStorageFullDisasterRestoreVerified: false`.

**Missing:** active off-host operation, complete media/database/key recovery,
business-approved recovery objectives, delivered alerts and remote CI evidence.

- [ ] Name the primary/backup operators. Approve acceptable data loss (RPO), recovery
  time (RTO), retention and costs. Proposed schedules/thresholds are not approvals.
- [ ] Define coordinated backups of PostgreSQL, Garage objects/metadata, protected
  Data Protection keys and required configuration/secret recovery material, with
  independent access controls and off-host copies. Decide whether the approved
  RPO requires additional WAL/PITR capability; do not infer it from dump tooling.
- [ ] Later restore into an isolated environment, measure elapsed recovery, verify
  media, stock/reservations, orders, ownership and key availability, and reconcile
  outbox delivery before workers resume. Replication alone does not cover deletion.
- [ ] Wire health, errors/latency, disk, database/worker backlog, notification failures,
  backup age and TLS expiry to named responders. Test actual alert delivery and
  acknowledgment; a dashboard/example YAML alone is insufficient.
- [ ] Approve staff roles, offboarding and a protected admin access/MFA plan. Current
  code has no complete MFA enrollment workflow; do not change the existing account
  as a workaround. Review access before any public admin exposure.
- [ ] Review the current tracked/untracked diff and include approved source/evidence
  in the release revision. Require a linked green remote CI run for that revision,
  migration review, dependency/image/secret scans and immutable release artifacts.
  Local 165/80 results do not establish remote CI or host-specific readiness.

**Locations:** [System](https://localhost:7080/admin/system) checks API connectivity;
the [protected operations API](https://localhost:7080/api/v1/admin/operations)
requires HTTPS and the Admin role. There is no separate operations dashboard route.
Schedules, alert routing, backups and CI are operator tasks. **Evidence:** complete restore report, alert receipt/drill,
staff-access sign-off and remote pipeline/artifact references. Existing source:
[backup tooling](../infra/backup/backup.cron.example),
[alert examples](../infra/observability/alerts.example.yaml),
[CI workflow](../.github/workflows/ci.yml).

## Owner decision record for the next review

Record non-secret decisions here or in the linked worksheets; no approval is assumed.

| Decision | Owner response / evidence reference | Approval date |
| --- | --- | --- |
| Launch assortment, stock and photography approver | Pending | Pending |
| Courier quotation/coverage and customer-charge approver | Pending | Pending |
| Business contacts and policy approver | Pending | Pending |
| Domain, host/topology, budget and infrastructure owner | Pending | Pending |
| Transactional provider/sender; SMS/marketing offered or deferred | Pending | Pending |
| RPO/RTO, retention, recovery/alert operator and staff-access plan | Pending | Pending |

After these requirements and their later verification are complete, review the
homepage performance gap on the intended assets/host and record its disposition.
Public deployment, real notification dispatch, policy publication, live checkout
and marketing activation remain separate explicit decisions. **None is authorized
or performed by this checklist.** Stop for owner review.
