# Homepage campaign video

Preview: https://localhost:7080/

## Latest update: fullscreen hero with transparent navigation

The homepage menu now overlays the opening video transparently. The hero fills the viewport, accounting for the announcement bar on desktop and existing bottom navigation on mobile. SHOP NOW overlays the lower center of the footage. [Current screenshots and verification](navigation-overlay/README.md). The single video and removed pause button from the preceding request are preserved.

## Current design: one sharp video, no duplicate or pause button

The user's latest instruction supersedes the framing and landscape-source experiments below. Desktop now uses one optimized copy of the original portrait footage to fill the wide frame, without a blur layer or centered duplicate. The pause button is removed. [Current implementation and screenshots](single-video/README.md). Desktop cropping is an explicit consequence of this full-width portrait presentation; it is not represented as a genuine landscape edit.

## Latest correction: preserve the complete portrait frame

The follow-up framing correction supersedes the cropped v2 revision below. See [the current framing report](framing/README.md) for the root cause, current implementation, timestamp screenshots, asset sizes, tests and performance. Desktop now uses the noncropped v1 composition, mobile uses the original portrait composition, and both use `contain`. SHOP NOW and accessible playback controls are below the media, leaving clothing unobstructed.

## Previous revision: cropped full-width desktop footage, no pause button

The user's follow-up replaces the soft desktop background with a sharp edge-to-edge crop of the original footage. Active desktop assets are `ripplers-campaign-wide-v2.mp4` (2,143,617 bytes, 1920 x 840), `ripplers-poster-wide-1920-v2.webp` (27,946 bytes), and `ripplers-poster-wide-1280-v2.webp` (16,502 bytes). The crop is positioned 32% down the available vertical crop range to keep the face and upper garment visible. A portrait source necessarily loses its upper/lower content when filling this wide frame; it is not stretched. Mobile continues using the unchanged portrait v1 assets.

The pause/play button and associated styles/state were removed at the user's explicit request. Autoplay, muted looping, inline playback, no native controls, offscreen/hidden-tab pausing and SHOP NOW remain. Reduced-motion and data-saver visitors receive the poster; there is no manual playback control. When the system reduced-motion setting changes back to no preference, normal autoplay resumes.

Verification for this revision: storefront production build passed (existing bundle warning remains); 56 desktop/mobile hero and catalog browser tests passed. Tests cover looping, absence of controls, responsive geometry at all eight requested widths, reduced-motion changes, data-saver behavior, failed-media fallback, SSR/no-JavaScript, SHOP NOW, catalog interactions and axe checks. Actual HTTPS desktop/mobile captures have no console/page errors or horizontal overflow. [Desktop screenshot](full-width/home-1440.png), [mobile screenshot](full-width/home-390.png), [measurements](full-width/measurements.json). Header, other sections and application data are unchanged.

The implementation/performance record below describes the earlier blurred-background revision. Its Lighthouse scores have not been remeasured for the v2 crop and should not be presented as new measurements for this revision.

## Source and reference

Inspected [Outfitters](https://outfitters.com.pk/) in desktop and mobile Edge. Its hero is an edge-to-edge carousel behind overlaid navigation, with `cover` positioning and separate portrait/mobile media. Video elements declare autoplay, muted, loop and playsinline, without native controls. The captured reference snapshot was paused at time zero; this is not a claim that reference autoplay succeeded in that session. See [reference measurements](reference.json), [desktop reference](before/reference-1440.png) and [mobile reference](before/reference-390.png).

The Ripplers retains its existing white navigation above the hero, uses one campaign rather than a carousel, and adds only SHOP NOW and an accessible playback control. No reference assets, promotions, branding or payment integrations were copied.

Source: `C:\Users\LOQ\Downloads\ripple-video.mp4`, 36,864,420 bytes, 15.70 seconds, 1080 x 1920, 30 fps, H.264 Main / yuv420p, AAC stereo audio. Original file is unchanged and is not copied into the repository.

The portrait source cannot fill a wide desktop frame without severe subject cropping. The desktop derivative keeps a sharp portrait centered over a blurred, darkened background made from the same footage. The mobile derivative preserves the original 9:16 framing. This is the reason for two encodes, rather than stretching or center-cropping one file across all screens.

## Delivered assets

| Asset under `apps/storefront/public/media/` | Dimensions | Bytes |
| --- | --- | ---: |
| ripplers-campaign-mobile-v1.mp4 | 720 x 1280 | 1,602,783 |
| ripplers-campaign-wide-v1.mp4 | 1920 x 840 | 1,604,882 |
| ripplers-poster-mobile-480-v1.webp | 480 x 854 | 12,888 |
| ripplers-poster-mobile-720-v1.webp | 720 x 1280 | 21,238 |
| ripplers-poster-wide-1280-v1.webp | 1280 x 560 | 12,602 |
| ripplers-poster-wide-1920-v1.webp | 1920 x 840 | 21,526 |

Both videos use H.264 High, yuv420p, 24 fps, fast-start MP4, no audio, and the full source duration. Only the matching video is requested. Poster frames come from 0.8 seconds into the source. [Asset hashes](assets.json) identify the delivered files. FFmpeg tooling lives in ignored `.local/`; no application dependency was added.

## Playback, accessibility and hosting

- Responsive poster is server rendered and preloaded with matching media queries. Hydration adopts the existing preload links rather than duplicating them.
- Reserved hero ratios: desktop 16:7, tablet 4:3, mobile 9:16. Images/video fill the reserved area with `cover`, centered.
- Native video has autoplay, muted, loop and playsinline, with no controls. Its source is attached after page load plus 300 ms; `preload="none"` prevents an early full-video preload. Playback still requires progressive media transfer and adds bandwidth compared with a static hero.
- Reduced motion and data saver show the poster without requesting MP4 until explicit Play. Browser autoplay rejection retains a usable Play button. Media failure restores the poster and keeps SHOP NOW usable.
- Keyboard-accessible 44 x 46 px pause/play control; decorative silent video is hidden from assistive technology, with meaningful poster alternative text and an accessible page heading. Offscreen/hidden-tab playback pauses; automatic resume respects user pause and motion/data preferences.
- Existing published CMS hero-image overrides remain supported. The campaign video is the default hero when no such override is published. Other homepage sections and admin configuration are preserved.
- Relative `/media/` paths work with the production SSR host and future domain; Downloads is not a runtime dependency. The HTTPS storefront proxy now supports static media Range/HEAD requests and conditional headers, without forwarding customer cookies or Authorization headers.
- Versioned media receives one-year immutable caching. Change filenames/version references when replacing a campaign, rather than overwriting an immutable URL. Future hosting must preserve MP4 content types, range responses, and these public asset paths.

## Screenshots and responsive evidence

| View | Before | After |
| --- | --- | --- |
| Desktop 1440 | [Static hero](before/home-1440.png) | [Video hero](after/home-1440.png) |
| Mobile 390 | [Static hero](before/home-390.png) | [Video hero](after/home-390.png) |

Additional actual local-browser screenshots: [1920](after/home-1920.png), [1366](after/home-1366.png), [768](after/home-768.png), [430](after/home-430.png), [375](after/home-375.png), [360](after/home-360.png).

[Playback measurements](playback.json) record all eight requested widths: autoplay running, muted/loop/inline enabled, native controls absent, HTTP 206 video delivery, zero observed layout shift, no horizontal overflow, and no console/page errors. Desktop hero measurements include 1920 x 840, 1440 x 630 and 1366 x 597.625. Mobile 390 is 390 x 693.328. Screenshots capture real video frames, not generated mockups.

## Changed implementation files

- `apps/storefront/src/app/home/video-hero.ts`, `.html`, `.scss`: campaign component.
- `apps/storefront/src/app/home/home.ts`, `home.html`: existing home integration and responsive poster preloads.
- `apps/storefront/src/server.ts`: versioned media caching.
- `services/api/Modules/Engagement/StorefrontHosting.cs`: static media proxy range/HEAD support.
- `tests/TheRipplers.Api.Tests/StorefrontMediaTests.cs`: media range, HEAD and private-header isolation regression.
- `tests/catalog-browser/video-hero.spec.ts`: playback, looping, pause/resume, reduced motion, data saver, failure fallback, all requested sizes, keyboard and axe checks, no-JavaScript fallback.
- `tests/catalog-browser/catalog.spec.ts`, `tests/e2e/foundation.spec.ts`: updated SSR/poster and navigation expectations.
- `tests/catalog-browser/homepage-width.spec.ts`: wait for the existing viewport-deferred footer to hydrate and for category placeholders to become real cards before interacting; no fixed sleeps or production security changes.
- Six optimized public assets and this evidence directory.

Earlier mobile layout changes already present in the workspace were preserved. Existing regression runners also refresh their own fixture screenshots/query-plan evidence.

## Build and regression results

| Check | Result |
| --- | --- |
| Backend Release build | Passed; zero warnings/errors |
| Complete PostgreSQL backend suite | 168 passed, zero failed/skipped |
| Storefront production build | Passed; initial 340.05 kB, estimated transfer 97.36 kB; lazy home chunk 24.50 kB / 6.02 kB transfer |
| Admin production build | Passed; initial 305.28 kB / 85.72 kB estimated transfer |
| Complete catalog desktop/mobile suite | 108 passed; four skipped checks require the separate 500-product fixture |
| Foundation desktop/mobile suite | 26 passed |
| Shopping desktop/mobile suite | 10 passed |
| New video cases | Included in the catalog total: five cases across both browser projects |
| Final playback recheck after restoring measured startup buffer | 10 passed |
| Automated accessibility | axe WCAG 2 A/AA and 2.1 AA passed in relevant browser checks |
| Whitespace validation | `git diff --check` passed |

Existing initial bundle warnings remain: storefront 40.05 kB above its 300 kB warning budget; admin 5.28 kB above its warning budget. No budgets were relaxed. Media is separate from JavaScript bundles.

The first full run found duplicate SSR/client poster preloads; hydration now reuses those tags and the regression passes. Subsequent runs exposed existing deferred-view test races (footer clicked while hydration was pending; category placeholder detached during scroll). Tests now observe actual hydration/card readiness, and the final full suite passed. Footer navigation after hydration was also verified against the ordinary HTTPS storefront. Failures were not suppressed or retried by weakening expectations.

Actual HTTPS checks: `Range: bytes=0-1023` returns 206, 1,024 bytes, `Content-Range: bytes 0-1023/1602783`, `Accept-Ranges: bytes`; HEAD returns 200, correct full content length and no body. Both preserve immutable caching. The backend regression additionally verifies cookies and Authorization are not forwarded upstream.

Browser shopping scenarios, including a TEST order, ran only in a disposable PostgreSQL database and owned Garage test namespace; the runner removed those resources afterward. No real order was created.

## Performance measurements and remaining regression

Cold-browser production SSR on `https://localhost:7080/`, Windows, Intel i7-14700HX, Edge 157, Lighthouse 13.6.0. Lighthouse simulated mobile: 412 x 823, DPR 1.75, 150 ms RTT, 1638.4 Kbps throughput, 4x CPU slowdown. Desktop preset: 1350 x 940, DPR 1, 40 ms RTT, 10240 Kbps, 1x CPU. Browser suites were finished before measurements. These are individual lab samples, not field p75 or a claim about real mobile network speeds.

| Final comparison | Static before | Video after |
| --- | ---: | ---: |
| Mobile performance | 98 | 93 |
| Mobile LCP | 2.328 s | 3.093 s |
| Mobile TBT | 63 ms | 112.5 ms |
| Mobile transferred bytes | 787,649 | 2,299,176 |
| Desktop performance | 100 | 100 |
| Desktop LCP | 0.552 s | 0.532 s |
| Desktop TBT | 0 ms | 0 ms |
| CLS, both presets | 0 | 0 |
| Lighthouse accessibility, both presets | 100 | 100 |

Mobile performance regressed compared with the static hero; it is not claimed to meet a 2.5-second LCP target. The first video frame becomes the LCP candidate, rather than the early poster. Media discovery waits for hydration/load and progressive video transfer/decode, adding work and bandwidth that the static banner did not require. [LCP element, timing breakdown and media requests](lcp-analysis.json) preserve the measured evidence. The poster still loads early at high priority, without duplicate network downloads; the visible page is not blank while the video initializes.

The first valid run of this same buffered implementation measured mobile 95, LCP 3.013 s, TBT 20 ms; desktop 100, LCP 0.528 s. A measured experiment removing the 300 ms startup buffer produced mobile 88, LCP 3.163 s and TBT 242.5 ms, so it was rejected and the buffer restored. The final build has the same home chunk as the fully passing browser suite. We retain all sample summaries rather than selecting the highest score: [baseline](performance-before.json), [initial video](performance-initial-video.json), [rejected zero-delay experiment](performance-no-startup-delay.json), [final](performance-after.json).

The original 36.9 MB clip was reduced to about 1.6 MB per selected device format. Further aggressive downsampling or compression would trade image quality for bandwidth; no such change was made solely to raise Lighthouse scores. Repeat measurements on the eventual hosting/CDN and real phones before launch. Existing JavaScript warning budgets were preserved.

## Safety and practical limits

No products, inventory, prices, customer data, credentials, shipping configuration or checkout settings were changed. No deployment occurred. Automated browser verification uses Edge desktop and mobile emulation, not physical iOS/Android devices. Native Safari device playback and cellular/data-usage checks remain advisable before launch. A genuine landscape campaign could replace the soft desktop backdrop in future, without changing this architecture.

