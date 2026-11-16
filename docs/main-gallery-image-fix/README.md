# Main product gallery fill

Preview: [Premium White Polo](https://localhost:7080/products/premium-white-polo).

The main gallery still had an explicit `fit="contain"` binding from the earlier redesign. It produced the top/bottom bands visible in the reported screenshot. That override is removed: the primary image now uses the shared centered cover behavior and fills its 3:4 frame without stretching. Responsive size hints account for cover cropping so the existing image infrastructure selects sufficient source pixels.

The frame dimensions/layout, thumbnails, image selection, swipe and zoom are retained. Cover may crop source edges; opening zoom still shows the original photograph. No image files, database records, backend APIs, prices, inventory or checkout settings were changed.

- [Before desktop](before-desktop.png)
- [After desktop](after-desktop.png)
- [After mobile](after-mobile.png)
- [Real page measurements](measurements.json)

The real polo page measures 811.19 × 1081.58px for both frame and image on the 1440px desktop viewport, and 390 × 520px on mobile. There are no console errors or horizontal overflow in those captures.

Verification: storefront production build passed; **72 catalog/product browser checks passed**, with four intentional large-catalog-only skips. New checks exercise both gallery images at 1920, 1440, 1024, 768 and 390px, confirm filled frames and centered cover fit, eager/high-priority primary images, zoom/focus restoration, and SSR without JavaScript. Existing swipe, gallery navigation, recommendations, wishlist and hydration regressions also pass. The existing 336.13kB initial-bundle budget warning remains; no new performance score is claimed.

Changed for this follow-up: `apps/storefront/src/app/catalog/product.html`, `apps/storefront/src/app/catalog/product.ts`, and `tests/catalog-browser/main-gallery-layout.spec.ts`. Previous working-tree changes are preserved. Nothing was deployed.
