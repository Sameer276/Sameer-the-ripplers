# Existing website migration preview

**Current workflow:** [direct JSON import approval package](../direct-migration/README.md).
The owner has chosen to proceed without CSV. Export-related steps below describe
an optional earlier approach and do not block the validated direct-import subset.

Prepared 16 November 2026, Pakistan time. **Preview only: no import approval given.**

**Rehearsal follow-up:** see [the reconciliation and rehearsal report](../migration-rehearsal/approval-report.md).
The representative isolated importer rehearsal has now passed. Official-export
reconciliation remains blocked because no CSV has been supplied in `migration-input`.

## Discovery

The source is **Shopify**, confirmed by the storefront footer, Shopify runtime
markers, public product/collection JSON responses and Shopify sitemap index.
Sources: [storefront](https://theripplers.store/),
[products](https://theripplers.store/products.json?limit=250&page=1),
[collections](https://theripplers.store/collections.json?limit=250&page=1),
[sitemap](https://theripplers.store/sitemap.xml).
Public feeds are discovery sources, not a complete authenticated Shopify export.
Unpublished/archived products and private metafields cannot be counted from them.

| Item | Result |
| --- | ---: |
| Public products | 58 |
| Variants | 175 |
| Collections | 14 |
| Verified garment categories | Unknown; 0 proposed automatically |
| Product image references | 169 |
| Unique image URLs | 168 |
| Successfully cached image responses | 168 |
| Failed image downloads | 0 |
| Duplicate source IDs / handles | 0 / 0 |
| Repeated title groups | 1, involving 2 products |
| Repeated nonempty SKU groups | 8 |
| Duplicate image-byte groups | 8 |
| Missing variant SKUs | 54 |
| Unknown/zero source weights requiring review | 53 |
| Product HTML metadata reads rate-limited | 14 |
| Conflicts against current target title, slug or SKU | 0 |

The repeated title is **Premium Black Baggy Trouser**. Do not merge these products
automatically. Reused SKU values block 8 products under existing target validation.
The source's `product_type` labels are `simple` and `variable`; these are not real
garment categories. Preserve collection memberships and approve a clothing taxonomy.
Color embedded in a title is not automatically made into an option. Only source
variant options/combinations are mapped. Descriptions retain fabric/care wording;
normalized fabric/care/measurements/size-guide attributes require review.

Shopify returned HTTP 429 on 14 HTML requests. No security protection was bypassed.
The reusable discovery tool now stops further source requests after the first 429
and spaces requests. Do not rerun aggressively; use the authorized export below.
The sitemap index was saved and inspected; child sitemap completeness was not
verified. No claim is made that all private or sitemap-only products were discovered.

## Files and proposed database mapping

- [Full JSON preview](preview.json): source identities, descriptions, memberships,
  variants, image order/alt text/associations, observed SEO, missing fields, conflicts,
  download checksums and protected target records.
- [CSV summary](products.csv): one row per product with mapping problems.
- Raw feeds/index/homepage: `.local/shopify-migration/`.
- Unmodified downloaded image-response bytes: `.local/shopify-migration/images/`.
  No resize/recompression was requested locally. CDN response quality is retained;
  this does not prove access to the photographer's original uploaded file.

| Source | Existing target |
| --- | --- |
| Product ID | Persistent `migration-shopify-<id>` tag for rerun detection |
| Handle, title, description | Product slug/title/plain description; original HTML retained in preview |
| Options and variants | ProductOption/values and ProductVariant; retain SKU and PKR price |
| Collection memberships | Approved existing Collection IDs; create/approve taxonomy separately in admin |
| Garment category | Approved existing Category IDs; no category inferred from simple/variable |
| Images, order, variant image IDs | Existing secure media upload, original retention and Garage WebP derivative pipeline |
| Rendered SEO metadata | Candidate SEO values, pending export and target length review |
| Inventory quantities | **Not imported**; no balances/reservations/stock adjustments |
| Source publication | Always Draft, not featured; never automatically publish |

## Tool and validation status

`scripts/preview-shopify-migration.mjs --dry-run --download-images` performs discovery
and local downloads. `scripts/finalize-migration-preview.mjs` reconciles the saved
snapshot without additional source requests. It currently requires the local
read-only target snapshot produced during this review; refresh that snapshot before
any later migration. Neither script writes to PostgreSQL or Garage.

`scripts/import-shopify-drafts.mjs` is a **prepared, unexecuted** API adapter. It defaults
to a payload-only dry run. Applying requires explicit approval fields, individual
product approval, PKR confirmation, known representable weights, an authorized
short-lived admin session, and `--apply`. No credential is generated or printed.
It preserves TLS verification, authentication, CSRF and If-Match checks, and uses
the existing upload service for optimization/Garage. Category/collection IDs must
already exist and be approved. It does not create taxonomy automatically.

Reruns skip existing marker/title/slug/SKU matches rather than overwrite records.
If a request fails after creation, a partial Draft is retained and reported in
`.local/shopify-migration/import-results.json`. It is not silently deleted, recreated
or considered complete. Partial-import repair/resume requires a reviewed follow-up;
automatic transactional recovery across PostgreSQL and object storage is not added.
The adapter has now passed a representative **isolated API/Garage rehearsal**.
It has never been run against the real catalog. A full-catalog rehearsal using the
reconciled official export remains required before any real import.

Focused migration tests: **8 passed**, plus **1 isolated end-to-end rehearsal**,
covering parsing, unknown weights/stock, source option mapping, sparse-matrix
rejection, duplicate detection and approval/PKR/draft safety.
Script syntax checks passed. Existing first-product suites were not repeated.

## Required next steps before a real import

1. In Shopify admin select **Products → Export → All products → CSV for Excel,
   Numbers or another spreadsheet → Export products**. Supply the UTF-8 product
   export through a local file, not credentials in chat. It supplies authoritative
   variant fields and customized SEO when present. Do not sort rows independently.
2. Supply collection membership and required product metafields (fabric, care,
   measurements, size guide), via an owner-authorized Shopify read-only export/API.
   Standard product CSV does not include collection membership. No write scopes,
   customer export, order export or administrator password are needed.
3. Confirm all source image rights and retain the original store/files during
   migration. Supply original files for inaccessible or format/size-incompatible
   assets. The current upload pipeline accepts JPEG/PNG/WebP up to 8 MiB, 20 images
   per product. No unauthorized third-party assets will be substituted.
4. Resolve the duplicate title pair and 8 repeated SKU groups; supply missing SKUs,
   weights and real categories. Approve each product, its collection/category IDs,
   PKR prices, image order/alt text and SEO (70/320 character limits). A source zero
   weight is left unknown, not converted into a shipping claim. Stock stays absent.
5. Generate and review the revised JSON preview; take the normal database/storage
   backup. Rehearse the prepared adapter in disposable PostgreSQL/Garage fixtures,
   including duplicates, HTTP failures and partial-draft reporting. This remains
   outstanding; do not treat payload unit tests as an import rehearsal.
6. Give **explicit approval for the final reviewed real import**. Only then prepare
   a secure short-lived session locally and execute the approved plan. Do not paste
   passwords/cookies/tokens into chat, source or command history. Keep TLS trusted;
   do not disable certificate verification. Approval fields are safeguards, not a
   substitute for the explicit owner instruction.

## Preserved target data and launch state

Both the original product and owner-created duplicated draft are listed in the JSON
as protected existing products. The original **Active TEST ONLY** product is flagged
for owner review. Neither was overwritten, archived, deleted or published here.
Customer accounts, orders, credentials and inventory were not modified. Live checkout
and provisional shipping rates were not enabled. Nothing was deployed or imported.

Official export guidance: [Shopify product exports](https://help.shopify.com/en/manual/products/import-export/export-products).
Stop here for owner review; no real database import is authorized.
