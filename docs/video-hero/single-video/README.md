# Single-video hero: latest requested presentation

Local preview: https://localhost:7080/

The latest request keeps the wide desktop presentation and SHOP NOW row shown in the user's screenshot, removes the blur, removes the centered duplicate portrait, removes the pause button, and uses the existing campaign footage on desktop too. This supersedes earlier requests for a noncropped portrait composition or a desktop image fallback.

The hero renders exactly one video. Desktop uses a web-optimized copy of the original 1080 x 1920 portrait source; no foreground/background composition, blur, crop filter or image enlargement is encoded into it. CSS `cover`, centered, fills the 16:7 desktop media frame without stretching. Mobile keeps its 9:16 frame and uses `contain`. SHOP NOW remains centered in the separate 72-pixel bottom row shown in the user's screenshot. Other homepage sections are unchanged.

**Desktop necessarily crops the source vertically to fill the wide frame. Faces/body parts can be outside that crop in some shots.** This is the sharp version of the previously blurred full-width background, not a promise to preserve every part of the portrait frame or a genuine widescreen edit. The screenshots below show that tradeoff rather than hiding it.

## Assets

| Active asset | Bytes | Dimensions |
| --- | ---: | --- |
| ripplers-campaign-desktop-portrait-v3.mp4 | 2,939,950 | 1080 x 1920 |
| ripplers-campaign-mobile-v1.mp4 | 1,602,783 | 720 x 1280 |
| ripplers-poster-desktop-1080-v3.webp | 34,948 | 1080 x 1920 |
| ripplers-poster-mobile-720-v1.webp | 21,238 | 720 x 1280 |
| ripplers-poster-mobile-480-v1.webp | 12,888 | 480 x 854 |

Desktop encode: original full frame, H.264 High / level 4.0, 24 fps, yuv420p, CRF 26, maxrate 2400k, fast-start MP4, no audio. No blur/overlay/crop filters. The 36,864,420-byte original in Downloads is unchanged and excluded from application assets. Only one selected clip is loaded. Responsive WebP poster preloads match the image component.

Autoplay, muted, looping, playsinline, no native controls, offscreen/hidden-tab pausing and reduced-motion/data-saver poster behavior are preserved. Per explicit request there is no pause/play button; reduced-motion/data-saver visitors retain the poster rather than receiving a manual Play control. Failed or blocked autoplay retains the poster and real catalog link.

## Verification

- Storefront production build passed. Initial bundle remains 340.05 kB / 97.36 kB estimated transfer; existing 300 kB warning remains.
- Full desktop/mobile catalog suite: **112 passed**, four checks skipped because they require the separate 500-product fixture.
- Hero checks cover one video/no buttons, autoplay/loop, no filter or transform, responsive sources, reduced motion, data saver, failed media, SSR/no-JavaScript, SHOP NOW, axe accessibility and no horizontal overflow.
- Responsive checks include 1920, 1440, 1366, 768, 430, 390, 375 and 360 pixels. Single-video checks seek 0.8, 4, 8, 12 and 15.2 seconds at the main requested sizes.
- Actual HTTPS screenshots captured at 1440 and 390 pixels, at 0.8, 6, 8 and 12 seconds. [Measurements](measurements.json) confirm one video, zero buttons, filter/transform `none`, correct source dimensions, no overflow or console/page errors.
- No backend, data, credentials, checkout, shipping, inventory or other homepage section changes. No deployment.
- Lighthouse was not rerun for this change. The higher-resolution desktop encode is larger than the old blurred composite; older Lighthouse scores should not be presented as measurements for this version.

| Timestamp | Desktop | Mobile |
| --- | --- | --- |
| 0.8 s | [Screenshot](home-1440-0.8.png) | [Screenshot](home-390-0.8.png) |
| 6 s | [Screenshot](home-1440-6.png) | [Screenshot](home-390-6.png) |
| 8 s | [Screenshot](home-1440-8.png) | [Screenshot](home-390-8.png) |
| 12 s | [Screenshot](home-1440-12.png) | [Screenshot](home-390-12.png) |

Changed implementation: `hero-media.ts`, `video-hero.ts`, `video-hero.html`, `video-hero.scss` under `apps/storefront/src/app/home/`; `tests/catalog-browser/video-hero.spec.ts`; two new optimized desktop media assets and this evidence. The responsive preload integration from the preceding preparation remains in `home.ts`.
