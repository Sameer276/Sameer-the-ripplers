# Performance and operational measurement plan

Targets are LCP <= 2.5s, INP <= 200ms, CLS <= 0.1 and Lighthouse >= 90 where achievable.
Phase 4 measurements cover the real empty-store homepage and isolated populated
listing/product pages: [results](phase-4-results.md),
[portable metrics](verification/phase-4-metrics.json). Three mobile trials per page
and a desktop preset are recorded, plus native interaction timing. These are local
lab measurements, not field INP or a production-scale guarantee.

Phase 3 production measurements are recorded in [Phase 3 results](phase-3-results.md)
and [machine-readable metrics](verification/phase-3-metrics.json). Three cold-cache
mobile Lighthouse trials scored 98 with median LCP 2.307s and CLS 0; desktop scored
100. Native Event Timing sampled interactions under 4x CPU throttling. These local
results do not establish field INP or performance of a populated catalog/production
network, and no checkout/load-test target has been certified.

## Frontend plan

SSR public entry routes; hydration with event replay avoids a blank initial page.
Lazy route chunks isolate features. Prerender stable approved policy pages where
appropriate; never prerender personal pages. Use immutable hashed asset caching,
short public API caches, and cache keys that exclude private sessions. Do not let
CDN/shared caches store checkout, account pages or order confirmation tokens.

Use appropriately sized AVIF/WebP derivatives, `srcset`/`sizes`, fixed aspect ratios,
descriptive alt text, and an image CDN. Prioritize the single LCP asset; lazy-load
below-fold images. Avoid third-party scripts and external fonts until measured.
System fonts and locally hosted, responsive WebP imagery are intentional. Add fonts
only when approved, self-hosted/subset with suitable fallback and swap behavior.
Use Signals/OnPush and avoid expensive scroll listeners, carousels, and large UI imports.

Angular production raw initial bundle warning budget is 300kB, hard error 350kB per
app; component styles warn at 6kB and fail at 10kB. Track compressed network bytes
separately. Budgets are initial engineering limits, not proof of Core Web Vitals.
Investigate growth rather than silently increasing them as features are added.

## Backend and caching plan

Use EF Core no-tracking/projection for public lists, bounded page sizes, query plan
review, explicit indexes, and N+1 detection. Pool PostgreSQL connections, keep
transactions short and lock rows in deterministic order. Apply explicit timeouts
and bounded retries. Monitor slow queries and checkout lock contention.

Redis caches only anonymous catalog/content DTOs, never authoritative availability,
private users, carts, quotes, or checkout results. Version/tag caches by product,
category, collection and brand settings. Publish invalidations through an outbox
after commit; set short TTLs and defend against cache stampedes. A cache outage can
fall back to bounded DB reads; an inventory/database outage blocks checkout.
Phase 1 configures Redis readiness only; no caching claim is made yet.

OpenTelemetry instruments API HTTP, outbound HTTP and runtime metrics. Set
`OTEL_EXPORTER_OTLP_ENDPOINT` to enable export. No collector is required to start the
scaffold, and production collector/retention is undecided. Avoid sensitive query
strings, bodies, phone numbers and addresses in telemetry; add explicit attribute
redaction before commerce endpoints. Correlate sanitized logs via trace IDs.

## Measurement gates

| Stage | Measurement | Pass evidence |
| --- | --- | --- |
| Phase 1 | Production builds, SSR HTML, responsive shell smoke tests | Recorded in phase-1-results.md |
| Phase 3 | Repeated Lighthouse mobile runs on representative imagery | JSON/HTML reports, machine/network settings, medians |
| Phase 4 | Collection/product budgets with realistic seeded test volume | Bundle comparison, query plans, cache hit/miss timings |
| Phase 7 | k6 or equivalent load test against real PostgreSQL | Checkout throughput, p50/p95/p99, errors, lock time, no oversells |
| Phase 10 | Staging mobile performance and accessibility audit | Lighthouse, Playwright, browser traces, soak/failure tests |
| Production | Privacy-aware real-user Web Vitals p75 | Segmented mobile/network reporting after sufficient traffic |

Use a fixed mobile viewport, cold and warm cache, CPU/network throttling and a
documented Pakistan-relevant latency profile. Run at least three comparable trials;
report the median and spread. INP requires actual interactions; Lighthouse alone
cannot establish field INP. Test keyboard/mobile navigation, filter changes, gallery,
variant selection, cart, and checkout. Do not send load tests to the reference site.

## Infrastructure and release gates

Validate image tags/digests, licenses and vulnerabilities; enforce HTTPS and trusted
proxy configuration; add container resource limits, readiness/liveness probes and
an OTLP collector appropriate to hosting. Exercise PostgreSQL backups and restores,
object-storage lifecycle policies, signed upload expiration, cache outages and
reservation-worker failures. CI currently builds/tests foundations; production
deployments, migrations, load tooling and performance CI arrive in Phase 10.
