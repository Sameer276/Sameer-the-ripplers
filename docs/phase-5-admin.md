# Phase 5: secure catalog administration

## Local access

The Angular admin is served on the **same HTTPS origin as the API**:
`https://localhost:7080/admin/`. `http://localhost:4201` redirects to that address.
The storefront stays at `http://localhost:4200`; development OpenAPI is at
`https://localhost:7080/openapi/v1.json` (JSON, not a Swagger UI).

In VS Code PowerShell, from `C:\Projects\the-ripplers`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/init-dev.ps1
docker compose up -d --wait postgres redis storage
npm.cmd ci
npm.cmd run build
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

Keep the API terminal open. In separate terminals:

```powershell
npm.cmd run start:admin
npm.cmd run start:storefront
```

`start:admin` serves a redirect; it builds the admin if no build exists. Run
`npm.cmd run build:admin` after changing its source, then refresh. Production
preview uses the built SSR server (`PORT=4200`, `API_ORIGIN=http://127.0.0.1:5080`).

Trust the local ASP.NET development certificate before entering credentials:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 dev-certs https --trust
```

This is a local developer trust operation. Do not disable certificate validation
in a production client. The automated browser fixture ignores certificate trust
only for its disposable localhost HTTPS host; backend tests still exercise HTTPS,
Secure cookies, role checks, CSRF, expiry, revocation and logout.

## First administrator

No real account or product is created automatically. The owner runs:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
```

The existing script reads and confirms passwords with `Read-Host -AsSecureString`
and passes them on stdin, never through command arguments or source configuration.
Use your password manager. Never paste credentials, cookies or tokens into chat.
Provisioning closes after the first administrator exists. Staff administration,
password recovery and MFA enrollment/challenge UI are outside this phase; accounts
with MFA enabled are refused rather than bypassing that factor.

The admin uses the existing two-hour absolute cookie session, restores it with
`/auth/admin/me`, refreshes identity-bound CSRF after sign-in and keeps CSRF only in
memory. Admin/CatalogManager can manage catalog records. Other staff see a forbidden
state. API authorization is authoritative and rechecks current roles on requests.
Logout revokes the security stamp, including replayed sessions. No authentication
token is stored in localStorage.

## Create the first real clothing product

1. Sign in, then open **Categories** and **Collections** to create approved groups.
   Set collections Active when ready; drafts stay out of public collection APIs.
2. Choose **Products → Add product**. Enter the actual title, rich description,
   organization and default PKR pricing. Keep **Draft**, then **Save draft**.
3. Upload your original product photography. Add descriptive alt text; use arrows
   to reorder, or **Set primary**. Save media changes before another upload/removal.
4. Enter comma-separated sizes/colors and **Generate combinations**. Four sizes
   and three colors produce twelve unique variants. Give each its own SKU, price,
   optional image and accurate availability. New combinations do not inherit stock.
5. Expand each variant's **Inventory & shipping**, add your real stock location if
   needed, choose it, and enter available stock. Existing reserved stock is protected.
   Supply actual weight, dimensions, origin and relevant HS code.
6. Add approved fit guidance and search metadata; review the slug. **Save changes**,
   then **Publish**. Open `/products/<slug>` on the storefront and verify selections.

Changing the URL slug changes the public URL; redirects are not implemented.
Product list actions support duplication (new private draft, new objects, no stock,
SKUs or barcodes copied), archival and guarded deletion. Products with inventory
history must be archived; variants with stock must reach zero before retirement.
Retired variant identities and option references are kept for historical records.

## Storage and data integrity

`load-api-environment.ps1` loads existing ignored Garage credentials from `.env`.
Production requires `ObjectStorage:ServiceUrl`, `AccessKey`, `SecretKey`, `Bucket`,
`Region`, `Namespace` and an HTTPS `Catalog:MediaBaseUrl`. Use a least-privilege
bucket credential and secret manager, not checked-in values. The default private
bucket is `ripplers-media`, region `garage`, local S3 endpoint `127.0.0.1:3900`.
Public media base locally is `http://localhost:5080/api/v1/catalog/assets`.

Uploads allow still JPEG/PNG/WebP, 8 MiB, 64–8000 pixels per side, 20 megapixels.
The server sniffs/decode-checks bytes, normalizes orientation, strips metadata and
re-encodes WebP masters plus 160–2560-width derivatives without upscaling. Processing
is bounded to two concurrent decodes per API process. AVIF encoding is not enabled.
Names are server-generated GUID paths. PostgreSQL stores metadata only.

Private masters never enter public DTOs. Draft previews require catalog permission.
The bucket remains private: asset requests check current publication in PostgreSQL
before streaming. Public responses require revalidation so archival hides images.
Deletion removes visibility transactionally and queues existing outbox jobs for
physical S3 deletion. The cleanup worker retries with backoff and row locks; monitor
deferred jobs and bucket orphans after infrastructure failures.

Writes require `If-Match` record versions. Stock changes also require the individual
balance version; unchanged quantities are not resent by the editor. Adjustments use
the existing append-only inventory ledger. Reservations coordinate variant locks
with tracking/archival changes. Product, option, variant and stock changes commit
together; audit summaries exclude request bodies and credentials.

Rich descriptions use MIT-licensed Tiptap/ProseMirror JSON, not editable HTML. The
server validates a bounded node/mark schema and renders escaped HTML with HTTPS-only
links; Angular sanitizes that derived HTML again. No trusted-HTML bypass is used.
Tiptap, SkiaSharp and AWS SDK license notices are retained by their packages/build.

## Intentional scope limits

Checkout, cart, orders, discounts, customer administration, bulk imports and custom
metafield management are later phases. The continue-selling flag is stored, defaults
off, and does not turn zero physical stock into in-stock availability or bypass
reservation safety. Low-stock thresholds are stored; alert delivery is not built.
Tax settings are per-variant flags; tax calculation belongs to checkout. Categories
support parent/child management; collection management supports publication and
assignment. No real reviews, sales rankings, inventory or policies are fabricated.

The secure local path uses native HTTPS hosting, not the legacy HTTP-only Compose
admin/API profile. A public deployment must terminate TLS on a trusted same-origin
gateway (or serve the built admin on API HTTPS), protect durable data-protection
keys, configure HTTPS media and test proxy trust. Do not expose the legacy HTTP
Compose administration port for real credentials.

To serve the built admin directly from production API HTTPS, mount its build output
and configure `Admin:StaticRoot` to that absolute directory and `Admin:HttpsOrigin`
to the trusted API origin (for example your approved admin hostname). This opt-in
path serves the same `/admin/` SPA with its CSP; configure Kestrel TLS and durable
protected keys separately. No arbitrary forwarded headers are trusted by default.
