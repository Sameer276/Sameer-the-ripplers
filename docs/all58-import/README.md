# All 58 products imported into local Development

> Subsequent owner-authorized local publication is complete: see
> [publication results](../publication/README.md). The Draft-only status and
> publication restrictions described below record the earlier import milestone;
> publication now separates display requirements from purchasing requirements.

Completed **16 November 2026, Asia/Karachi**, under the owner's explicit all-product
authorization. No CSV export was used. The target was confirmed as the local
PostgreSQL **`ripplers`** database. All newly imported products and collections
remain **Draft**. Checkout and provisional shipping rates remain disabled.

## Final results

| Item | Imported / verified |
| --- | ---: |
| Products | **58 of 58** |
| Variants | **175 of 175** |
| Collections | **14 of 14**, Draft |
| Source image URLs | **168 unique URLs**, all represented |
| Per-product media records | **169** |
| Stored original checksums verified | **169** |
| Accessible optimized thumbnails verified | **169**, one derivative per media record |
| Needs Review products | **58** |
| Missing products / actual import errors | **0 / 0** |
| Existing products preserved | **2**, including the original and duplicated draft |
| Final admin product count | **60**, including those two existing records |
| Imported inventory quantities or real orders | **0 / 0** |

There are 169 media records because one of the 168 source image URLs belongs to
two products. Each product retains its own ordered media entry. Eight groups of
source files have identical bytes; these were preserved without automatic removal.
Original bytes were uploaded unchanged to private Garage objects. The existing
image pipeline produced optimized WebP derivatives. The real read-back checked all
169 original hashes and successfully fetched a thumbnail for each media record.

[Machine-readable results](results.json), [storage verification](verification.json),
[source-to-target IDs](source-target-mapping.json), [saved source plan](plan.json),
[actual saved product data](readback.json), and [safe HTTPS preview check](preview.json).

## What changed to permit incomplete Drafts

- `weightKg` is now genuinely nullable in PostgreSQL and the API. **53 unknown
  weights remain null**, not zero. Existing weights were preserved. Migration
  `20261115215556_NullableDraftWeights` was applied; the migration rollback refuses
  to fabricate values if null weights remain.
- Missing merchant SKUs stay null. Repeated source SKUs also become null to preserve
  the existing global SKU uniqueness constraint. There are **85 null target SKUs**:
  54 originally blank plus 31 occurrences in the 8 repeated SKU groups. Original
  merchant SKUs and spelling remain in source metadata and the ID mapping.
  Non-null target SKUs retain the existing API's uppercase normalization.
- The duplicate-title pair was imported as two separate products, preserving distinct
  source product IDs and source slugs. Titles are not used to merge these records.
- Unknown stock is represented by **no inventory balance**, not an invented zero
  count. Admin rows explicitly say **Stock not configured**. Import requests contain
  empty stock arrays and created no inventory movements or reservations.
- All 58 records carry `migration-needs-review`, with a visible **Needs Review**
  badge and a filter. Incomplete drafts can still be saved. Blank weight inputs
  display **Not configured**; the private saved-product preview also labels them.

Source product IDs are retained in `migration-shopify-<source-id>` tags. Source
variant and image IDs map to target GUIDs in the linked mapping and append-only
maintenance journal. Source descriptions/HTML, original SKUs, original optional SEO
and source option relationships remain available in the saved plan and source backup.
No merchant SKU was fabricated from an internal identifier.

## Missing information and source limitations

Manual review is required for all newly imported records, particularly:

- 53 unconfigured variant weights and 85 null target merchant SKUs.
- All 175 variant stock quantities, which were absent from the public source data.
- The two **Premium Black Baggy Trouser** records and the eight repeated SKU groups.
  Both products are present; no record was excluded or automatically merged.
- Optional SEO: the source snapshot had 14 unavailable title reads and 20 missing
  or over-limit target descriptions after preserving the originals separately.
  Unrepresentable optional values remain null rather than silently truncated.
- Fabric/care/measurements/size guides not explicitly available as structured data.
  Source wording in descriptions was retained; no claims or measurements were invented.
- No reliable source garment-category taxonomy was exposed. The 14 source collection
  relationships were preserved. Existing target categories were not changed and
  imported products remain unassigned until the owner chooses real categories.
  Source type labels `simple`/`variable` are retained as types, not garment categories.
- Earlier 14 rate-limited metadata reads were not bypassed or retried aggressively.
  No image download failed; no inaccessible image was substituted.

Original HTML is retained as migration metadata; the current product description is
the existing safe plain-text/editor representation. Review formatting, entity text,
descriptive claims and garment/color-to-photo accuracy before publication.

## Safety, backup and idempotency

A PostgreSQL custom-format backup was created **before the schema change or import**,
restored successfully into a temporary recovery database, and checked for the original
product/user/order counts. The temporary recovery database was then removed.

Backup:

`C:\Projects\the-ripplers\.local\catalog-backups\before-all58-9c601f53ea2e4b8984e1d784d06e34e2.dump`

SHA-256: `e8a4438f38d4321b93d3e95d77baa8b7f822d62d049dad873ba78f48b1c28973`.
Size: **208,318 bytes**. Keep it private: it contains application/account data.
The backup folder also contains copies of the source JSON and import journal.

The real maintenance command is restricted to **Development**, a loopback connection
and database `ripplers`, requires the restore-verified backup and full rehearsal
evidence, and uses the single existing administrator only for audit attribution.
It creates no account, changes no password and exposes no new HTTP endpoint.

An append-only journal at `.local/shopify-migration/all58-journal.jsonl` records
14 collection creations, 58 draft creations and 58 completions (**130 events**).
A repeat run verified completion markers/counts, skipped all existing imported
records, created no duplicates and left the journal at 130 events. Slug conflicts
and incomplete records stop for reviewed recovery; they are not overwritten.

Read-only before/after hashes match for the original products, their variants and
media, inventory, administrator records and shipping rates. Customer/order counts
and checkout configuration also match. The original Active TEST ONLY product remains
Active and is flagged for owner review; it was not silently archived or modified.

Rollback is a separate owner decision: use exact imported IDs from the journal to
archive newly imported products first. Preserve original records and inventory.
Review new collections and assets separately before any deletion. Restoring the
whole database must be coordinated with later owner edits and object storage; it is
not an automatic undo. The nullable-weight schema can remain while drafts are archived.

## Tests and verification

- **166 backend tests passed**, including the new PostgreSQL regression for saving
  a null-weight draft and rejecting publication until review, weight and stock are set.
- **Full isolated 58-product rehearsal passed**: 58 products, 175 variants, 14 collection
  mappings, 169 image uploads, source ID mappings, repeat import, incomplete admin
  saves, Needs Review filtering, public Draft hiding and publication rejection.
- **12 existing admin browser regressions passed** across desktop/mobile, covering
  creation, editing, media, variant management, inventory, CMS, shipping and previews.
- Backend and both Angular production builds passed. Existing initial bundle soft
  warnings remain; no performance claim or new Lighthouse measurement is made.
- The real HTTPS preview/readiness returns 200, anonymous operations returns 401,
  currency is PKR and live checkout remains disabled.

Verification issues resolved before completion: migration generation initially used
a stale Debug model; the corrected migration and model passed the backend suite.
Windows running-file locks required stopping the local API during final builds.
The admin regression runner used installed Edge after discovering bundled Chromium
was absent. Fresh admin assets restored the original accessible Weight label. No
failed verification run wrote source products to the real database. Empty disposable
databases left by the failed model test were checked as empty and cleaned up. Historical
screenshots overwritten by browser tests were restored to their pre-task versions.

Logs: `.local/all58-final-backend-tests.log`, `.local/all58-rehearsal.log`,
`.local/all58-admin-browser-tests.log`, `.local/all58-real-import.log` and
`.local/all58-final-readback.log`.

## Review and publish manually

1. Sign in at [Admin login](https://localhost:7080/admin/login), then open
   [Needs Review products](https://localhost:7080/admin/products?needsReview=true).
   This filter shows the 58 imported drafts; [All products](https://localhost:7080/admin/products)
   includes the two original records as well.
2. Open each record. Verify title, description, PKR and compare-at prices, original
   options, photos/alt text/order, category, collections, source SKU decisions, SEO,
   clothing attributes and size guide. Replace/reorder images using existing controls.
3. Enter actual measured weights where blank. Configure every tracked variant at
   an enabled real stock location using counted quantities; explicitly zero is valid
   for a known out-of-stock variant. Do not confuse unknown stock with a zero count.
   [Inventory](https://localhost:7080/admin/inventory) preserves reasoned adjustments/history.
4. Save as Draft and use **Preview saved product**. Once owner review is complete,
   remove only `migration-needs-review` from Tags and save. Keep the permanent
   `migration-shopify-...` provenance tag so future retries can identify the record.
5. Use **Publish** individually when approved. Imported products cannot publish with
   null/nonpositive physical weights, unconfigured tracked variants, invalid prices,
   no available stock, or the review tag still present. At least one variant must
   have positive available stock; other known out-of-stock variants may be zero.
   A failed publication leaves the Draft intact.

No imported product has been published. Publishing products later does not activate
checkout or shipping rates; those business decisions remain separate. No real orders
were created and nothing was deployed. Stop here for owner review.
