# Mobile quick-add bottom sheet

Verified locally on 18 November 2026. Preview: https://localhost:7080/products.

## Behavior

- The shared product-card plus remains a small image-corner control. Unavailable cards retain their subtle availability text and show a gray, disabled plus. The same component serves catalog/category/collection/search grids, homepage product sections, recommendations and wishlist cards.
- Products with selectable options open the existing quick-view component as a bottom sheet below 768px; wider screens retain a centered dialog. The sheet shows the title, real PKR prices, configured colors, sizes, bounded quantity and Add to Bag.
- Available colors come from variants with positive prices and known, positive available quantities. Unavailable sizes/combinations are disabled. Unknown color hex values retain their source labels instead of fabricated colors.
- Each option group with multiple values requires an explicit customer choice. Switching an option invalidates confirmation of any other option whose value changes. A default/preselected variant cannot silently enable the purchase button.
- Stock is refreshed on opening and after selection. Missing variants in a fresh response become unavailable instead of falling back to stale availability. API failures disable Add to Bag; final cart/server validation remains authoritative.
- Direct add is limited to a single valid available variant with no selectable option groups. Its real variant ID is sent to the existing cart API.
- The bag count updates as soon as the cart accepts the item. The sheet shows confirmation, blocks another submission, then closes after 1.4 seconds. The card briefly shows a check and a mobile confirmation above the bottom navigation. Existing persistence is retained.
- The native dialog uses the browser top layer, focus trapping, Escape/backdrop dismissal, safe-area padding and reduced-motion support. Closing explicitly restores focus to the triggering plus. This fixes the focus loss caused by disabling the trigger during its asynchronous stock check.

## Important live-catalog status

A read-only public API check found **59 visible products and 0 currently purchasable products**. Their plus buttons are visible but disabled. Real inventory was not filled in or changed to demonstrate this feature. Configure and approve actual stock through the existing admin before those products can be purchased.

All available/default/multi-variant examples below are isolated **TEST ONLY** fixtures. They were never inserted into the real development catalog.

## Evidence

- [390px bottom sheet](mobile-390.png): explicit size selection, disabled unavailable size, price and configured color label. Keyboard focus outlines remain visible.
- [Multi-variant sheet](multi-variant-mobile.png): actual fixture size/color selection and variant-specific price/stock.
- [Mobile success](success-mobile.png), [Desktop success](success-desktop.png): confirmation before automatic close.

## Verification

- Storefront production build passed: initial **340.05kB**, estimated transfer **97.37kB**. Initial raw size remains unchanged from the preceding mobile redesign.
- Admin production build passed: initial **305.28kB**, estimated transfer **85.72kB**. Existing 300kB bundle warnings remain; no new Lighthouse result is claimed.
- Shopping browser suite: **10 passed**, covering desktop/mobile bottom-sheet behavior at 320, 390 and 430px, direct default-variant add, valid multi-variant selection, disabled unavailable combinations, stale/missing stock refusal, immediate bag count, visible confirmation, Escape/focus restoration, scroll unlocking, cart refresh persistence and existing isolated order/inventory recovery.
- Catalog desktop/mobile suite: **96 passed, 4 existing stress-fixture cases skipped**.
- Foundation desktop/mobile suite: **26 passed**, including SSR/hydration, navigation, security and failure states.
- **132 unique passing browser cases** in total. The 10 shopping cases were rerun after adding screenshot/immediate-count assertions and passed again; those repeats are not counted twice.
- Axe WCAG 2 A/AA and 2.1 AA checks passed with the bottom sheet open. No horizontal overflow at the three tested sheet widths; the panel ends at the viewport bottom and stays above the inert bottom navigation.
- Initial new sheet tests found the focus-restoration defect; it was fixed in the shared quick-add control and the full regression pass succeeded. Tests were not relaxed to accept lost focus.
- Browser fixtures use disposable PostgreSQL databases and owned Garage objects, cleaned by the runner. No standalone backend suite was rerun because no backend code/schema changed.

## Changed files for this request

- `apps/storefront/src/app/catalog/card-quick-add.ts`: option-aware entry path, confirmation, timer cleanup and focus restoration.
- `apps/storefront/src/app/catalog/quick-view.ts`: responsive sheet variant, reuse of the selector, success/close coordination.
- `apps/storefront/src/app/catalog/product-selection.ts` and `.scss`: optional quick-add mode, explicit option confirmation, availability guards and compact styling. Standard full product-page purchasing remains supported.
- `apps/storefront/src/app/ui/modal.ts`: reusable responsive bottom-sheet presentation.
- `tests/shopping-browser/quick-add-sheet.spec.ts`: new targeted regressions.
- `tests/shopping-browser/shopping.spec.ts`: updated option-selection workflow, immediate count/confirmation assertions and retained cart/order checks.

Earlier mobile-design changes in the working tree were preserved. No real products, stock quantities, customer records, administrator credentials, backend inventory/reservation rules, shipping rates or checkout activation were changed. No deployment was performed.

## Visible-plus follow-up

At the owner's request, unavailable mobile cards now retain a small gray disabled plus instead of hiding it. Enabled purchasing behavior and stock guards are unchanged. The title states "Currently unavailable" and the existing text remains beneath the card. [Actual development storefront screenshot](visible-disabled-plus-390.png). Storefront production build passed; targeted mobile-layout and shopping browser regressions cover the visible disabled control and confirm it cannot open a purchase panel.

## Smaller mobile controls

The owner requested smaller Outfitters-inspired image controls. The visible heart background is now 24px with a 14px icon; the plus background is 20px with a 12px icon. Both retain transparent 40px tap targets. Desktop controls, disabled stock guards and the quick-add sheet behavior are unchanged. [Actual mobile screenshot](small-controls-390.png).
