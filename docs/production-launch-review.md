# Production launch review

Reviewed 24 November 2026, Asia/Karachi. This is a separate release checklist,
not a deployment or blanket feature activation. Local/ngrok ordering remains a
TEST STORE with temporary stock and simulated shipping. No production domain,
courier service or campaign dispatch was activated by this work.

## Prioritized decisions

| Priority | Already available | Required before real launch |
| --- | --- | --- |
| P0 — Release gates | `ProductionConfiguration.cs` enforces explicit HTTPS origins, hosts, trusted proxies and private service configuration. | The existing Phase 10 guard explicitly rejects `Checkout:ActivationApproved=true` and real notification delivery outside Development/Testing. Approve a separate release change and test these gates deliberately. Do not remove them just to boot a server. |
| P0 — Catalog and stock | Imported catalog, variant editing, availability validation and audited inventory movements. | Replace LOCAL TEST ONLY inventory with counted real variant stock; review missing weights/SKUs, prices and source mappings. Preserve audit history. Remove/unpublish TEST ONLY products and customer-review demonstrations after review. Do not present them as genuine feedback. |
| P0 — Shipping | Pakistan destinations, Lahore origin, configurable zones, coverage, weight and COD calculations. | Supply signed/current courier quotations and verified city/locality coverage, weight slabs, COD fees, remote charges, delivery windows and return process. Rs. 200/250/350 plus simulated courier coverage are local test data, not verified courier quotations. |
| P0 — Policies and contacts | Published source-derived pages and editable draft business settings. Existing privacy publication permits newsletter signup. | Approve policy accuracy for this platform, marketing data collection, retention, support details and actual shipping/returns commitments. Check remaining draft placeholders. The newsletter activation did not publish unrelated business drafts. |
| P0 — Hosting and domain | Existing Angular SSR + ASP.NET Core + PostgreSQL + Redis + Garage topology and `compose.production.yaml`. | Confirm hosting plan, region, budget, final canonical domain and ownership/DNS access. The plan must support these long-running services and persistent storage; static-only hosting is insufficient. Configure HTTPS renewal, final host allowlist, trusted reverse proxy and private network. |
| P0 — Email | Local Gmail order delivery; newsletter confirmation delivery now separately enabled and covered by isolated tests. | Provision production secrets, verify final-domain links, Gmail/account limits or a dedicated mail provider, sender authentication and inbox delivery. Keep order/confirmation mail distinct from bulk marketing. No campaigns are sent automatically. |
| P0 — Recovery | Existing backup/recovery scripts and a local pre-newsletter backup. | Configure independent encrypted PostgreSQL AND Garage backups, persistent data-protection keys, retention and offsite storage. Choose RPO/RTO and perform a complete isolated restore drill against the intended production setup. A readable dump alone is insufficient. |
| P0 — Access and secrets | Existing admin authentication, role checks, CSRF, rate limits, protected outbox and secure uploads. | Review staff roles, administrator account recovery and remote CI secret ownership. Replace previously shared development credentials/tokens before launch through private operator setup; no credentials were changed here. Use a restricted runtime database role and scoped storage credentials. |
| P1 — Monitoring | Existing health/operations and notification delivery visibility. | Configure uptime, API errors, database capacity, disk, backup age, worker/outbox failures, TLS expiry and real alert destinations. Demonstrate an alert reaching its owner. Keep operational endpoints private. |
| P1 — Branding and final QA | Existing responsive theme, real product media and configurable CMS/assets. | Review placeholder assets and text, production contact links, mobile journeys, test labels and approved policies. Run production-origin end-to-end tests, performance and accessibility checks after deployment to an isolated staging environment. |
| P1 — Marketing launch | Subscriber management, explicit consent, double opt-in, unsubscribe and separately approved campaign drafts. | Decide campaign owner, schedule, sender/provider, bounce and complaint suppression. Do not import customer emails as subscribers without their consent. Bulk Gmail dispatch remains blocked in the current worker even if a campaign flag is changed. |

## Release sequence

1. Owner confirms the catalog, real stock, policies, courier coverage/rates, domain
   and hosting decisions above.
2. Prepare production secrets privately, independent persistent storage, trusted
   proxy configuration and final-domain mail links. Never copy `.local`, ngrok
   launch scripts or development checkout approvals directly into production.
3. Make and test the explicitly approved release-gate changes on isolated staging.
   Keep test recipients and simulated courier/test inventory separated from live data.
4. Verify migration application, restore drill, CI checks, alerts, secure admin
   access, COD validation, order persistence, email confirmation/unsubscribe and
   duplicate-request behavior on that environment.
5. Review evidence and authorize deployment plus live ordering as distinct final
   decisions. Stop the temporary ngrok tunnel when no longer needed.

## Current newsletter evidence

- ASP.NET Core build passed; all **201 backend tests passed** against isolated
  PostgreSQL databases. The earlier focused engagement/order-email/newsletter
  subset also passed all 21 tests with captured/local transport.
- Angular storefront and admin production builds passed with existing bundle/style
  warnings; warnings are not a production readiness certificate.
- All **6 engagement browser tests passed** (desktop/mobile), including existing
  customer/content/order workflows and the reused newsletter signup test. Signup
  coverage includes consent, invalid-email rejection, CSRF, Pending persistence,
  failure feedback and responsive layout.
- Desktop (1440px), tablet (768px) and mobile (390px) newsletter checks found no
  horizontal overflow and no axe WCAG A/AA violations in the section. Screenshots:
  `docs/verification/newsletter/signup-{1440,768,390}.png`.
- The ngrok public site returned `newsletterEnabled=true` and
  `privacyPublished=true`. Its Subscribe button enables with valid input and consent;
  verification did not silently submit or subscribe a real address.
- Live SMTP inbox acceptance for the new newsletter template must be verified
  separately with an explicitly approved test inbox; isolated transport tests do
  not prove real delivery.

See [newsletter setup](newsletter-setup.md),
[business configuration checklist](business-launch-checklist.md), and
[production deployment preparation](production-deployment.md).
