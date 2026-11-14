# PostgreSQL design

Status: Phase 4 catalog reads implemented over the Phase 2 PostgreSQL foundation.
Phase 4 adds featured flags, a plain-text product size guide, responsive media
sources, a generated search vector/GIN index and transactional catalog revision
invalidation. Catalog query indexes support hierarchy/live price reads and preserve
the full variant FK index. [Catalog contract and migrations](catalog-api.md).

The table inventory below also
describes later phases; it must not be read as claiming the entire platform schema
is implemented. Implemented now: Identity's seven tables, customers/addresses,
provinces/cities (empty pending verified geography), products/variants/options/option
values/variant links, categories/collections and product joins, vendors/types,
tags/product tags, media metadata, locations/balances/reservations/allocations/
movements, brand/commerce setting records, audit logs and outbox records.

The four real migrations and model snapshot live under
`services/api/Infrastructure/Migrations`. EF history is explicitly configured as
`ripplers.__EFMigrationsHistory`. No in-memory production persistence or automatic
startup migrations are used. No catalog, policies, warehouses, shipping rates,
geography or user credentials are seeded; only system roles are inserted.

Reservations currently use a caller-generated operation ID and child allocation
rows. They have no invented order/item foreign key: Phase 7 will add the real order
allocation relationships inside checkout's shared transaction. Reservation expiry
is supplied explicitly by the trusted caller, not an invented business timeout.
See [Phase 2 results and remaining scope](phase-2-results.md).

## Conventions

Use schema `ripplers`, snake_case identifiers, UUID application identifiers, and
`timestamptz` UTC timestamps (`created_at`, `updated_at`). Use server-controlled UTC
time and an injected clock for tests. Money is `numeric(18,2)` with C# `decimal`,
currency constrained to PKR; never binary float. Define rounding explicitly in
pricing services. Percentage discounts use `numeric(5,2)` constrained to 0–100.
Quantities are integers, weights/dimensions nonnegative decimals with explicit units.

Give every table a primary key, every relationship a foreign key, and required
fields NOT NULL. Prefer restrictive deletion for financial/catalog references;
archive products and disable users rather than erasing order history. Use cascading
deletes only for clearly owned children with no retention requirement. PostgreSQL
`xmin` concurrency tokens protect ordinary admin edits; checkout uses row locks.
User-visible slugs are unique case-insensitively after normalization.

## Entity inventory and ownership

The following lists key fields/relations, not final migration SQL. Identity fields
follow ASP.NET Core Identity conventions rather than custom password storage.

| Table | Important fields and constraints |
| --- | --- |
| users | Identity UUID, normalized unique username/email, password hash, lockout, security stamp; no default passwords |
| roles | Identity UUID, unique normalized name |
| user_roles / user_claims / role_claims / user_logins / user_tokens | Identity support tables; user/role FKs and framework uniqueness |
| customers | nullable unique user_id, name, normalized phone, optional email; guests allowed |
| customer_addresses | customer_id, full_name, phone, province/city IDs, locality, street, postal_code?, instructions? |
| products | title, slug unique, sanitized description, status Draft/Active/Archived, vendor_id?, product_type_id?, seo_title?, seo_description? |
| vendors / product_types | normalized unique names; admin managed |
| product_variants | product_id, SKU unique when present, barcode indexed, price, compare_at_price?, cost?, taxable, weight, dimensions, physical flag, country_of_origin?, hs_code?, archived_at? |
| product_options | product_id, name, display_order; unique product/name; max supported options validated |
| product_option_values | option_id, label, display_order, color_value?; unique option/label |
| variant_option_values | variant_id, option_id, option_value_id; one value per option/variant; enforce membership in variant's product |
| product_media | product_id, object_key unique, content_type, size_bytes, dimensions, alt_text, sort_order; private originals/public derivatives |
| variant_media | variant_id, media_id; unique pair; media must belong to same product |
| categories | parent_id?, slug unique, name, sort_order; prevent category cycles |
| collections | slug unique, name, description, status, optional rule definition; never execute untrusted SQL rules |
| product_categories | product_id + category_id composite PK |
| product_collections | product_id + collection_id composite PK, sort_order |
| tags / product_tags | unique normalized tag; product/tag composite PK |
| metafield_definitions | namespace/key unique, data_type, validation, owner_type |
| product_metafields | product_id, definition_id, typed validated value; unique product/definition |
| inventory_locations | name, address, enabled, fulfillment_priority |
| inventory_balances | variant_id + location_id composite PK, on_hand, reserved, allow_backorder; CHECK on_hand >= 0, reserved >= 0, reserved <= on_hand for initial non-backorder launch |
| inventory_reservations | order_item_id, balance FK, quantity > 0, status Active/Committed/Released/Expired, expires_at?, unique allocation key |
| inventory_movements | balance FK, quantity_delta, reserved_delta, movement_type, order_id?, actor_id?, reason, unique operation key; append-only |
| carts | customer_id? or hashed guest owner token, currency, expires_at, revision |
| cart_items | cart_id, variant_id, quantity > 0; unique cart/variant; client prices not authoritative |
| orders | unique order_number, customer_id?, state, payment_status, fulfillment_status, currency, subtotal, discount, shipping, cod_fee, tax, grand_total; immutable pricing snapshots |
| order_items | order_id, variant_id, product/title/SKU/option snapshots, quantity > 0, unit_price, tax/discount allocations, line_total |
| order_addresses | order_id, type, immutable complete checkout address snapshot; unique order/type |
| order_status_history | order_id, from_state, to_state, actor_id?, UTC timestamp, reason; append-only |
| cod_collections | order_id, amount, event Collected/FailedCollection/Refunded, collected_at?, actor_id, external_reference?, unique operation key; append-only reconciliation ledger |
| shipments | order_id, provider reference?, tracking_number?, state, shipped_at?, delivered_at?; future multi-shipment support |
| shipment_items | shipment_id, order_item_id, quantity > 0; total shipped <= ordered less cancelled |
| provinces / cities | stable geographic IDs, country_code PK, labels; import verified Pakistan dataset before checkout |
| shipping_zones | name, enabled; explicit geography membership through shipping_zone_cities/provinces |
| shipping_zone_cities / shipping_zone_provinces | unique zone/geography membership; deterministic overlap priority |
| shipping_rates | zone_id, enabled, price, cod_fee, free_shipping_threshold?, weight bands?, priority, effective dates; nonnegative amounts |
| discounts | unique normalized code, kind Percentage/Fixed, amount, starts/ends, enabled, total/per_customer limits, minimum spend, combinability |
| discount_products / discount_collections | eligibility joins; unique pairs |
| discount_redemptions | discount_id, order_id, customer/guest identity hash, amount; unique discount/order; transactional usage accounting |
| wishlists / wishlist_items | customer_id unique, variant/product FK, unique wishlist/item |
| reviews | product_id, customer_id, order_item_id?, rating CHECK 1–5, content, moderation_state |
| banners | image media reference, heading?, link?, placement, scheduling, sort order, publish state |
| content_pages | slug unique, title, sanitized content, seo fields, publish state, version |
| navigation_menus / navigation_items | menu key unique, parent item?, validated destination, label, order; no cycles |
| homepage_sections | section type, typed validated content configuration, ordering, publication state |
| brand_settings | singleton or unique key; logo reference, validated color tokens, public contact/policy page references; no secrets |
| commerce_settings | COD configuration, tax settings, reservation duration; versioned, private admin configuration |
| audit_logs | actor, action, entity type/id, timestamp, trace_id, redacted change summary; append-only with retention/access control |
| checkout_idempotency | scope_hash + key_hash unique, canonical_request_hash, order_id?, response snapshot, status, expires_at |
| outbox_messages / processed_messages | unique event/delivery identifiers, payload, retry state, timestamps; never log plaintext PII payloads |
| phone_verifications | hashed code/phone, purpose, attempts, expiry; only used after provider configuration |

Each product has at least one purchasable variant, including products with no visible
options. Product-level default fields populate variants rather than introducing a
second competing inventory record. Persist category and collection membership in
join tables, not comma-delimited fields. Use JSONB only for typed extensible content,
metafield values, outbox payloads, and snapshots where its tradeoffs are explicit.

## Stock and transactional checkout

Available quantity = `on_hand - reserved`. Do not use Redis, a browser quantity, or
an unlocked read as an inventory guarantee. First release disables backorders;
the reference editor's sell-out-of-stock setting remains off until rules are approved.

Within one PostgreSQL transaction, acquire the idempotency scope/key, lock selected
variant/balance/rate/discount rows in deterministic order, reprice using current
server rules, and reserve using a conditional UPDATE:

```sql
UPDATE ripplers.inventory_balances
SET reserved = reserved + @quantity
WHERE variant_id = @variant_id AND location_id = @location_id
  AND on_hand - reserved >= @quantity;
```

Require exactly one affected row; otherwise return 409 and roll back the entire
order. Insert immutable order snapshots, reservation records, movements, discount
redemption, history, outbox, and idempotency response in that same transaction.
The unique idempotency constraint is the final arbiter of duplicate submissions.
Serialization/deadlock retries are bounded and reuse the same idempotency key.

At shipment, decrement on_hand and reserved together and mark allocations committed
exactly once. At pre-shipment cancellation, decrement reserved only. After shipment,
cancellation routes through return handling; restock only after an explicit inspected
return adjustment. A worker expires eligible pending reservations using
`FOR UPDATE SKIP LOCKED`; each release has a unique operation key. Timeout and
confirmation rules require business approval. Never release confirmed allocations
because an unrelated cart/session expired.

## Index plan

- Index all FK lookup paths explicitly (PostgreSQL does not add referencing indexes).
- Unique normalized user email/role, product/category/collection slugs, partial
  nonempty SKU/barcode uniqueness where approved, option combinations, and order number.
- Products `(status, created_at DESC, id)` and join indexes `(category_id, product_id)`
  / `(collection_id, sort_order, product_id)` support paginated public reads.
- Balances `(variant_id, location_id)`; partial reservations `(expires_at, id)` where
  active; movements `(variant_id, location_id, created_at DESC)`.
- Orders `(state, created_at DESC, id)`, `(customer_id, created_at DESC)`; history
  `(order_id, created_at)`; shipments tracking reference; COD `(order_id, created_at)`.
- Unique `(scope_hash, key_hash)` idempotency; partial outbox retry index;
  discount code/eligibility and redemption usage indexes; audit entity/time indexes.
- Add PostgreSQL full-text/trigram indexes only after search requirements and query
  plans justify them. Avoid expensive unbounded substring scans on every request.

## Migration and test gates

Phase 2 creates Identity, settings, catalog and inventory foundations through reviewed
EF Core migrations, never invented brand/catalog records. Later phases extend the
schema with their real entities. Tests apply migrations against an isolated real
PostgreSQL database, verify constraints/indexes, run concurrent checkout transactions,
exercise retries/releases, and verify rollback. SQLite/in-memory tests cannot prove
PostgreSQL locking behavior. Back up before migrations; test restore and forward
repair for destructive changes. Retention/anonymization of customer data needs a
documented business decision before production.
