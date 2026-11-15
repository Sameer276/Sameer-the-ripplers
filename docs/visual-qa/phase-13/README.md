# Phase 13 browser evidence

For the **15 November performance follow-up**, see
[updated evidence](../performance-correction/README.md) and
[results](../../phase-13-performance-correction.md). These Phase 13 captures are
preserved as historical evidence.

Captured 13 November 2026 (Asia/Karachi) by the existing Edge/Playwright admin
fixture, in separate desktop/mobile projects. These are real browser screenshots,
not design mockups. TEST ONLY product facts, synthetic stock and conceptual image
fixtures lived in a disposable PostgreSQL/Garage namespace, which was cleaned up.
No real store product or owner credential was used or changed.

| View | Desktop | Mobile |
| --- | --- | --- |
| Product editor | [Capture](admin-product-editor-desktop.png) | [Capture](admin-product-editor-mobile.png) |
| Variant editor | [Capture](admin-variant-desktop.png) | [Capture](admin-variant-mobile.png) |
| Collection ordering | [Capture](admin-collection-order-desktop.png) | [Capture](admin-collection-order-mobile.png) |
| Public product | [Capture](storefront-product-desktop.png) | [Capture](storefront-product-mobile.png) |
| Public collection | [Capture](storefront-collection-desktop.png) | [Capture](storefront-collection-mobile.png) |

The editor captures show the upper workspace; the variant captures show its
individual option/price/inventory controls. Product/collection captures are full
page. A visible focus outline in the gallery is intentional keyboard-accessibility
evidence. Existing logo, campaign and image placeholders remain labeled pending
owner-approved assets; fixture photography does not represent saleable clothing.

Source: `tests/admin-browser/catalog-polish.spec.ts`. Supplementary whole-application
responsive/axe evidence is in `.local/phase13-visual/` (140 states at four widths).
See [results](../../phase-13-results.md) for the measurements and limitations.
