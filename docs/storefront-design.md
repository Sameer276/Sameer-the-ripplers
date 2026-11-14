# Storefront design — Phases 3 and 4

Phase 4 preserves this visual foundation and connects it to the real public
catalog. Current routes, API/cache behavior and verification are documented in
[Phase 4 results](phase-4-results.md) and the [catalog contract](catalog-api.md).

## Reference inspection

The reference [Kottonfruit](https://www.kottonfruit.com/) was inspected in rendered
Edge at 1440×1000 and 390×844, including the homepage, navigation hover/dropdown,
mobile drawer, product grid and footer. Earlier Phase 1 research also sampled its
collection, product and empty-cart routes. Research captures are local and ignored
under `.local/reference-phase3`; none are application assets.

The desktop reference uses stacked announcements/promotions, a centered logo with
utilities on either side, a separate centered navigation row, a tall photographic
hero, portrait product cards, collection/editorial sections and a dark footer.
Its sampled Shop dropdown is compact (about 250px), rather than a full-width mega
menu. Hover underlines and chevron changes provide feedback. Mobile uses a slim
header, left drawer, two-column merchandise grid and fixed bottom utilities.
Footer sections can collapse on mobile. Typography is geometric sans-serif with
generous image space and restrained headings. Custom font aliases were visible;
the licensed font assets were not copied.

## Implemented interpretation

The Ripplers follows that centered-header, image-led, portrait-card and dark-footer
language with original copy, a warm cream/forest palette and system typography.
Spacing is fluid with bounded 1440px containers, four homepage product columns on
desktop and two on mobile. Catalog listings use three desktop columns beside
filters, four at wide sizes, and two on mobile. Navigation collapses at 760px;
the footer stacks at 700px.
No external fonts, animation libraries, tracking or reference assets are loaded.

The single announcement contains factual Pakistan/PKR/COD and preview information.
The hero and editorial panel use one original generated textile study, explicitly
labeled a campaign placeholder. Categories/collections and products missing
photography use labeled image placeholders. Names, prices, stock and valid discounts
come from the catalog API; empty sections show empty states. Reviews are not invented.
This remains a store preview,
with `noindex, nofollow`, until approved business content is published.

Differences are deliberate: a full-width accessible mega menu satisfies the Phase 3
request despite the reference's compact dropdown; one factual notice replaces its
multiple sales bars; original conceptual imagery replaces real campaign/product
photos; no customer reviews, UGC videos, countdowns, unapproved sales or delivery
promises are invented. The hero is an editorial first look, not a product promotion.

## Components and state

Standalone OnPush components live in `apps/storefront/src/app/ui`:

- `Button`: consistent dark/light/outline treatment and focusable native elements.
- `ProductCard`, `CategoryCard`, `CollectionCard`: reusable responsive media/card
  layouts connected to typed catalog DTOs, with explicit empty/image states. No
  production fixture data is supplied to them.
- `StoreBadge`, `Icon`, `ImageFrame`: small native primitives; responsive WebP
  sources, dimensions, descriptive alt text and high-priority hero loading.
- `StoreNavigation`: desktop hover/click/keyboard mega menu and mobile drawer links.
- `Modal`: native dialog, backdrop dismissal, Escape, explicit Tab/Shift+Tab focus
  cycling, focus restoration and background scroll locking.
- `Skeleton`, `EmptyState`: bounded loading and recoverable unavailable states.
- `StoreFooter`, `StoreOverlay`: shared information and utility controls.

Storefront `--sf-*` tokens extend the shared base without modifying admin tokens.
Global reduced-motion settings disable transitions and skeleton animation. Use
native controls before introducing UI dependencies. Escape and keyboard focus are
covered by browser tests; Lighthouse's sampled accessibility score is 100, not a
claim of full manual screen-reader or WCAG certification.

`StoreState` requests `/api/v1/store` after hydration. `CatalogApi` reads the real
public catalog during SSR and transfers each public response once for hydration.
Listing/details, query state, error recovery, taxonomy and homepage sections share
that contract. PostgreSQL remains authoritative; see the catalog documentation for
validation, media publication, availability and Redis invalidation rules.
`OverlayState` coordinates utility dialogs without coupling lazy routes to App.

## Routes and navigation

`/`, `/products`, `/products/:slug`, `/search`, category and collection directories/
slug routes are lazy features with SSR and hydration/event replay.
Homepage navigation uses real section fragments: `#categories`, `#new-arrivals`,
`#featured-collections`, `#best-sellers` and `#newsletter`. Card/collection links
lead to their actual category, collection or product listing/detail. Header utilities open labeled overlays. Mobile
navigation is available from the hamburger and fixed bottom bar. Unknown routes
render the existing page-not-found view.

Search opens backend results. Wishlist saves up to 48 slugs locally to the browser,
and revalidates products through the public API. Account and bag retain explicit
future states. Newsletter collects no email address. Information controls identify
unapproved content. There is no fake sign-in, cart, checkout, purchase or policy.

Phase 4 implements URL-backed filters/sorting/pagination, gallery/zoom, real variant
selection, quick view and product SEO. Catalog administration/media uploads remain
Phase 5 work; cart/checkout and account-synchronized wishlist remain later phases.

## Performance and deployment

SSR host validation explicitly allows loopback and operator-configured exact
`STOREFRONT_ALLOWED_HOSTS`; arbitrary hosts receive 400. `X-Forwarded-*` headers
are not trusted. An upstream proxy must preserve an allowed Host and strip those
headers, or undergo a separate trust-boundary review before configuration changes.

Express compression serves HTML/JS/CSS with negotiated encoding. Hashed JS/CSS
cache immutably for one year, image placeholders for one day, and SSR HTML uses
`no-cache`. Public bootstrap is `no-store`; no private API/cookies are proxied.
The hero is eager/high priority with `srcset`; editorial imagery is lazy. Overlays
are deferred until first use. Navigation/footer HTML is server rendered while its
JavaScript hydrates on interaction/visibility. See [current measurements](phase-4-results.md).

Actual logo, photography, catalog taxonomy, campaign copy, contact details and
policies still require approval. Replace placeholders through the planned catalog
and content features, without treating the current slots as business records.
