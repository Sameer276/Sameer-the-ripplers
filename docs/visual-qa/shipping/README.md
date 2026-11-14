# Shipping workbench browser evidence

Captured **12 November 2026, Asia/Karachi**, using real Microsoft Edge through
Playwright, production Angular bundles, the ASP.NET Core API and real disposable
PostgreSQL databases. These are test-fixture screenshots, not an authenticated
session using the owner's account. The existing development store was not
activated. The fixture databases and their owned uploaded objects are removed
by the test runner after each suite.

- [Inactive draft workbench — desktop](inactive-drafts-desktop.png): seven
  regions, 34 disabled starter cities, disabled courier candidates and inactive
  Rs. 200/250/350 courier tariff drafts. This mirrors the prepared shipping
  defaults; no merchant serviceability is asserted.
- [Inactive draft workbench — mobile](inactive-drafts-mobile.png): captured in
  a fresh isolated fixture before entering any synthetic approval or coverage.
- [Comparison — desktop](test-comparison-desktop.png): explicitly synthetic
  eligible tariff alongside inactive/unconfigured candidate services.
- [Comparison — mobile](test-comparison-mobile.png): the same backend result
  in the responsive mobile layout. TEST ONLY service names exist solely in
  isolated fixtures; neither is a real courier quotation.

The synthetic assertion is 600 g, Rs. 1000 merchandise, Rs. 250 shipping and
Rs. 35 COD, total Rs. 1285. It demonstrates calculation behavior only. The
development store still has no approved or enabled tariffs or verified coverage.

The existing complete visual suite was also run at 1440, 768, 390 and 320 pixel
widths. Its fresh captures and accessibility/console/layout checks are under
`.local/shipping-visual/`, keeping the earlier Phase 11 before/after evidence
unchanged. Its checkout orders exist only inside that suite's disposable
database. See [results](../../shipping-verification-results.md) for totals.
