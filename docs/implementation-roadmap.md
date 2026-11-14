# Implementation roadmap

Execute one major phase at a time. At each boundary: implement real functionality,
build, test, fix failures, review module consistency, report limitations, and stop
for the user's next instruction. Phase 1 does not authorize completing all phases.

Current status: Phases 1-10 and Phase 11 visual QA are implemented for review.
See [Phase 11 visual QA results](phase-11-results.md) and
[Phase 10 verification and release conditions](phase-10-results.md).
Live checkout, real notification delivery and production launch remain disabled.
No deployment or public domain is authorized. Stop for owner review.

| Phase | Deliverables | Exit evidence |
| --- | --- | --- |
| 1 · Architecture/scaffolding | Seven architecture/design documents, Angular apps, API, infrastructure, tokens, smoke tests, CI | Builds/start checks and explicit local limitations recorded |
| 2 · Database/backend foundation | Identity, sessions/CSRF, RBAC matrix/provisioning, settings foundation, initial migrations, validation/audit/outbox foundations | Real PostgreSQL migration tests; 401/403/ownership/CSRF tests; no default credentials |
| 3 · Storefront home/design system | Reference visual review, approved branding slots, configurable content sections, responsive mega/mobile menus, accessible reusable components | Desktop/mobile screenshots, keyboard checks, initial Lighthouse baseline |
| 4 · Catalog/product pages | Categories, collections, search/filter/sort/pagination, product DTOs, gallery/quick view, wishlist hooks, SEO | Catalog/category/variant read integration tests and browser journeys |
| 5 · Admin product management | Persisted CRUD/archive, reactive editor matching screenshots, secure media, categories/collections/tags/metafields/SEO | CRUD/category/option tests; refresh persistence; upload/XSS/auth tests |
| 6 · Inventory/variants | Option combinations, per-location balances, adjustments/movements, reservations primitives, low-stock views | Constraints, concurrency and reconciliation tests against PostgreSQL |
| 7 · Cart/COD checkout | Guest/customer cart, Pakistan address validation, authoritative quote, delivery eligibility, discounts integration, idempotent transactional order placement | Duplicate/last-unit/rollback/race tests and guest checkout browser journey |
| 8 · Orders/shipping | Admin orders/filter/detail, transitions, cancellation/returns, COD ledger, shipping zones/rates, tracking/provider interface | Stock lifecycle, status/payment separation, authorization and order history tests |
| 9 · Customers/discounts/content | Profiles/addresses/history/tracking, wishlist/reviews, discount management, homepage/navigation/footer/pages/brand settings | Ownership, limits/concurrency, publish/versioning and end-to-end persistence tests |
| 10 · Security/performance/deployment | Security review, provider configuration, abuse protections, measured performance, load tests, CI/CD, backups/restore, production hardening | Documented staging acceptance and release approval; no unmeasured performance claims |

## Dependencies and staged functionality

Phase 7 needs minimal discount eligibility/usage rules for correct pricing, while
the full marketing editor comes in Phase 9. Phase 3 needs a public settings/content
contract and empty-state fallbacks, while the final content administration arrives
in Phase 9. Build these minimal dependencies explicitly and record their ownership;
never fake persistence or quietly skip requirements because their editor is later.

Do not show customer checkout until stock, idempotency, shipping rules and order
management are validated. Do not publish catalog/policies from demo seed data.

## Inputs and decisions before later phases

- Phase 2: staff roles/permission matrix, initial administrator provisioning process,
  identity/email strategy, and privacy retention rules. Secure defaults can be
  implemented while business details are collected.
- Phase 3: actual logo/colors, original photography, navigation structure, approved
  homepage copy, and further reference interaction review (or screenshots if blocked).
- Phases 4–6: real product data, category hierarchy, sizes/colors/size guides,
  warehouses, SKU/barcode conventions, tax treatment and stock adjustment rules.
- Phases 7–8: delivery coverage, charges/COD fees/free-shipping thresholds, reservation
  timeout, cancellation/returns/collection rules, authorized courier integration.
- Phase 9: approved contact details and policies; discount combinability/eligibility.
- Phase 10: domains/hosting, PostgreSQL/Redis/storage/CDN providers, secret management,
  email/SMS vendors if required, backups and operational ownership.

No delivery rate, courier, logo, slogan, contact detail, tax or returns policy has
been invented as confirmed business configuration. Phase 11 adds a visual review
and targeted usability/accessibility improvements without deployment or checkout
activation. Stop after Phase 11 for owner review.
