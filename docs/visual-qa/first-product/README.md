# First-product workflow browser evidence

Captured **15 November 2026, Asia/Karachi** in real Edge/Playwright desktop and
mobile sessions. These are screenshots of disposable TEST ONLY PostgreSQL/Garage
fixtures, not approved merchandise or photographs of real garments. The real
catalog, owner account and customer records were not used for these mutations.

| View | Desktop | Mobile |
| --- | --- | --- |
| Private saved-data preview | [Capture](private-preview-desktop.png) | [Capture](private-preview-mobile.png) |
| Saved product editor | [Capture](admin-product-editor-desktop.png) | [Capture](admin-product-editor-mobile.png) |
| Individual variants | [Capture](admin-variant-desktop.png) | [Capture](admin-variant-mobile.png) |
| Published fixture product | [Capture](storefront-product-desktop.png) | [Capture](storefront-product-mobile.png) |

The native preview dialog scrolls independently; captures show its upper portion.
Its variant table, literal-text rendering, private image decoding, keyboard
closure and focus restoration are also asserted by browser tests. The dialog
reviews saved data; it is not a replica of the public product layout.

Sources: `tests/admin-browser/catalog-polish.spec.ts` and
`tests/admin-browser/product-preview.spec.ts`. Complete responsive journey captures
and raw axe checks are in `.local/first-product-visual/`; summary checks are linked
from [the verification report](../../first-product-verification.md).

Earlier Phase 12/13/shipping captures have been preserved in their original folders.
Do not use fixture prices, stock or conceptual textile illustrations as real
product facts or photography. See [manual entry instructions](../../phase-13-first-product.md).
