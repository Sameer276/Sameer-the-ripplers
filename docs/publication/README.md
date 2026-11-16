# Imported catalog publication — local Development only

Verified 16 November 2026 (Asia/Karachi). The owner authorized publication to the
existing local storefront. No deployment or change to theripplers.store occurred.

## Results

| Check | Result |
| --- | --- |
| Imported products published | **58 / 58**, none blocked |
| Variants preserved | **175 / 175**; original target IDs, product associations, prices, SKUs and nullable weights unchanged |
| Imported collections visible | **14 / 14**, Active and featured |
| Accessible product image records | **169 / 169**, representing 168 unique source URLs |
| New inventory quantities / real orders | **0 / 0** |
| Checkout | Disabled |

All product names, descriptions, media ordering, prices, sizes, colors and original
collection relationships were preserved. Original images were not replaced.
All 58 retain their Needs Review tags in administration. Internal migration tags
are excluded from public product metadata.

The general listing also includes the owner's pre-existing Active TEST ONLY
product, which was preserved for owner review. The duplicated draft remains Draft.
The new **Shop all** category links exactly the 58 imports, making them discoverable
through category navigation without guessing clothing classifications. Existing
category assignments were preserved. `grey-panel-polo` has no source collection
assignment; it remains accessible through the product listing and Shop all.
Homepage New arrivals and Featured collections now use the published catalog.
Best sellers remain empty where there is no actual order-based ranking.

## Display and purchase requirements

Publication requires an active variant and positive PKR prices. Missing merchant
SKUs, shipping weights and inventory configuration do not prevent display.
Purchasing still requires a valid available variant and real stock; physical
variants without shipping weight are unavailable even if stock is later added.
Cart and checkout validation remain enforced server-side.

All 175 imported variants currently remain unavailable because stock has not been
configured. No zero quantity was invented as a substitute for unknown stock.
There are 53 missing weights and 85 null target merchant SKUs (original blanks
and duplicate-SKU normalization); original source values remain in migration
metadata. Administrators must review these and configure actual stock before sale.

## Open the existing application

- Storefront: https://localhost:7080/
- Product listing: https://localhost:7080/products
- Imported catalog category: https://localhost:7080/categories/shop-all
- Collections: https://localhost:7080/collections
- Example collection: https://localhost:7080/collections/baggy-trousers
- Example product: https://localhost:7080/products/premium-grey-trouser
- Admin products: https://localhost:7080/admin/products

The local API and storefront services must remain running. This is the normal
application origin, not a separate preview website.

## Verification and screenshots

- Backend integration suite: **166 passed**, zero failures.
- Catalog browser regression suite: **34 passed**, desktop and mobile.
- Isolated all-58 migration/publication browser regression: **1 passed** (2.6 min),
  including repeat-import protection, draft editing, display publication with
  unavailable variants, and unpublishing. Disposable database and owned storage
  objects were cleaned up. The runner logged harmless Node color-environment
  warnings; Playwright recorded a passed run with no failed tests.
- Normal local-store browser verification: **12 page/viewport combinations**, all
  HTTP 200, no horizontal overflow, no broken visible images, no page errors.
- Public API read-back: all 58 product titles, variant combinations and prices
  matched the import plan; all 14 collection endpoints loaded; all 169 media
  responses were successful and nonempty. One optimized image URL per media record
  was fetched; original-image checksums had already been verified during import.
- Product Add to bag remained disabled for the unconfigured imported variants.
- Read-only preservation snapshots matched for existing non-imported products,
  media, inventory, accounts, customers, orders, shipping and checkout settings.
- No frontend implementation changed during publication; no new Lighthouse claim
  or repeated Angular production build is made by this report.

Machine-readable normal-store results: [verification.json](verification.json).
Preservation checks: [preservation.json](preservation.json).

| Page | Desktop | Mobile |
| --- | --- | --- |
| Homepage | [Screenshot](screenshots/desktop-home.png) | [Screenshot](screenshots/mobile-home.png) |
| Product listing | [Screenshot](screenshots/desktop-listing.png) | [Screenshot](screenshots/mobile-listing.png) |
| Shop all category | [Screenshot](screenshots/desktop-category.png) | [Screenshot](screenshots/mobile-category.png) |
| Collections | [Screenshot](screenshots/desktop-collections.png) | [Screenshot](screenshots/mobile-collections.png) |
| Collection details | [Screenshot](screenshots/desktop-collection.png) | [Screenshot](screenshots/mobile-collection.png) |
| Product details | [Screenshot](screenshots/desktop-product.png) | [Screenshot](screenshots/mobile-product.png) |

Screenshots were captured in Edge on the actual local storefront and visually
inspected at desktop/mobile sizes. Existing hero, campaign, category and collection
artwork placeholders and preview wording remain; product photography is real
imported media. Unapproved policies and contact details remain unpublished.

## Safety and recovery

Immediately before publication, PostgreSQL backup was restored and verified in a
temporary recovery database (60 products, one user, zero orders):

`C:\Projects\the-ripplers\.local\catalog-backups\before-all58-098981df174f45c596b3d464b077a2c4.dump`

The local-only offline publication command checks Development environment, local
database identity, source IDs, all product titles, variant counts, prices and
media counts before making transactional status/category/collection changes.
There is no new public publication endpoint. Existing admin credentials, customer
data, inventory and provisional shipping rates were unchanged.

To reverse visibility, unpublish the imported products and collections through
the existing administration controls. Do not restore an old full database backup
over newer customer or catalog changes without a separately reviewed recovery plan.
