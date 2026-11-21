# Product color swatches

Storefront example: https://localhost:7080/products/premium-white-polo

Admin: https://localhost:7080/admin/products — open a product and find **Color swatches** below Variants.

## What changed

Product details and quick-view/quick-add share the same selection component. It now renders 22 x 22 pixel color squares without letter abbreviations, the full selected color name above the choices, and a thin underline below the selected square. This also applies when a product has exactly one color. Buttons retain at least 44-pixel touch targets, accessible labels/pressed state, keyboard focus and hover labels. Variant selection, unavailable sizes, prices, wishlist and cart validation are unchanged.

The original issue had two causes: imported colors such as White had a null `ColorValue`, and the old selection template rendered the first two letters whenever that field was missing. The database/public API already supported a nullable six-digit color value, but the admin save contract and editor did not expose it.

The admin now provides a color picker and hex input per color name. The authenticated API reads and writes the existing `ProductOptionValue.ColorValue`; no schema migration or duplicate color entities are needed. Only Color/Colour option values can have swatches. Hex codes must be `#` plus six hexadecimal digits; unknown option-value keys and CSS/URL strings are rejected. Existing authorization, CSRF and optimistic concurrency checks remain.

Configured merchant hex values take priority. A shared SSR-safe helper provides standard named-color display fallbacks for familiar names such as White, Green, Blue, Purple, Sky Blue and Light Grey. These are presentation defaults, not automatic assignments to product records. Unknown custom names are not guessed: the product selector shows a neutral checker pattern with the full name, and admin shows **Swatch not configured** until a shade is selected. Catalog grid swatches also use the shared named-color fallback.

Omitting `colorValues` in older API clients preserves existing values. Supplying a named entry with `null` clears that configured shade. Partial dictionaries update only their named values. Saving only a shade does not require regenerating combinations and preserves variant identifiers and stock. Duplicating a product preserves its swatch mappings. Public catalog colors refresh through the existing catalog revision/cache mechanism.

## How to configure shades

1. Open the product in Admin → Products.
2. Add color names in **Colors** and use **Generate combinations** only if names/options changed. Existing stocked combinations remain subject to the existing inventory rules.
3. In **Color swatches**, pick the actual shade or enter its six-digit hex code. Custom names such as Indigo Blue need an explicit shade rather than an invented approximation.
4. Click **Save changes** (or **Save draft**). A shade-only edit does not need variant regeneration.
5. **Use color name** clears the custom hex and uses the standard named fallback where recognized; unknown names remain unconfigured.

No existing real products, color records, prices, inventory, customer data or credentials were changed during implementation. The actual White Polo was inspected read-only; it now displays a white square through the named fallback.

## Verification

| Check | Result |
| --- | --- |
| Backend Release build | Passed; zero warnings/errors |
| Complete PostgreSQL backend tests | 170 passed |
| Complete desktop/mobile catalog browser suite | 118 passed; four separate 500-product fixture checks skipped |
| Admin swatch and existing create/upload/publish/edit workflow | Four desktop/mobile tests passed |
| Both Angular production builds | Passed; existing 300 kB warnings remain |
| Storefront initial bundle | 342.79 kB / 98.72 kB estimated transfer |
| Admin initial bundle | 305.28 kB / 85.71 kB estimated transfer |
| Live White Polo, desktop/mobile | Name White; 22 x 22 white square; empty swatch text; 22-pixel selected underline; no browser errors |
| Whitespace check | `git diff --check` passed |

Backend tests cover valid shade persistence, partial updates, older clients, explicit clearing, duplication, public API/cache refresh, invalid values and unchanged variant IDs/inventory. Browser tests cover named-color fallback, custom configured shades, multi-color variant selection and unavailable stock, single-color selection, invalid hex UI validation, save/reload, and existing admin product workflows. Automated data lives only in disposable PostgreSQL/Garage fixtures and is cleaned up by the existing runners. No real inventory was invented and no real orders were created.

Screenshots: [actual White Polo desktop](real-white-polo-1440.png), [actual White Polo mobile](real-white-polo-390.png), [admin picker desktop](admin-desktop.png), [admin picker mobile](admin-mobile.png). Admin screenshots use isolated test products, not real business edits. [Live computed swatch checks](live-checks.json).

## Files

- Shared color fallback: `packages/ui/src/color.ts` and its export.
- Storefront: `catalog/product-selection.ts`, `.scss`, and `ui/color-swatches.ts`.
- Admin: `catalog/api.ts`, `editor.ts`, `editor.html`, `editor.scss`.
- API: `AdminCatalogContracts.cs`, `AdminCatalogService.cs`.
- Tests: `ColorSwatchTests.cs`, `admin-browser/color-swatches.spec.ts`, `catalog-browser/product-polish.spec.ts`.

No deployment, checkout activation, shipping-rate activation or credential changes. Lighthouse was not rerun; no new performance score is claimed. Screenshots and browser checks use Edge desktop/mobile emulation, not physical phones.
