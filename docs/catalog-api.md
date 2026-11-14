# Public catalog API — Phase 4

All catalog routes are anonymous **read-only GET** endpoints under
`/api/v1/catalog`. Administration writes and media uploads belong to Phase 5.
There is one catalog domain model and service over the existing PostgreSQL schema;
no demo database, in-memory product store or alternate inventory service is used.

## Routes

| Route | Behavior |
| --- | --- |
| `/products` | Paginated search, category/collection/option/price/availability filters and sorting |
| `/products/{slug}` | Public description, SEO, size guide, variants, media, categories, tags, policies and related products |
| `/products/{slug}/variants` | Live nonarchived variant prices, option combinations and aggregate availability |
| `/products/{slug}/availability` | Fresh stock status/quantity only; `Cache-Control: no-store` |
| `/products/{slug}/media` | Published image URLs, alt text, dimensions and actual responsive sources |
| `/categories` | Paginated category hierarchy; optional `parent={slug}` selects direct children |
| `/categories/{slug}` | Category metadata |
| `/collections` | Paginated active collections; optional `featured=true` |
| `/collections/{slug}` | Active collection metadata |
| `/home` | New arrivals, explicitly featured products/collections, root categories and supported popularity state |

Existing `/api/v1/store` retains its Pakistan/PKR/COD contract. Its
`catalogPublished` flag now reflects an active product with a nonarchived variant.
An unconfigured setup can still return basic store metadata without a database
connection; a configured store reads PostgreSQL rather than assuming publication.

Products must have `Status=Active` and at least one nonarchived variant. Draft,
archived, missing and all-variants-archived products return the same 404 from every
product read path. Draft/archived collections also return 404 and cannot be used
to discover their products through collection-filtered queries. Categories have
the existing Phase 2 hierarchy, without a separate publication-status field.

## Product query contract

| Query | Limits and semantics |
| --- | --- |
| `q` | Up to 100 characters; PostgreSQL `simple` full-text web-search semantics over title and plain description, not fuzzy/autocomplete search |
| `category` | Valid category slug; includes all descendant categories recursively |
| `collection` | Valid active collection slug |
| `size`, `color` | Repeat parameters for OR within each option; up to 12 values each, 100 characters per value; case insensitive; Size and Color/Colour option names supported |
| `minPrice`, `maxPrice` | Ordered nonnegative PKR range with at most two decimal places |
| `availability` | `in-stock` or `out-of-stock` |
| `sort` | `newest`, `price-asc`, `price-desc`; stable ID tie-breaker |
| `featured` | `true` selects explicitly featured products |
| `slug` | Repeat up to 48 valid slugs for the browser wishlist; publishing rules still apply |
| `page`, `pageSize` | Page 1–10000; product page size 1–48, default 12 |

Taxonomy pages default to 24 records and allow page size 1–100. They return
`items`, `page`, `pageSize`, `totalItems` and `totalPages`. Product pages also return
facets from the published search/category/collection scope, before the selected
size/color/price/availability refinements. This keeps alternative values visible.
Filter dropdowns show the first 100 taxonomy entries; paginated directories provide
access to the complete taxonomy. Category pages query their own direct children
and link to the paginated subcategory directory when needed.

Size, color, price and stock constraints must match **one variant**, rather than
being satisfied by different variants of a product. A filtered card's price range,
compare-at price and availability refer to its matching variants. Price sorting
uses the lowest matching variant price. Archived variants never affect prices,
facets, gallery access, related products or stock. Compare-at/discount presentation
is emitted only where the same selected variant has a higher compare-at price.

Availability for tracked variants is the sum of `on_hand - reserved` at enabled
locations. Disabled locations and reserved stock do not contribute. Untracked
variants report available with a null quantity, rather than inventing stock units.
These are read snapshots, not reservations or checkout guarantees. The existing
transactional reservation service remains the authority for future purchases.

Popularity sorting returns 400 with an explicit explanation because no verified
order-data source exists yet. Home returns `popularitySupported=false` and an empty
best-seller array; no sales rankings or reviews are fabricated.

## Projection, indexes and cache consistency

Queries use no-tracking public projections, bounded pagination and EF split
collection projections with stable ordering. The integration test compares a
one-product page against a larger page and enforces a bounded query count. There
is no per-product database loop. Public DTOs exclude cost, SKU/barcode internals,
private media keys, warehouse details and identity/session information.

Phase 4 migrations are:

- `20261108195511_PublicCatalog`: featured flags, plain-text size guide, responsive
  media-source records, generated search vector/GIN index, catalog indexes and
  the transactional revision/invalidation trigger.
- `20261108211415_CatalogQueryIndexes`: preserves a full product-variant FK index
  alongside the partial live-price index, and adds ordered hierarchy access.

The two Phase 2 migrations remain intact. All four migrations are applied locally,
and the integration suite checks that no model changes remain unrepresented.

Redis caches **taxonomy pages only**, for two minutes. Every cache read first reads
the PostgreSQL catalog revision. Statement triggers advance that revision in the
same transaction as changes to products, variants, options, media, taxonomy,
associations and related names. This covers EF writes and direct SQL. Rolled-back
changes do not invalidate committed content; an old cache fill cannot become the
current revision's value. Keys include a hash of database host/database identity
to isolate environments. Old keys expire naturally; no Redis `FLUSHDB` is used.

Redis failure falls back to real PostgreSQL. If PostgreSQL cannot confirm the
current revision, the API fails rather than serving potentially unpublished data.
Products, prices and availability are never read from Redis. Normal public
responses use `public,max-age=0,must-revalidate`; stock-only responses are no-store.
This permits a single per-request public SSR hydration snapshot without allowing
HTTP caches to serve stale product/stock responses. Private authentication routes
retain their existing no-store and security behavior.

## Public media and business content

Configure API `Catalog__MediaBaseUrl` with the approved public image origin/base
path. HTTPS is required except loopback HTTP for local testing. Credentials,
query strings and fragments are rejected. Only supported raster image types with
valid dimensions and safe keys under `public/catalog/` are exposed. Private
originals, unsafe paths, SVG and unpublished-product media are not returned.
The first usable published image becomes the card image, even if an earlier
image is still private. Responsive `sources` represent stored derivative records;
the API does not invent CDN transformations or image URLs.

Private originals can remain in `product_media`, with public derivatives in
`product_media_sources`. Phase 5 must validate actual uploaded bytes, generate
dimensions/optimized sources, enforce limits, publish approved derivatives and
configure storage/CDN access. Setting a media base URL alone is not an upload or
storage-security implementation. Missing images use explicitly labeled placeholders.

Descriptions, size guides and policy content render as **plain text**. Product
pages read only these approved public keys from existing commerce settings:
`shipping.public_information` and `returns.public_policy`. Missing values produce
explicit unpublished-policy messages; other settings never enter product DTOs.
No delivery price, ETA, return promise or contact information is invented.

## Frontend and SEO

Routes: `/products`, `/products/{slug}`, `/search?q=...`, `/categories`,
`/categories/{slug}`, `/collections`, `/collections/{slug}`. Listing filters and
pagination are URL-backed backend reads; request cancellation prevents old results
overwriting a newer selection. Native form edits survive delayed hydration, and
clearing the URL resets controls consistently. Failures return recoverable states;
unpublished product SSR returns HTTP 404 rather than a misleading 200.

Product titles/descriptions, canonical links and Open Graph metadata use verified
catalog fields. Product JSON-LD is emitted only when public images and live variants
exist, with actual PKR price ranges and stock state, without invented reviews.
Image origins receive a preconnect hint. Use `SITE_ORIGIN` for the approved canonical
deployment origin and `STOREFRONT_ALLOWED_HOSTS` for exact permitted request hosts.
The unfinished store remains noindex/nofollow until launch approval.

SSR public responses transfer once to the client, including sanitized error states,
so hydration does not repeat the catalog requests or replace an SSR error with a
mismatched loading tree. Navigation/footer HTML is server rendered while their
JavaScript hydrates on interaction/visibility. Quick view, wishlist UI and feature
routes remain lazy. No animation library or external font was introduced.

Wishlist persistence is explicitly **local to the browser**, limited to 48 slugs.
The overlay batch-reads the public API and hides products that are no longer
published. It is not synchronized to a customer account. Cart/checkout are absent;
the quantity selector and real stock display do not pretend to place an order.
