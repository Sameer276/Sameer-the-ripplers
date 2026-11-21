# Transparent homepage navigation and fullscreen hero

Local preview: https://localhost:7080/

The homepage header and its desktop menu now sit over the video rather than taking a separate white row above it. Logo, menu links and icons are white at the top of the homepage. A top-only dark gradient keeps them readable over light footage; it does not blur, duplicate or modify the video. The header becomes white with dark text after 24 pixels of scrolling or while a search/cart/menu overlay is open. Hover and keyboard focus now keep it transparent, following the latest request. The existing sticky positioning is retained. [Latest arrow cleanup and screenshots](../header-cleanup/README.md).

Header overlap is applied only to the home route, including its query/fragment variations. Other routes retain the regular header and normal document flow. The homepage masthead spans the viewport with modest side padding. Existing menu contents, mega-menu interaction, search, shopping bag, account and mobile drawer are preserved.

The media occupies `100svh - 32px` on desktop/tablet, leaving the existing announcement bar above it. On mobile it occupies `100svh - 52px - safe-area-inset-bottom`, leaving the existing fixed bottom navigation accessible. A 420-pixel minimum protects short viewports. SHOP NOW is over the video near the lower center; the separate white action strip is gone. New Arrivals follows the hero directly.

There is still one sharp video, no blurred side panels, no duplicate portrait layer and no pause button, as requested previously. Original video assets were not changed in this update. `cover` fills the new viewport-sized frame proportionally, retaining the existing portrait-source cropping tradeoff. Reduced motion, data saver and failed media retain the poster. The header gradient stays with the sticky header even without JavaScript so navigation retains contrast after scrolling.

## Screenshots and dimensions

| Viewport | Actual hero media | Screenshot |
| --- | --- | --- |
| 1920 x 1080 | 1920 x 1048, beginning at y=32 | [Desktop](home-1920.png) |
| 1440 x 900 | 1440 x 868, beginning at y=32 | [Desktop](home-1440.png) |
| 768 x 1024 | 768 x 992, beginning at y=32 | [Tablet](home-768.png) |
| 390 x 844 | 390 x 792, beginning at y=0 | [Mobile](home-390.png) |
| 360 x 800 | 360 x 748, beginning at y=0 | [Mobile](home-360.png) |

[Solid header after scrolling](scrolled-1440.png). [Previous separate header and shorter hero](../single-video/home-1440-8.png). Captures use the same eight-second scene for comparison; browser playback was verified before pausing for screenshots. These are real browser screenshots, not mockups. [Measurements](measurements.json) include computed transparent header background, overlap coordinates, CTA position, no horizontal overflow and no console/page errors.

## Implementation and validation

- `apps/storefront/src/app/app.ts`: home-route state, transparent header class, passive/rAF scroll listener and cleanup.
- `apps/storefront/src/app/store-shell.scss`: homepage-only overlap, full-width masthead, readable transparent/solid/focus/hover states, and header gradient.
- `apps/storefront/src/app/ui/navigation.scss`: main links inherit header color; mega menus retain dark text on white.
- `apps/storefront/src/app/home/video-hero.scss`: reserved viewport height, responsive media fill and SHOP NOW overlay.
- `tests/catalog-browser/video-hero.spec.ts`: fullscreen geometry, header overlap, solid scrolled state, desktop menu, route isolation, keyboard/axe checks and no-JavaScript contrast regression.

Storefront production build passed. Initial bundle: 343.53 kB / 98.80 kB estimated transfer (previous 340.05 kB / 97.36 kB). Existing 300 kB warning budget was not increased. No animation library or other dependency was added. Full desktop/mobile catalog and foundation suites are recorded in the final verification results below. Browser tests use isolated PostgreSQL fixture data; real products, inventory and accounts were not changed.

No backend, checkout, shipping, admin or product-grid changes. No deployment. Lighthouse was not rerun for this layout change; earlier scores are not measurements of the current header/hero layout. Browser evidence uses Edge desktop and mobile emulation, not physical phones.

Final verification: complete catalog suite **114 passed**, four skipped checks require the separate 500-product fixture; foundation suite **26 passed**. The final production build and `git diff --check` passed. Both browser suites include desktop and mobile projects; screenshots and layout measurements were refreshed after the final header contrast adjustment.
