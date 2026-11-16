# Direct website import approval package

**Completed follow-up:** the owner explicitly authorized all 58 products with
incomplete Draft states. See [the final all-product import report](../all58-import/README.md).
The earlier held-product subset and pending-approval statements below are historical.

Prepared **16 November 2026, Asia/Karachi**. Source: the previously extracted
Shopify JSON and cached images. **No CSV is required for this workflow.** No real
database import, publication, checkout activation, shipping-rate activation or
deployment has occurred.

## Ready scope and holds

| Scope | Products | Variants | Images |
| --- | ---: | ---: | --- |
| Complete discovered snapshot | 58 | 175 | 169 references / 168 unique files |
| Content-ready staged group | **27** | **112** | **94 references / 93 unique files** |
| Held for owner completion | **31** | **63** | Retained in the plan |

[Approval plan](approval-plan.json) lists every product, source ID, original option
combination, price, image association, source description and blocker. Nothing was
automatically merged or removed. All 58 have descriptions and images; source image
arrays are already in ascending source position. These counts describe the saved
public snapshot, not a new completeness claim about private Shopify products.

The plan currently reports **0 executable-ready products** because real approval
flags remain false and collection IDs have not been assigned. The 27 products are
content-ready to stage after the collection requests and exact scope are approved;
this does not mean 27 products have already been imported into the real catalog.

## Missing and duplicate data

- **54 variants lack merchant SKUs** across the snapshot; **32** are in the ready
  group. The target SKU field is nullable, so these remain **null**. Target GUIDs
  are internal identities, not invented merchant SKUs.
- **53 variants across 29 products have unknown weights**. The existing model's
  weight is non-nullable. These products are held, with no zero weight, rounding
  or other placeholder substituted.
- **8 repeated SKU groups affect 8 products**, all already within the held group.
  Supply correct distinct merchant SKU values or approve another explicit resolution.
  No automatic size suffix or renumbering is applied.
- The **Premium Black Baggy Trouser** title pair is held in full, involving two
  additional products. Compare source IDs, photographs and variants before deciding
  whether both are distinct or one should be excluded. Neither was auto-merged.
- **All 175 source stock quantities are unknown**. Availability booleans do not
  become quantities. Import requests use inventory tracking with **empty stock
  arrays**, creating no inventory balances or movements.
- The snapshot has **14 missing target SEO titles and 20 missing target SEO
  descriptions** after optional over-limit values are omitted. Six ready products
  need SEO completion. Candidate original values remain verbatim in `sourceSeo`;
  they are not truncated into invented legal/marketing text. Existing description
  extraction is plain text; original HTML is retained for formatting review.
- **8 ready variants' existing merchant SKUs normalize to uppercase** under the
  already implemented API rule. Original spelling is preserved in the append-only
  source/target journal. This was discovered in the initial full-data rehearsal,
  documented explicitly, then verified against the API's canonical rule.

Fabric, care and size-guide facts embedded in descriptions remain in source text.
Dedicated attributes and unobserved metadata require manual completion. The earlier
14 rate-limited metadata reads were not retried; unknown optional fields stay null.
PKR follows the owner-confirmed source currency and saved Shopify storefront metadata.

## Categories and collections

There is no reliable garment-category taxonomy in the extracted data. The source
product-type values `simple`/`variable` are preserved as product-type labels, not
turned into garment categories. No category relationship is invented. Existing
target categories remain untouched; new products stay unassigned until an explicit
category mapping is provided.

The real target currently has **0 collections**, so the package proposes **14
Draft collections**, preserving the source names, slugs, descriptions and IDs in
the mapping record. Ten are used by the ready group; four preserve the remaining
source collection directory for held products. See the exact
[collection API request bodies](collection-requests.json). Nothing has executed.

After approval, create those collections using the existing admin API, record their
generated target IDs against source collection IDs/handles, and fill each ready
product's `target.collectionMappings` and `collectionIds`. The product importer
rejects any unmapped source membership **before creating products**. It does not
silently import empty collection relationships. A fresh target read must check for
owner-created collections/collisions before these requests; never overwrite them.

## Image verification

[Per-file verification](../migration-rehearsal/images.json) covers all 168 cached
files: checksums and lengths match, decoding succeeds, formats are **133 JPEG / 35
PNG**, dimensions and file sizes satisfy current upload limits, and source product/
variant references and ordering have no detected structural inconsistencies.
There are **8 identical-byte groups**, reported without automatic removal.

The cached originals total **127,465,159 bytes**. All 169 planned original references
would occupy **127,933,278 bytes** before derivatives/backups. The ready group imports
94 per-product originals and the existing optimized WebP derivatives. Originals
are uploaded unchanged and retained privately by the existing Garage pipeline.
Visual garment/color correctness and photo rights still require owner review.
Exact full-catalog derivative storage has not been measured; reserve additional
space for derivatives, backups and object versioning. No original cache files were
edited by the rehearsal; the synthetic invalid-image test file was cleaned up.

## Actual isolated rehearsal results

Command: `node scripts/test-admin-browser.mjs --migration` using the workspace Node.
**2 end-to-end tests passed**, with no retries, against a guarded disposable
`ripplers_test_<uuid>` PostgreSQL database and owned `test-<uuid>` Garage namespace.
The fixture runner reported successful database/object cleanup.

The **actual 27-product content-ready group** was imported in the fixture:
**112 variants, 94 image uploads and 14 Draft collection mappings**. No real weights,
prices, sizes, colors or SKUs were filled from a test worksheet for this full-data
test. Only approval flags and isolated collection target IDs were supplied in a
local fixture copy of the plan; the real approval plan remains unapproved.

[Full-group rehearsal evidence](rehearsal.json) verifies:

- Every product is Draft; all source prices, compare-at prices, option combinations,
  known weights and nullable/canonical merchant SKUs match the target.
- Source collection memberships and image ordering persist; every variant has an
  empty stock array, and public catalog detail requests return 404 for every draft.
- A second full import skips all 27 without duplicate rows or version changes.
- The imported product opens in the authenticated admin editor.
- Every source product and variant ID maps to its generated target GUID in the
  append-only journal, with source and target SKU spelling retained.

The representative failure test additionally verifies original image SHA-256,
variant-image assignment, category mapping, actual SSR draft hiding, admin edits
surviving reruns, missing-asset preflight with no creation, stale-version 412, and
partial upload failure. An incomplete rerun is blocked with a nonzero exit and
leaves the private partial Draft available for reviewed repair.

**10 focused parser/mapping/safety tests also passed.** The earlier first-product
suites were not repeated. Raw full-run log: `.local/direct-migration-rehearsal.log`.
No production rate limits, authentication, TLS, CSRF or optimistic concurrency rules
were relaxed. Ephemeral staff accounts existed only in the disposable fixture.

## Exact proposed real changes

After explicit approval and a fresh conflict/mapping check:

1. Create the 14 approved source collections as Draft, or reuse explicitly approved
   matching existing IDs if the owner has created some since the snapshot.
2. Create **27 new Draft products, 112 variants, 94 media records/originals and their
   optimized derivatives**, plus source-defined options, tags and collection links.
   The API also creates missing source lookup values: currently one vendor,
   `The RIPPLERS CLOTHING`, and two product-type labels, `simple` and `variable`.
   These labels are not an inferred clothing taxonomy.
3. Record normal catalog audit events and an append-only import journal.
4. Create **no stock quantities, inventory movements, reservations, customer records
   or orders**, and publish nothing. The other 31 products remain held locally.

The original Active TEST ONLY product and the owner's duplicated Draft are protected
existing records. Both remain in the plan for reference. The Active TEST ONLY
record is flagged for owner review; no archival or overwrite is included. The real
snapshot has checkout disabled and no enabled shipping rates. Snapshot inspection
was read-only and was never used as the rehearsal database.

## Recovery and rollback

Before the real import, take verified PostgreSQL/Garage backups, preserve the reviewed
plan and cached image hashes, and choose a controlled import window. Back up
`.local/shopify-migration/import-journal.jsonl` alongside the plan: it is append-only
and records created IDs, source product/variant IDs, source SKU spelling and completed
media mappings. The per-run `import-results.json` is a summary, not the sole recovery
record. No cross-database/object-storage atomic transaction is claimed.

On failure, stop and inspect the journal and private partial Drafts. Do not change
source IDs to force another creation. Incomplete/conflicting reruns exit nonzero;
completed reruns preserve the existing product and owner edits. Automatic partial
repair or deletion is not implemented. Repair requires explicit review using target
IDs, original checksums, current If-Match versions and the existing admin workflows.

An owner-approved rollback should archive only confirmed newly imported IDs from
the journal; preserve existing products and all inventory/history. Review any newly
created collections and objects separately before deleting anything. Never use a
bucket-wide cleanup or automatically restore a whole database over later owner edits.

## Approval requested before any real execution

Review [the plan](approval-plan.json), [its SHA-256](plan-sha256.txt), and
[collection requests](collection-requests.json). If acceptable, explicitly approve
**the listed 27 source products as Drafts only**, the 14 Draft collection requests,
PKR prices, source photo rights, nullable SKUs and the documented SKU normalization,
with no existing-record overwrite, publication or inventory changes. This approval
does not include the held 31 products, checkout, shipping activation or deployment.

Category assignments, unknown weights and duplicate resolutions can be handled in
a later separately reviewed plan. A CSV is optional and is not a prerequisite for
approving the validated direct-import subset.

**Stopped for owner review. No real import has been authorized or executed.**
