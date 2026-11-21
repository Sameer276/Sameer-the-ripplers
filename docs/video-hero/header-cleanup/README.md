# Transparent hover and clean storefront links

Preview: https://localhost:7080/

Removed the homepage header rules that switched to white on hover and keyboard focus. The existing readability gradient and focus indicators remain. Scrolling still produces the solid sticky header; other routes retain their normal header. The mega-menu content panel remains white with dark text, while the header above it stays transparent.

Removed decorative arrow glyphs/icons from SHOP NOW, announcement links, homepage calls to action, category/collection cards and directories, desktop/mobile navigation links, submenu links, newsletter links, filters, related-products links and quick-view links. Search submit now uses a search icon so its icon-only button remains identifiable. Gallery previous/next controls, dropdown chevrons, quick-add plus and wishlist hearts are preserved. Links, destinations, forms, image dimensions and product data were not changed.

Verification:

- Storefront production build passed: 342.79 kB initial / 98.70 kB estimated transfer; existing 300 kB warning remains.
- Complete desktop/mobile catalog browser suite: **116 passed**; four checks skipped because they need the separate 500-product fixture.
- Foundation desktop/mobile suite: **26 passed**. Search submission, mobile drawer, keyboard navigation and existing browsing regressions pass.
- Live HTTPS browser confirms `background-color: rgba(0,0,0,0)` on both header hover and Bottoms hover/focus; no page errors. Submenu and mobile menu link text have no decorative arrows. [Recorded checks](verification.json).
- `git diff --check` passed. No backend code, business data, administrator credentials or deployment changes. The existing API was restarted because it had stopped.

Screenshots: [header hover](desktop-header-hover.png), [Bottoms submenu](desktop-bottoms.png), [mobile homepage](mobile-home.png), [mobile menu](mobile-menu.png).

Implementation changes are storefront-only: header CSS; decorative link markup in the home, cards, navigation, catalog, newsletter and overlay components; removal of now-unused icon imports from home/directory/card components; updated hover and arrow regressions in `tests/catalog-browser/video-hero.spec.ts`. Functional gallery and accordion icon dependencies were retained.
