# Phase 5 end-to-end verification

Verification date: **9 November 2026 (Asia/Karachi)**. Phase 6 has not started.
The owner's administrator credentials and account were not modified. The
application database still has exactly one administrator. Test identities exist
only inside the existing disposable PostgreSQL test fixtures and are removed with
those databases; no additional application administrator was provisioned.

## Automated results

| Command/check | Result |
| --- | --- |
| `scripts/dotnet.ps1 build TheRipplers.slnx -c Release --no-restore` | Passed; zero warnings/errors |
| `scripts/dotnet.ps1 test TheRipplers.slnx -c Release --no-build --logger trx` | 47 passed, 0 failed, 0 skipped |
| `npm.cmd run build` | Both Angular production builds passed |
| `npm.cmd run test:admin` with Edge | 2 passed: desktop and Pixel 7 |
| `npm.cmd run test:catalog` with Edge | 30 passed |
| `npm.cmd test -- --workers=4` with Edge | 20 passed |
| `scripts/test-admin-script-transport.ps1` | Passed; public markers only, no credentials |
| EF `migrations has-pending-model-changes` | No pending model changes |
| Applied migration history | All five existing migrations present, including AdminCatalog |
| Fixture cleanup | Zero remaining `ripplers_test_<uuid>` databases |
| API readiness / HTTPS admin / storefront | HTTP 200; HTTPS certificate verification enabled |

The admin browser test now covers generated size/color combinations with distinct
quantities (including zero), draft exclusion, real Garage uploads, publication,
public image rendering, variant prices/stock, changes to title/price/quantity,
storefront reload, responsive widths, archive actions and public product/image
404 responses. It also verifies sign-out and subsequent access denial. All
fixture products are archived before successful completion, then the fixture
database and owned Garage objects are removed. Backend tests separately cover
upload authorization, CSRF, byte sniffing, size/dimension limits, ownership,
private/draft media visibility, concurrency and inventory history guards.

The catalog suite verifies real PostgreSQL filtering, taxonomy, selection,
availability, SSR/hydration, metadata and failure recovery. Browser runtime and
unexpected console/network failures are asserted in the relevant journeys.

## Failures investigated

- The expanded desktop admin test initially used the first rendered variant when
  editing after save. Database query ordering does not promise that the original
  S/Black combination remains first. The test now selects the card by its exact
  option heading. Desktop and mobile both passed on rerun.
- Foundation fault injection initially raced client bootstrap: a native HTML form
  submission reached SSR and correctly bypassed a browser-only API interceptor.
  The test now waits for bootstrap/network idle and verifies the injected 503 was
  actually received. A newsletter interaction also needed the bootstrap wait.
  The complete foundation suite passed with four workers, avoiding the default
  fourteen simultaneous browser workers on this local machine.
- The existing storefront bundle warning remains: **325.13 kB initial** against a
  **300 kB warning budget**; the build succeeds. Admin initial size is **296.79 kB**.
  No new performance-target claim or feature implementation is made here.

No application feature changes were necessary for these automated test results.
Changes are verification scripts, stronger browser assertions and documentation.

## Owner's actual local database: still awaiting private sign-in

The successful owner sign-in is acknowledged. A separate automated browser cannot
reuse that browser's private session. The old `.local` helper result predates the
successful account setup and is **not** evidence of completed catalog verification.

At the latest read-only check, the local application database contained one
product, **TEST ONLY — Oversized T-Shirt**, slug `test-only-oversized-t-shirt`,
still **Draft**. Its anonymous public API returned **404**, as required. It has
**not yet been archived**. The remaining authenticated local-database lifecycle
and cleanup must not be reported complete before the helper runs.

Run the following in the owner's VS Code PowerShell terminal while the services
are running, and sign in directly in its Edge window:

```powershell
node --use-system-ca "C:\Projects\the-ripplers\scripts\verify-owner-dashboard.mjs"
```

The script never reads login fields, exports sessions, changes credentials or
creates an account. It creates one uniquely slugged **TEST ONLY** product through
the editor, verifies the complete workflow, and attempts archival of all products
with both the `TEST ONLY` title prefix and `test-` slug prefix, including the
owner-created draft. It re-reads product versions and uses existing authenticated
APIs; it does not bypass authorization or modify database rows directly.

The script writes generic check flags, TEST identifiers and status to
`.local/admin-dashboard-verification.json`. A result of `complete / verified`,
all lifecycle flags true and `allLabeledTestProductsArchivedAndHidden: true` is
required before marking this owner-assisted step complete. If interrupted,
retry cleanup with the same command plus `--cleanup-only`; cleanup alone does
not establish the lifecycle assertions.

See [the complete secure verification instructions](admin-dashboard-verification.md).
Tracked-stock history is retained. Archiving hides products and images; hard
deletion is intentionally blocked for products with inventory history.

Phase 6 remains on hold pending the owner's authenticated verification and cleanup.
