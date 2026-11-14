# Phase 3 — premium storefront review

Phase 3 is implemented and stopped for owner review. Phase 4 has not started.
The approved Angular/ASP.NET Core/PostgreSQL stack is retained. No backend domain,
database migration, admin screen or real catalog record was changed for this phase.

## Preview and navigation

The production SSR storefront is running at **http://localhost:4200**.
Collections preview: **http://localhost:4200/collections**.
The existing admin shell remains at **http://localhost:4201**; development API
documentation is the OpenAPI JSON at **https://localhost:7080/openapi/v1.json**.

Use the desktop navigation to jump to New arrivals, Best sellers and Keep in touch.
Hover Shop the preview, or focus it and press Enter, to open the mega menu. Escape
closes it. Category/collection cards and Collections lead to `/collections`.
On mobile, use the hamburger drawer or the fixed bottom navigation. Search,
wishlist, account and shopping bag open accessible overlays; Escape or their close
button dismisses them and restores focus. Footer information controls open clearly
labeled content placeholders. Newsletter collects no personal information.

To restart the same production preview, stop the old storefront process first,
then run from VS Code PowerShell in the repository root:

```powershell
npm.cmd run build:storefront
$env:PORT = '4200'
$env:API_ORIGIN = 'http://127.0.0.1:5080'
npm.cmd run serve:ssr
```

Start the API separately using `scripts/start-api.ps1` if needed; normal development
commands and dependency setup remain in [README](../README.md). The preview already
uses the real public bootstrap through a same-origin proxy. No credentials are
needed to inspect the storefront.

## Completed features

- Factual announcement, sticky centered text identity, desktop mega menu, mobile
  drawer, search interface, wishlist/account/bag controls and mobile bottom bar.
- Responsive editorial hero, category layout, New arrivals, Best sellers,
  featured collections, promotional/editorial panel, newsletter section and footer.
- Reusable buttons, cards, badges, icons, navigation, dialogs, loading skeletons,
  empty states and responsive image containers. Storefront-specific tokens preserve
  the separate admin design. Reduced motion and keyboard interaction are supported.
- Original high-quality textile placeholder imagery with local WebP derivatives,
  fixed dimensions, responsive sources, priority hero and lazy editorial image.
- SSR and hydration with event replay; lazy routes and deferred utility overlays.
  Corrected SSR host validation, negotiated response compression, explicit cache
  headers, accessible names/contrast and dialog focus behavior during verification.
- Real `/api/v1/store` integration with shared loading/error/retry state. No fake
  in-memory persistence, product fixture records or unnecessary schema changes.

The visual reference was successfully inspected in desktop/mobile Edge, including
menus and footer. [Design notes](storefront-design.md) document the observations.
The overall centered-header, photographic-hero, portrait-grid and dark-footer
language follows [Kottonfruit](https://www.kottonfruit.com/). The Ripplers uses its
own provisional colors, copy and conceptual image. Its requested full-width mega
menu differs from the reference's compact dropdown. Multiple sales bars, real
campaigns, sale prices, reviews and UGC are omitted because no approved equivalents
exist. Asset/tool provenance: [material study](assets/material-study.md).

## Placeholders and later work

There is currently no public catalog API, despite the Phase 2 database models.
Product/category/collection slots therefore say placeholder or preview, with no
invented names, prices, stock or purchase actions. Collections has an honest empty
state and API recovery action. Best sellers do not claim sales history.

Search input works but cannot retrieve products yet. Wishlist/bag are explicit
empty states without persistence or checkout. The customer identity foundation is
not connected to the storefront account UI. Newsletter has no subscription endpoint
and stores no email. Logo, campaign/product photography, taxonomy, approved brand
story, policy/contact/social content and real products remain to be supplied.
Product details, filters, sorting, cart, payments, orders and content management
were not implemented. The site remains `noindex, nofollow` and is not ready for orders.

## Verification

| Check | Result |
| --- | --- |
| `npm.cmd run build` | Storefront and unchanged admin production builds pass |
| Backend Release build, no restore | Pass, zero warnings/errors |
| Existing backend integration suite | **30 passed**, zero skipped; real PostgreSQL |
| Playwright desktop/mobile suite | **20 passed** |
| Administrator-helper control-flow checks | **6 passed**; no real credentials or accounts used |
| Browser preview at 360, 390, 768, 1440px | No console/page errors or horizontal overflow; real store connection succeeds |
| SSR HTML | Hero heading, copy and high-priority image returned before JavaScript |
| Keyboard checks | Mega menu, drawer, search entry, Tab focus cycling, Escape and focus restoration pass |
| Live API | Liveness/readiness/bootstrap 200; TLS-validated OpenAPI and CSRF endpoints 200; anonymous admin status 401 |
| Dependencies | PostgreSQL, Redis and storage healthy; no application database data modified |
| Production npm dependency audit | Zero advisories with `--omit=dev` |

Backend tests retain their authentication, role revocation/authorization, CSRF,
inventory idempotency, last-unit contention, rollback and race coverage. No live
administrator login was performed and no account or credentials were provisioned.
That owner action remains documented in [admin access](admin-access.md).

Screenshots and full raw reports are local under `.local/phase3-preview`, including
`home-1440.png`, `home-390.png`, `menu-390.png`, `mega-1440.png`, search and Collections
captures. The portable result summary is [phase-3-metrics.json](verification/phase-3-metrics.json).

## Measured performance

Lighthouse **13.6.0**, installed Edge **157**, Windows, Intel i7-14700HX, production
SSR server, localhost. Each mobile trial used a fresh browser/cold cache, default
simulated mobile throttling (150ms RTT, 1,638.4Kbps throughput, 4x CPU), 412×823
viewport at device scale 1.75. No tests/builds ran concurrently with these trials.

| Metric | Mobile run 1 | Mobile run 2 | Mobile run 3 | Mobile median | Desktop preset |
| --- | --- | --- | --- | --- | --- |
| Performance | 98 | 98 | 98 | **98** | **100** |
| LCP | 2.315s | 2.306s | 2.307s | **2.307s** | **0.574s** |
| CLS | 0 | 0 | 0 | **0** | **0** |
| Total blocking time | 0ms | 14ms | 0ms | **0ms** | **0ms** |
| Accessibility | 100 | 100 | 100 | **100** | **100** |
| Best practices | 100 | 100 | 100 | **100** | **100** |

Native Event Timing sampled real browser input for search typing/submission, menu
and bag interactions with 4x CPU throttling. In the final four-width run, the slowest
observed interaction was **48ms** (32ms at 1440px), and journey CLS was 0. An earlier
equivalent run observed 64ms; both are below the 200ms target. Entries under 16ms
are excluded by the browser observer threshold. This small scripted lab sample is
not field INP; production p75 Core Web Vitals remain unmeasured. Lighthouse targets
are achieved for this empty preview, not guaranteed for future real inventory,
production infrastructure, every device or Pakistan access networks.

Storefront initial raw bundle is **320.47kB**, estimated transfer **89.50kB**. It
passes the unchanged 350kB hard limit but exceeds the 300kB warning by 20.47kB.
No budget was raised. Home/cards/overlays remain separate chunks. The admin initial
bundle is 248.34kB. Shared Angular hydration/runtime code remains the main bundle
cost; investigate further when the populated catalog is measured.

Reproduce visual/interaction checks after starting production SSR:

```powershell
$env:PW_BROWSER_CHANNEL = 'msedge'
npm.cmd test -- --workers=4
node scripts/check-storefront-preview.mjs
```

Lighthouse was installed in an ignored tools directory, not added to runtime:

```powershell
npm.cmd install --prefix .local/performance-tools --no-fund --no-audit lighthouse@13.6.0
$env:CHROME_PATH = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
node .local/performance-tools/node_modules/lighthouse/cli/index.js http://127.0.0.1:4200 --chrome-flags="--headless=new --disable-backgrounding-occluded-windows --disable-renderer-backgrounding" --only-categories=performance,accessibility,best-practices --output=json --output-path=.local/phase3-preview/lighthouse-mobile.json --quiet
```

Run it three times to separate paths; add `--preset=desktop` for desktop. Other
browsers/machines and development builds will produce different numbers.

## Remaining concerns

The full npm audit reports 16 moderate development-tool dependency findings,
rooted in `glob` and `minimatch`. The production-only audit is clean. npm's suggested
force fix downgrades Angular CLI across major versions; it was not applied to the
approved stack. Review compatible tooling patches before CI/staging hardening.
No full screen-reader, Safari/Firefox, 200% browser-zoom or production load audit
is claimed. Existing production identity/MFA/deployment limitations remain as
documented in the Phase 2 review. No cloud deployment or Phase 4 work was started.
