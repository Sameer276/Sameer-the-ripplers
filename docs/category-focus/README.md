# Homepage category focus interaction

Preview: https://localhost:7080/#categories

The existing **Shop by category** row now keeps the hovered category sharp while softening the other category images using `blur(1.5px) opacity(.45)`. Leaving the cards restores all images to normal. Keyboard focus produces the same emphasis and takes priority over mouse hover. Captions remain sharp and readable, and the focused link has a visible outline.

The effect runs only for devices reporting a fine pointer and hover support. Touch devices retain the ordinary card appearance and navigate on the first tap. Reduced-motion preferences disable the short transition. This uses CSS custom properties and `:has`, with no added JavaScript or dependency; browsers without selector support retain normal functional category links.

Category placement, grid columns/gaps, 3:4 media dimensions, image URLs, responsive sizing, lazy loading and link destinations are unchanged. Product grids, collection cards, header, hero video, backend and business data were not changed by this task.

## Evidence

- [Normal live desktop row](live-normal-1440.png)
- [Hovered live desktop row](live-hover-1440.png)
- [Keyboard-focused live row](live-keyboard-1440.png)
- [Normal mobile row](live-normal-390.png)
- [Live filter and dimension measurements](live-checks.json)
- [Three-photo isolated fixture, normal](normal-desktop.png)
- [Three-photo isolated fixture, hovered](hover-desktop.png)

Live measurements verify the active image has `filter: none`, siblings have `blur(1.5px) opacity(0.45)`, and every image restores to `none` after leaving. Desktop frames stay 456 x 608 and mobile frames stay 189 x 252 at the captured viewports. No page errors or horizontal overflow were observed.

**Existing catalog limitation:** read-only public queries show Shop all has 58 products, but Pants and T-Shirts currently have zero associated published products. Those two cards therefore keep their existing placeholders. To get photographic cards there, assign appropriate existing products to those categories in Admin → Products and ensure they have published images. No products were reassigned automatically and no competitor photos or invented categories were added.

## Implementation and checks

- `apps/storefront/src/app/home/home.scss`: sibling hover/focus rules scoped to the category row.
- `apps/storefront/src/app/ui/cards.ts`: category media filter hook, focus outline and reduced-motion transition rule.
- `tests/catalog-browser/category-focus.spec.ts`: hover, keyboard priority, reset, touch navigation, unchanged dimensions, unaffected product cards and reduced motion.
- Storefront production build passed: 342.79 kB initial / 98.70 kB estimated transfer. Existing 300 kB bundle warning remains; no budget was relaxed.
- The four new desktop/mobile checks pass. Their photographic UI fixture uses an existing imaged product from the disposable PostgreSQL catalog. Initial fixture attempts incorrectly assumed the newest product had a photo; the fixture now supplies a real imaged result without inventing product or stock values.
- Final complete desktop/mobile catalog suite: **122 passed**, four skipped checks require the separate 500-product fixture. The new checks pass alongside existing navigation, gallery, filtering, wishlist, swatch, cart and accessibility regressions.
- `git diff --check` passed. No backend tests were rerun because backend code is unchanged. No Lighthouse score or performance improvement is claimed for this CSS interaction.

Earlier workspace changes were preserved. No deployment, checkout activation, inventory changes, credential changes or business-data edits occurred.
