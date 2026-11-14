# Owner-assisted local administration verification

This is setup/verification of Phase 5, not Phase 6. Credentials are entered only in
the owner's local terminal and browser. Never send a password, cookie or token to
the assistant. The existing access-check script now reports status without printing
the account email or identity payload.

## Exact local URLs

| Purpose | URL |
| --- | --- |
| Sign in | https://localhost:7080/admin/login |
| Product management | https://localhost:7080/admin/products |
| Add product | https://localhost:7080/admin/products/new |
| Storefront | http://localhost:4200/ |
| Customer catalog | http://localhost:4200/products |
| OpenAPI JSON | https://localhost:7080/openapi/v1.json |

The setup commands in [the Phase 5 guide](phase-5-admin.md) are verified against the
existing scripts. PostgreSQL, Redis and Garage must be healthy; API readiness is
`http://localhost:5080/health/ready`. The admin on port 4201 only redirects to HTTPS.

The setup review found and fixed a PowerShell wrapper defect: pipeline objects
were not being forwarded to the native .NET process, so offline provisioning could
receive no JSON input. The wrapper now forwards stdin explicitly. Credential JSON
uses ASCII-safe Unicode escapes to avoid Windows code-page corruption, with no
change to the actual supplied characters. The non-secret regression check is:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/test-admin-script-transport.ps1
```

Run the following from VS Code PowerShell if not using the interactive setup window:

```powershell
Set-Location C:\Projects\the-ripplers
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 dev-certs https --trust
```

Approve the Windows prompt specifically for the localhost ASP.NET developer
certificate. After trust succeeds:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1
if ($LASTEXITCODE -eq 0) {
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
}
```

Enter your chosen email, hidden password and hidden confirmation locally. The
verification script then asks for the same credentials again. Success ends with
`Admin access verified; session signed out.` If an Admin already exists, do not
provision again; run only the access-check script with the existing account.

## Verify the existing account and complete product lifecycle

Once provisioning/access verification has succeeded, do not provision again. Keep
PostgreSQL, Redis, Garage, the HTTPS API/admin and the storefront running. From any
VS Code PowerShell working directory run:

```powershell
node --use-system-ca "C:\Projects\the-ripplers\scripts\verify-owner-dashboard.mjs"
```

Sign in directly in the Edge window it opens. The helper cannot reuse another
browser's login and never reads password fields, exports cookies, saves browser
storage, or captures screenshots/video/traces. Windows must already trust the
localhost certificate; TLS verification stays enabled. Closing its temporary
browser discards that session without signing out other browsers.

It verifies the authenticated product list/reload, creates a uniquely slugged
**TEST ONLY** draft through the actual editor, generates four size/color variants,
sets separate prices/stock, rejects a forged PNG, uploads the existing conceptual
fabric WebP, saves alt text and publishes. It checks anonymous draft/active
visibility, all four public variant prices/quantities, image delivery and browser
selections. It then changes the title and the M/Black price/quantity through the
editor, reloads the storefront and checks the updated values and mobile widths.

On success or failure after authentication, it attempts to archive **all** products
whose title begins `TEST ONLY` and whose slug begins `test-`, including existing
owner-created labeled test records. It re-reads versions, uses the normal archive
API, preserves stock history, checks public product/SSR 404 responses and checks
that known public image URLs stop serving. Unlabeled merchandise is excluded.
Do not create/edit products concurrently with this verification.

Only generic status, check flags, TEST identifiers and sanitized failure stages
are written to `.local/admin-dashboard-verification.json`. A failed workflow may
require cleanup; run the same command with `--cleanup-only` to sign in privately
and retry archival without creating another test product:

```powershell
node --use-system-ca "C:\Projects\the-ripplers\scripts\verify-owner-dashboard.mjs" --cleanup-only
```

The older `.local/verify-owner-dashboard.mjs` entry point forwards to this reviewed
script. Cleanup success alone does not verify a product creation/edit workflow.

## Manual TEST clothing product example

The manual example below uses synthetic data and the existing conceptual
fabric placeholder, with no claim that it is actual clothing merchandise:

- Title: **TEST ONLY - Admin Verification T-Shirt**
- Slug: `test-admin-verification-t-shirt`
- Description: **TEST ONLY. Synthetic local administration verification data. Not
  for sale. No real clothing inventory is represented.**
- Sizes: **S, M**; colors: **Black, White** — four variants.
- Inventory location: **TEST ONLY - Local verification; do not fulfill**.
- Continue selling when out of stock: **off**.
- Image: `apps/storefront/public/images/material-study-1024.webp`.
- Alt text: **TEST ONLY - conceptual fabric placeholder; not product photography.**

| Size | Color | Selling price (PKR) | Compare-at (PKR) | Test available units |
| --- | --- | ---: | ---: | ---: |
| S | Black | 1,000 | 1,500 | 2 |
| S | White | 1,100 | 1,500 | 0 |
| M | Black | 1,200 | 1,500 | 3 |
| M | White | 1,300 | 1,500 | 1 |

To create manually: **Products → Add product**, enter the test title/description
and slug, keep Draft, add sizes/colors and Generate combinations. Enter variant
prices and unique `TEST-ADMIN-<size>-<color>` SKUs. Add the labeled TEST location and
set each quantity. Save the draft, upload the placeholder image, add alt text and
save. On the public URL below, a Draft must return a useful 404. Then Publish and
reload the public product page:

`http://localhost:4200/products/test-admin-verification-t-shirt`

Select **S / White**: PKR 1,100 and out of stock. Select **M / Black**: PKR 1,200 and
3 available. Confirm the image loads. The approved assistant-operated helper can
perform these same operations through the existing authenticated APIs after the
owner signs into its visible browser, without accessing password fields or
exporting cookies. The current helper uses a unique test slug per run and archives
the labeled products afterward.

## Safe cleanup

**Tracked stock creates permanent inventory ledger entries. Setting it back to
zero does not remove that history, and this application intentionally refuses to
hard-delete any product with inventory history.**

1. In Products, use **Archive** for this exact TEST title. Reload its customer URL
   and verify 404; the product must disappear from public listings.
2. If desired, edit the archived product and set each test location quantity to
   zero, then save. These compensating adjustments preserve the audit trail.
3. Remove the uploaded test image from the archived editor if desired. The existing
   outbox worker deletes its owned Garage objects asynchronously; public access
   stops immediately.
4. Keep the archived TEST product and stock-location/history records as the record
   of this verification. Do not bypass append-only guards or delete database rows.

For a product that never had stock movements/reservations, archive or keep Draft,
choose Delete and enter the exact title at the confirmation prompt. The backend
still checks history and rejects unsafe deletion. A completely removable stocked
test requires a disposable test database; that is separate from the owner's local
administration setup and must not be confused with this authorized local TEST item.
