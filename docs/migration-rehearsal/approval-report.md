# Shopify reconciliation and isolated migration rehearsal

**Superseded workflow:** the owner has chosen direct JSON migration without a CSV.
See [the current direct-import approval package](../direct-migration/README.md).
The CSV blocker below is historical and is not a requirement for that direct plan.

Prepared **16 November 2026, Asia/Karachi**. **Real import approval: blocked.**

## Required export is absent

No official Shopify CSV was present in `migration-input/` during this review.
Consequently there are **no final reconciled product/variant counts**, no verified
export price corrections, and no final collection/category approval. Previous
public discovery counts (**58 products / 175 variants / 14 collections**) remain
provisional. This report must not be used as approval to import those records.

Place exactly one official Shopify All Products UTF-8 CSV in
`migration-input/`, preserving quoted descriptions and row order, then run:

```powershell
& ./.tools/node/node-v24.22.2-win-x64/node.exe scripts/reconcile-shopify-export.mjs
```

[Current reconciliation status](reconciliation.json) explicitly records the
missing-input blocker. The command defaults to reports only and cannot import.
Its tested parser handles BOM, quoted commas, doubled quotes and multiline fields.
Exported fields take priority; exact handle + option combinations retain discovered
source IDs. Unknown/new identifiers remain null and require an authorized source
ID export instead of invented identities. Inventory quantities are ignored.

The reconciliation report identifies products absent from either source, missing
variants, price changes, blank/duplicate SKUs, unknown weights, missing descriptions
and images, and exported collection differences when a Collection column exists.
Standard Shopify product CSV generally lacks collection memberships. Without that
column the previously discovered memberships are preserved and explicitly marked
as unverified against the export; they are not replaced with empty memberships.

## Image verification

[Full per-file evidence](images.json) covers all **168 cached image responses**:

| Check | Result |
| --- | --- |
| SHA-256/length match and originals unchanged | 168 passed |
| Browser decode and current upload format/dimension/size limits | 168 passed |
| Formats | 133 JPEG, 35 PNG |
| Measured unique original bytes | 127,465,159 bytes (121.56 MiB) |
| Product image references | 169; one URL is referenced more than once |
| Planned per-product original storage | 127,933,278 bytes, before derivatives/backups |
| Width range | 853–3072 pixels |
| Height range | 1254–4608 pixels |
| Identical file groups | 8 |
| Source image/variant ID, position uniqueness and resolution inconsistencies | 0 |
| Integrity/decode failures or incompatible uploads | 0 |

No originals were recompressed or edited. A synthetic corrupt file was created
only for the isolated failure test and removed afterwards. Source photo-to-garment
and color identity still needs owner visual review; identifier consistency is not
proof that a photograph depicts the right garment. Duplicate files are reported,
not automatically merged or removed. The snapshot does not prove possession of
the photographer's original upload beyond the unmodified CDN responses.

Exact full-catalog WebP derivative storage has **not** been measured. Allow
additional capacity for derivatives, object versions and backups. The rehearsal
verified original-byte preservation and derivative-backed media on two actual
cached images, not a completed 169-reference catalog upload.

## Isolated API/Garage rehearsal

Command:

```powershell
& ./.tools/node/node-v24.22.2-win-x64/node.exe scripts/test-admin-browser.mjs --migration
```

The existing `PostgresFixture` creates a fresh `ripplers_test_<uuid>` PostgreSQL
database and an owned `test-<uuid>` Garage namespace. The existing fixture runner
creates ephemeral **fixture-only** staff credentials, passes them privately, and
cleans up the owned database and objects. It never seeds the real database or
uses the owner's credentials. Checkout/shipping activation is not part of this test.

The test executes the **actual prepared CLI importer** against the owned fixture
at `https://localhost:7443`, using trusted TLS, authentication, CSRF and If-Match.
The exception allowing that target is limited to explicit rehearsal mode; the
default real-import approval gates remain in place. No production security or
application limits were relaxed by this change.

The successful fixture product uses **2 size/color combinations and 2 cached source
images**, plus isolated category/collection records. Fixture SKUs, titles and
0.25 kg weights are synthetic test inputs and are never applied to the source plan.

Verified:

- Creation as Draft with exact variants, category and collection IDs.
- Media ordering, original SHA-256 preservation, and variant image assignment
  despite a different dictionary key order. This exposed and fixed an importer bug.
- Repeat import skips the completed product without duplicate records or version changes.
- Admin editing persists; a subsequent rerun does not overwrite the edited title.
- Public catalog and actual SSR product URLs both hide Draft products (404).
- Missing assets fail before creating a product, with unchanged product count.
- Stale If-Match updates fail with 412.
- A later corrupt upload leaves a private partial Draft with the successful images.
  Its rerun now returns `blocked-existing-incomplete` and a nonzero exit rather
  than implying success. No second product or automatic deletion is introduced.
- Variant stock arrays stay empty; no inventory balances are imported.

[Rehearsal evidence](rehearsal.json). Raw execution log:
`.local/migration-rehearsal-run.log`. **1 focused end-to-end rehearsal passed**.
**8 focused parser/mapping/safety tests passed**. The earlier first-product test
suites and Angular production builds were not repeated for these script-only changes.

This is a representative importer rehearsal, **not a reconciled full-catalog
rehearsal**. After the official export and mappings are approved, rehearse the final
complete plan in a fresh disposable fixture before authorizing a real import.

## Remaining business/source decisions

Pending official-export reconciliation, the earlier preview reports 54 blank SKUs,
53 unknown/zero source weights, 8 repeated SKU groups, one duplicate-title pair,
and 14 rate-limited metadata reads. These are historical discovery findings, not
new authoritative export results. Do not retry protected pages aggressively.

For the two **Premium Black Baggy Trouser** records, compare source IDs, variant
relationships and images; decide whether to retain distinct products or exclude
one. The importer must not auto-merge them. Supply distinct real SKU values for
the repeated groups and decide SKU values for blank records. Do not manufacture
weight values: supply verified weights with target-supported 0.01 kg precision.

The source's `simple`/`variable` labels are not garment categories. Approve real
category IDs and the 14 discovered collection memberships. Authorize any additional
read-only Shopify metafield/collection export needed for fabric, care, measurements,
size guides, SEO and private source identifiers. No customer/order export is needed.

## Expected real-database changes, currently zero

This session made **zero real application writes**. Original products, the owner's
duplicated draft, stock, customers, orders and administrator credentials were not
modified. The existing Active TEST ONLY product remains flagged in the original
preview for owner review; it has not been archived automatically.

If the final approved plan matches current public discovery, the provisional upper
scope is 58 new Draft products, 175 new variants and 169 media references, plus
approved taxonomy links/tags and normal catalog audit records. Duplicate exclusions
and official-export additions can change all of those counts. Categories/collections
must be mapped to approved existing target IDs; this importer does not create
taxonomy automatically. **No publication, inventory balances, reservations, real
orders, checkout activation or courier-rate activation is included.**

## Recovery and rollback

There is no single transaction spanning PostgreSQL and Garage across an entire
catalog. Existing API transactions and upload compensation protect each operation;
the rehearsal confirms that earlier successful steps can remain after a later failure.

Before a real import, take and verify the normal PostgreSQL and Garage backups,
record the exact reviewed plan/checksums and existing product IDs, and use a controlled
import window. Preserve the import journal (`.local/shopify-migration/import-results.json`).
On failure, stop, inspect recorded IDs and keep partial Drafts private. Do not rerun
with changed source identifiers or delete objects by bucket-wide wildcard. The tool
blocks incomplete reruns; reviewed per-product repair/resume remains a manual follow-up.

For an owner-approved rollback, archive only confirmed newly imported product IDs
from that journal, preserving all pre-existing products, stock and history. Asset
removal requires separate targeted review and the existing media-cleanup workflow.
Never restore the whole development database over concurrent owner edits as an
automatic response. A database restore requires a separately agreed outage and
coordinated object-storage recovery plan.

## Exact approval still required

Approval cannot be finalized until the CSV is reconciled, missing fields and
duplicate decisions are resolved, final IDs/mappings/images/PKR prices are reviewed,
and the complete final plan passes an isolated rehearsal.

The later explicit instruction should identify the reviewed plan file and checksum,
the exact source product IDs and target environment, and approve **creating new
Drafts only**, approved image rights and taxonomy links, while preserving existing
records and making no stock/publication/checkout/shipping changes. Plan approval
flags or rehearsal fixture approvals do not substitute for that instruction.

**Stopped for review. The official CSV is the current blocker.**
