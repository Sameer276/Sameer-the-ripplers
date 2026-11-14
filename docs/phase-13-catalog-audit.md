# Phase 13 catalog and merchandising audit

Reviewed **13 November 2026 (Asia/Karachi)** against the existing Angular,
ASP.NET Core, PostgreSQL, Redis and Garage implementation. Existing modules
were extended, not replaced. No new production dependency was introduced.

## Existing capabilities retained

| Area | Existing implementation |
| --- | --- |
| Product lifecycle | PostgreSQL products, optimistic concurrency, Draft/Active/Archived, positive-price publication, safe duplication/deletion guards and public visibility rules |
| Editor | Shopify-inspired layout, rich-text sanitization, title/slug, vendor/type/tags, category/subcategory/collection assignment, per-variant SKU/barcode/price/compare-at/private cost, SEO and size guide |
| Inventory | Per-location variant balances, version checks, reasoned/audited adjustments, reservation lifecycle/idempotency and concurrency controls |
| Media | Secure byte validation, dimension/decompression limits, multiple images, ordering/primary selection, alt text, variant assignment, WebP derivatives and private-bucket visibility checks |
| Browsing | SSR/hydration, lazy routes, real search/filter/pagination, PKR, availability, quick view, related products, cart and wishlist foundations |
| Merchandising | Product/collection Featured flags, manual collection membership, real new arrivals, Site CMS featured categories/collections and honest no-sales empty states |

## Gaps and targeted changes

| Genuine gap | Change |
| --- | --- |
| No structured configurable clothing facts | One additive `products.attributes_json` column; validated arbitrary name/value facts, private editor and published-only detail presentation. No duplicate taxonomy/attribute entity hierarchy |
| Backend supported three arbitrary options but editor regenerated only Size/Color | Additional named option input reuses existing option/variant entities and identity/signature protection; existing option names/cases are preserved |
| Variant editor order changed after save because database GUID order differed from configured combinations | Deterministic configured option/value order for admin readback; no variant identity or inventory changes |
| Unpublish/archival accessible mainly through status selection/list | Explicit editor Unpublish/Archive controls reuse existing status workflow; no replacement lifecycle |
| Upload pipeline kept an optimized master rather than exact originals | New uploads retain validated bytes privately with safe staff-only attachment download; public images still re-encoded. Copies retain independently owned originals; existing optimized masters are preserved unchanged |
| Collection member ordering field existed without management controls and product saves reset positions | Paginated order workbench, versioned transactional move endpoint and preservation of positions during product saves; collection listings default to manual order |
| No order-backed best-seller query despite completed-order foundation | Delivered + COD-collected unit aggregation, stable best-selling sort and homepage feed. Returned/refunded and nonpublic products excluded; no sales data invented |
| Homepage could flag products but not choose/sequence specific ones | Existing Site CMS gains up to 12 explicitly selected featured product IDs and order controls, using existing approval/cache rules; empty selection preserves Featured-flag fallback |
| Gallery had arrows/zoom but no touch swipes | Touch pointer gestures, keyboard arrows and click suppression after swipes; vertical scrolling/pinch zoom preserved. Initial/default variant image assignment corrected/verified |

The additive migration changes no existing catalog values. Existing product,
variant, stock, CMS and shipping digests are compared before/after verification.
All synthetic records live in guarded disposable databases, never the real store.

## Security and correctness

Existing HTTPS, role authorization, CSRF, strict JSON validation, inventory locks,
optimistic concurrency, unpublished/archived-product exclusion and private source
keys remain enforced. Admin catalog responses are `no-store`. Originals use
staff-only attachment responses (`application/octet-stream`, `nosniff`) and never
enter public source lists. Their private metadata is preserved only because original
retention is requested; public derivative metadata remains stripped by re-encoding.

Collection moves share the existing catalog advisory lock with membership edits,
lock/version-check the collection and normalize legacy tied ranks before moving.
Saving a product preserves existing positions and appends new assignments. No
stock transaction is performed by ordering. Public manual ordering filters hidden
products before pagination. Homepage curation accepts editable saved drafts but
revalidates public eligibility before Site publication; later hidden products are
also excluded from the public homepage immediately.

Popularity is computed from authoritative order state/payment data, not feature
flags, random values or Redis stock snapshots. It is an all-time product unit
ranking; there is no sales/review claim when qualifying data is absent. Existing
indexes and fixed-count EF projections are reused; no speculative index was added.

## Design and performance scope

The existing premium layout, design tokens and original branding were preserved.
[Kottonfruit](https://www.kottonfruit.com/) was inspected for contextual inspiration
(category/collection navigation and product-first presentation). No competitor
images, branding, policy commitments, prices, discounts or reviews were copied.

Bundle graphs confirm initial payloads are dominated by Angular/core/router/common
and RxJS. Rich editor code remains lazy. Product-only admin rules were moved from
the initial global stylesheet into the existing lazy editor route, retaining their
global selector behavior and responsive conditions. This is a measured payload
reduction, not a budget increase or a claim about field INP.

See [results](phase-13-results.md) for final builds/tests/Lighthouse measurements,
[first-product instructions](phase-13-first-product.md) for the owner workflow,
and [branding/content checklist](branding-content-checklist.md) for unresolved
assets, campaign copy, policies and contact requirements.
