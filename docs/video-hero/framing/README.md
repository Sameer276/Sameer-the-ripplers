# Hero framing correction

Preview: https://localhost:7080/

## Root cause and source search

The original is portrait: `C:\Users\LOQ\Downloads\ripple-video.mp4`, 1080 x 1920 (9:16), 15.7 seconds, H.264 MP4, 36,864,420 bytes. A filename search for matching Ripplers footage in Downloads, Videos and Desktop found only this source. The application's wide v1/v2 files are generated derivatives, not genuine landscape footage.

The broken desktop v2 asset had a landscape crop baked into its pixels. Its encode scaled the source to 1920 pixels wide and cropped it to 1920 x 840, discarding most vertical source content. CSS `cover` could not restore that discarded content; it also made different container ratios unsafe. There was no CSS video transform to remove.

## Corrected implementation

- Select the existing optimized wide v1 composition for desktop: complete portrait footage centered over a blurred, darkened background derived from the same frames. The sharp foreground contains the entire source frame. The blur fills the wide canvas without artificial black bars or stretching.
- Desktop and tablet media containers use 16:7, matching the encoded wide video and posters. Mobile retains the original 9:16 composition. Media, poster, picture wrapper and video reserve their dimensions. Both video and poster use `object-fit: contain`, centered, with no video transforms or CSS scaling.
- Full-width hero immediately below the existing header, without horizontal margins. At 1920/1440/1366/768 pixels, media dimensions are 1920 x 840, 1440 x 630, 1366 x 597.625, and 768 x 336. Mobile 390/360 media dimensions are 390 x 693.328 and 360 x 640.
- A 72-pixel action row immediately below the media centers SHOP NOW and keeps it off the clothing at every timestamp. The accessible, keyboard-operable pause/play control is also in that row, as requested in the latest instructions.
- Preserve muted autoplay, loop, playsinline, no native controls, optimized SSR poster, deferred media loading, responsive source selection and failure fallback. Reduced motion and data saver do not request MP4 until explicit Play. Pausing offscreen or in hidden tabs still respects user pause and preferences on resume.
- No other homepage section, product, checkout, inventory, shipping, customer, admin or database functionality was changed. No deployment occurred.

## Active assets

No original media was altered or added to the repository. This correction reuses the existing noncropped optimized derivatives rather than adding another large encode.

| Asset | Bytes | Dimensions |
| --- | ---: | --- |
| ripplers-campaign-wide-v1.mp4 | 1,604,882 | 1920 x 840 |
| ripplers-campaign-mobile-v1.mp4 | 1,602,783 | 720 x 1280 |
| ripplers-poster-wide-1280-v1.webp | 12,602 | 1280 x 560 |
| ripplers-poster-wide-1920-v1.webp | 21,526 | 1920 x 840 |
| ripplers-poster-mobile-480-v1.webp | 12,888 | 480 x 854 |
| ripplers-poster-mobile-720-v1.webp | 21,238 | 720 x 1280 |

Both MP4s are fast-start, H.264 High, yuv420p, 24 fps, full-duration and audio-free. Only the matching device asset is fetched. [Asset hashes](assets.json). Existing versioned cache URLs and HTTPS range delivery remain supported. The cropped v2 files are no longer selected by the hero or poster preload code.

## Visual verification

Captured the real HTTPS storefront at **1920, 1440, 1366, 768, 390 and 360 pixels**, at **0.8, 4, 8, 12 and 15.2 seconds**: 30 individual hero screenshots, plus two full-page viewport captures. Playback was first verified, then paused and sought for stable timestamp comparisons. [Measurements](measurements.json) record actual time, intrinsic/rendered size, selected asset, contain mode, no transform, no overflow and no console/page errors.

| Comparison | Screenshot |
| --- | --- |
| Broken desktop close crop | [Previous desktop](../full-width/home-1440.png) |
| Corrected desktop hero | [Current desktop](home-1440.png) |
| Corrected mobile hero | [Current mobile](home-390.png) |
| Desktop timestamps | [1920](contact-1920.jpg), [1440](contact-1440.jpg), [1366](contact-1366.jpg) |
| Tablet timestamps | [768](contact-768.jpg) |
| Mobile timestamps | [390](contact-390.jpg), [360](contact-360.jpg) |

Individual full-size files follow `{width}-{seconds}.png`, e.g. [1440 at 4 seconds](1440-4.png) and [390 at 12 seconds](390-12.png). Contact sheets are resized views of those actual screenshots, not replacement imagery.

The campaign itself contains an intentional garment close-up around 4 seconds and a black logo end card around 15.2 seconds. These are present in the source footage, not introduced clipping or black letterbox bars. Full-body, seated and standing scenes retain their original framing; the hero does not remove additional faces, bodies, clothing or text. Source content outside the original camera frame cannot be recovered.

## Tests and builds

- Storefront production build passed: initial 340.05 kB, estimated transfer 97.36 kB.
- Admin production build passed: initial 305.28 kB, estimated transfer 85.72 kB.
- Existing 300 kB warning budgets remain exceeded; budgets were not relaxed.
- Complete desktop/mobile catalog suite: **112 passed**, four skipped checks require the separate 500-product fixture. This includes 14 hero tests across both projects: playback/loop, pause/resume, reduced motion, data saver, media failure, no-JavaScript/SSR, navigation, dimensions, axe checks, and a six-viewport/five-timestamp framing regression.
- The first run's alignment assertion ran after Playwright scrolled the lower playback control into view; it now checks initial header/hero alignment before that interaction. The final full run passed.
- `git diff --check` passed. Backend source was unchanged in this correction; backend tests were not rerun for this UI-only change.
- Browser evidence uses Edge desktop and mobile emulation, not physical Safari/iOS or Android devices.

## Changed files

`apps/storefront/src/app/home/video-hero.ts`, `video-hero.html`, `video-hero.scss`, and `home.ts`; `tests/catalog-browser/video-hero.spec.ts`; this evidence directory and its index link in `docs/video-hero/README.md`. Earlier workspace changes were preserved.

## Lighthouse comparison

Measured the actual cropped revision before changing the running build and the corrected revision after browser verification. Both use production SSR on localhost, cold browser contexts, Edge 157 and Lighthouse 13.6.0 on the same Windows/i7-14700HX machine. Mobile simulated preset: 412 x 823, 150 ms RTT, 1638.4 Kbps throughput and 4x CPU slowdown. Desktop preset: 1350 x 940, 40 ms RTT, 10240 Kbps and 1x CPU. One sample per preset/revision; these are lab measurements, not field performance guarantees.

| Metric | Cropped before | Corrected after |
| --- | ---: | ---: |
| Mobile performance | 95 | 94 |
| Mobile LCP | 3.010 s | 3.016 s |
| Mobile TBT | 12.5 ms | 17 ms |
| Mobile transfer | 2,298,545 bytes | 2,299,214 bytes |
| Desktop performance | 100 | 100 |
| Desktop LCP | 0.531 s | 0.501 s |
| Desktop transfer | 2,612,788 bytes | 2,067,714 bytes |
| CLS, both presets | 0 | 0 |
| Accessibility, both presets | 100 | 100 |

Mobile score is one point lower in this sample, with about 5 ms higher LCP and 4.5 ms higher TBT. One sample cannot establish a statistically meaningful regression; mobile LCP remains approximately 3 seconds and exceeds 2.5 seconds. The earlier static-image hero was faster (2.328-second mobile LCP); this video correction does not resolve the previously reported video-versus-static performance cost. Desktop transfer drops by approximately 545 kB because the noncropped composite is smaller than v2. No scores or bundle budgets were adjusted, and no claimed target replaces the measured results.

Full settings and metrics: [before](../performance-framing-before.json), [after](../performance-framing-after.json). No Lighthouse audits ran concurrently with builds or browser suites.
