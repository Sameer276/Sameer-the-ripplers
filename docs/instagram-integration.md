# Homepage Instagram feed

The homepage loads the latest public feed from **@theripplersclothing** immediately below More to Explore. Its carousel displays **playable video posts and Reels only**, with native horizontal swipe, keyboard navigation, previous/next controls and original Instagram links. Desktop hover starts muted, looping inline playback; leaving pauses it. Clicking, mobile tapping, or keyboard activation opens a full-viewport video viewer with a dark backdrop and centered portrait footage. The viewer has play/pause, mute/unmute, previous/next, close, position count and original Instagram link controls. There is no Play video overlay on the carousel cards. No Instagram SDK, embed tracker, publishing permission or OAuth callback is required for reading an already-authorized account.

Only one video plays at a time. Inline playback pauses when less than 25% of the video is visible; all playback pauses when the tab is hidden or the component is destroyed. Opening the viewer pauses the background videos. Reduced-motion and data-saver preferences suppress automatic hover playback; explicit activation remains available. Video URLs are assigned only on interaction, preserving lazy loading. The existing native-dialog modal provides focus trapping and background scroll locking. Escape, the close control, or desktop backdrop clicking closes the viewer; focus returns to the triggering card. Image/album posts and Reels without a playable URL are not displayed in this carousel; the public backend feed remains unchanged.

## Configuration

The API project has `UserSecretsId=the-ripplers-api-development`. ASP.NET Core loads these secrets automatically in **Development**, including when running its compiled DLL. The token lives under `Instagram:AccessToken`, never in appsettings, Angular, API responses or URLs. User Secrets is a local development store, not an encrypted production secret vault.

To set or rotate the token in VS Code PowerShell, run:

```powershell
Set-Location C:\Projects\the-ripplers
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/configure-instagram.ps1
```

Paste the token only into the hidden local prompt. Restart the API afterward. Do not paste secrets into chat, screenshots, command arguments or source files. Replace the token previously shared in chat, then revoke the exposed token through Meta.

Public configuration in `services/api/appsettings.json`:

- `Instagram:Username`: `theripplersclothing`
- `Instagram:ApiVersion`: `v27.0` (explicit version, verified against current Meta documentation)
- Optional `Instagram:AccountId`: numeric Instagram professional account ID. If absent, the backend resolves the exact username through `/me/assigned_instagram_accounts`. It verifies the username even when an ID is configured.

This implementation uses **Instagram API with Unified Login**, at `graph.facebook.com`, with a Business Integration System User access token and `instagram_basic`. `/me` is the integration system user, not the Instagram account. A Facebook Page is not required for Unified Login. Do not substitute the separate `graph.instagram.com` / `instagram_business_basic` Instagram Login setup.

The existing token successfully resolved the expected shared Instagram account and read media. Extra write/messaging permissions on that token are not used by the feed. Limit permissions to those required by your chosen Meta configuration. No app secret, additional login or callback is needed for current reads. The registered `/api/instagram/callback` has not been implemented: a future interactive token acquisition flow must validate OAuth state, authenticate the initiating administrator and exchange codes privately. Do not use that route as a working callback until that flow exists.

For future hosting, use the existing server secret-file/environment mechanism (for example `Instagram__AccessToken`); User Secrets is Development-only. Configure Meta asset sharing and access levels for the actual account. Token expiration is controlled by the Unified Login configuration; there is no invented expiry or automatic token renewal. Renew/reconnect privately through Meta when required.

## Cache, privacy and failure behavior

- `GET /api/v1/instagram/feed` returns a sanitized public read model. No arbitrary account IDs or URLs can be submitted by visitors.
- A process-local, concurrency-protected **15-minute backend cache** prevents duplicate upstream fetches. It refreshes on the first read after expiry, without redeployment. Open homepages poll every 15 minutes while the section exists. On multiple API replicas each process maintains its own cache; a distributed cache may be appropriate if scaling.
- Expired/revoked tokens, upstream timeouts, mismatched accounts and missing configuration produce an honest unavailable state and a profile link. No fake or stale posts are substituted. Failure results also back off for 15 minutes. Updating the token invalidates the cache when the API reads its updated configuration.
- Tokens travel only in server-to-server Authorization headers. HttpClient request logging is disabled for this client; raw Meta errors and paging URLs are never exposed or logged.
- Only HTTPS Instagram permalinks and Meta-owned `*.cdninstagram.com` / `*.fbcdn.net` assets are accepted. Redirects and unbounded responses are rejected. CSP permits these domains only for images/media, while script and API connections remain restricted.
- Images are fetched directly from Meta CDNs when scrolled into view, so visitors' browsers contact Meta's CDN. Account for this in the approved privacy policy. There are no third-party embeds or page-load video autoplay.
- No database schema, product, inventory, checkout, shipping, customer or credential records change.

## Verification

Backend tests cover Unified Login mapping, post/album sanitization, cache expiry and simultaneous reads, missing/expired credentials, wrong-account blocking, token rotation, invalid configuration, network failure and anonymous endpoint secrecy. Current browser tests cover video-only filtering, responsive geometry, scrolling, desktop hover, mobile tap, exclusive playback, offscreen/tab pause, reduced motion, keyboard interaction, empty/failure states and accessibility using isolated presentation fixtures.

Verified locally on 21 November 2026:

Latest card-layout revision: desktop cards now use 9:16 media (approximately 304 × 540px at 1440px viewport, up from 304 × 405px). Media corners have a 10px radius on desktop and mobile. Mobile fits exactly two complete cards with a 6px gap and retains the previous media height (184 × 329px at 390px viewport). Only alternate mobile cards are snap points; arrow/keyboard navigation advances pairs, and native swipe snaps to the next pair. All **12 targeted desktop/mobile Instagram browser tests passed**, including geometry at 320, 360, 375, 390, 430 and 440px, real touch-swipe snapping, unchanged mobile height and existing viewer/accessibility behavior. Storefront production build passed; the existing 345.93 kB initial-bundle warning remains. Real-account screenshots and measurements: [desktop](instagram/rounded-pairs-desktop.png), [mobile](instagram/rounded-pairs-mobile.png), [mobile next pair](instagram/rounded-pairs-mobile-page-2.png), [measurements](instagram/rounded-pairs-verification.json). No API, product, inventory, token or checkout changes.

Previous overlay verification:

Latest video-overlay revision: storefront production build passed (345.93 kB initial bundle; existing warning). Complete desktop/mobile catalog browser regression: **132 passed, 4 intentionally skipped large-catalog-only cases**. This includes 10 updated Instagram checks for viewer playback/audio/navigation, background pause, close/focus restoration, full-viewport geometry, reduced motion and WCAG accessibility. Existing quick view, gallery, product, footer and hero checks also passed. Actual desktop/mobile Instagram playback was checked through ngrok. [Desktop overlay](instagram/overlay-desktop.png), [mobile overlay](instagram/overlay-mobile.png), [live checks](instagram/overlay-verification.json). Backend APIs, token configuration, 15-minute caching and business records are unchanged.

Previous inline-only verification:

Latest inline-playback revision: storefront production build passed (345.76 kB initial bundle; existing budget warning remains). All **46 relevant desktop/mobile homepage, hero, footer and Instagram browser tests passed**, along with **8 Instagram backend tests**. Real account checks show **8 playable Reels** on desktop and touch-mobile, with successful muted inline playback and pause, no Play video overlays, no horizontal overflow and no page/console errors. [Desktop hover screenshot](instagram/hover-desktop.png), [mobile tap screenshot](instagram/tap-mobile.png), [live verification](instagram/hover-verification.json). The 15-minute backend cache, token configuration and all business data remain unchanged.

Earlier integration verification (before the video-only presentation change):

- The live official API returns 12 recent posts: 9 Reels, 2 images and 1 album (13 media assets including album children). One Reel has a real thumbnail but Meta supplies no playable `media_url`. It remains visible and links to Instagram, with no fake player or substitute video. The reason Meta omits its video URL has not been established.
- Actual ngrok browser checks at desktop 1440px and mobile 390px: all 12 carousel thumbnails loaded; a real Reel played; the thumbnail-only Reel showed its honest fallback; no page/console errors or horizontal overflow. Desktop cards measured approximately 304 × 405px, with about 4.5 visible; mobile shows about 1.5 cards.
- [Desktop screenshot](instagram/desktop.png), [mobile screenshot](instagram/mobile.png), [sanitized live verification](instagram/verification.json).
- Public feed JSON and compiled Angular browser files were checked against the stored token: no token exposure. Protected admin catalog API still returns 401 anonymously; checkout remains disabled.
- Both Angular production builds passed. Storefront initial bundle: 343.87 kB (existing 300 kB budget warning remains); Instagram is a deferred 12.54 kB chunk, estimated transfer 3.76 kB. Admin initial bundle: 305.28 kB (existing warning). No Lighthouse claim is made for this change.
- Desktop/mobile catalog browser regression: 132 passed, 4 intentionally skipped large-catalog-only cases. Includes 10 Instagram checks across both device projects and WCAG accessibility checks. Tests used a guarded disposable PostgreSQL database, which was cleaned up.

- Final complete backend regression: **178 passed, 0 failed, 0 skipped** (3m 29s), including 8 new Instagram tests. The solution Release build passed with zero warnings/errors. PostgreSQL integration tests used guarded disposable databases. No migrations or real catalog/customer/order changes were required.

Official references: [Unified Login](https://developers.facebook.com/documentation/instagram-platform/instagram-api-with-unified-login), [account ID discovery](https://developers.facebook.com/documentation/instagram-platform/instagram-api-with-unified-login/get-started), [authentication and token lifecycle](https://developers.facebook.com/documentation/instagram-platform/instagram-api-with-unified-login/authentication), [media fields and permissions](https://developers.facebook.com/documentation/instagram-platform/reference/instagram-media).

