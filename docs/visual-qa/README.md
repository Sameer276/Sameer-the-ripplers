# Phase 11 browser evidence

Open [the before/after gallery](index.html) in a browser, or use the PNG files
directly. [manifest.json](manifest.json) lists the screenshots, per-device checks,
automated accessibility findings, and final development-page smoke results.

All images are actual Microsoft Edge captures through Playwright. The test
projects use 1440 × 1000, 768 × 1024, 390 × 844 and 320 × 740 viewports.
`*-viewport.png` captures show the visible screen; other PNGs show the full page.
Fixed headers and bottom navigation appear at the capture viewport in a full-page
screenshot. Use its viewport counterpart when assessing fixed-element placement.

`before/` contains the pre-polish production builds. `after/` contains the final
builds. Significant comparisons cover the admin overview, tablet product editor,
mobile administration menu, checkout actions and charges, and short-screen hero.

The authenticated screens and populated storefront use generated staff accounts,
TEST ONLY clothing, conceptual original textile photography, synthetic recipients,
geography and fees in a uniquely named disposable PostgreSQL database. Uploads use
that fixture's owned Garage namespace. Credentials, tokens and cookies are never
captured. The fixture removes its database and uploaded objects on exit.

`live-*` images inspect the existing development store read-only, with fresh
anonymous browser contexts. Its existing published, out-of-stock TEST product is
left unchanged. Names such as `live-listing-empty-*` describe the originally
planned empty-state probe, not a claim that the current development catalog is
empty. Isolated empty-state coverage also comes from the foundation browser suite.

The checkout screenshots show an enabled disposable fixture, not an activated
development or production checkout. No real orders or messages were created.

Reproduce after building both Angular applications and the Release solution:

```powershell
$env:Path = "$PWD\.tools\node\node-v24.22.2-win-x64;$env:Path"
npm.cmd ci
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 build TheRipplers.slnx -c Release
$env:VISUAL_QA_STAGE = 'after'
npm.cmd run test:visual
node scripts/summarize-visual-qa.mjs
```

PostgreSQL, Redis and Garage must already be running. The existing localhost
development HTTPS certificate must be trusted for the Windows browser run.
Do not trust a new certificate or change credentials just to run these tests.
CI uses its own disposable self-signed certificate, with verification bypass
limited to that browser fixture; production TLS configuration is unchanged.

The summary script expects the retained baseline captures and the final
`live-checks.json`. The optional live screenshot command is
`node scripts/review-live-store.mjs`, with the existing API and SSR processes
running. It never signs in to the real administrator account.

Automated checks cover axe-core 4.14.0 WCAG 2 A/AA, WCAG 2.1 AA and best-practice
rules. Image backgrounds and certain native/browser controls still require
manual judgment; incomplete checks are retained in the manifest. This is not a
formal accessibility certification or a physical-device/Safari test.

See [the Phase 11 report](../phase-11-results.md) for results, performance,
scope limits, review URLs and launch blockers.
