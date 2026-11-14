# Module boundaries

Phase 2 implements Identity/Customer authentication foundations, Catalog models,
transactional Inventory services, and shared audit/outbox/settings records.
Store bootstrap remains public. Module ownership:

| Module | Owns |
| --- | --- |
| Identity | Users, roles, sessions, customer identity, permissions |
| Catalog | Products, options, variants, media metadata, categories, collections, reviews |
| Inventory | Locations, balances, reservations, movements |
| Checkout | Cart validation, pricing orchestration, idempotency |
| Orders | Orders, snapshots, state history, COD collection ledger |
| Shipping | Delivery eligibility, zones, rates, shipments, provider interface |
| Marketing | Discounts, redemptions, promotional selection |
| Content | Pages, banners, navigation, brand settings |

Each module gets Domain, Application, Infrastructure, and Endpoints folders as it
acquires working code. Keep domain rules outside endpoint handlers. Modules interact
through application contracts; Checkout coordinates a shared PostgreSQL transaction.
Do not create empty services or pretend that planned modules are implemented.
