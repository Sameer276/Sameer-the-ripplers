# Secure administrator access — Phase 2

The existing identity/provisioning system now powers the Phase 5 Angular sign-in
and product editor at **https://localhost:7080/admin/**. See the
[Phase 5 setup and first product guide](phase-5-admin.md). The commands below
remain the owner-controlled way to provision and verify the first account.

## Local setup

Run these commands from the repository root, in order:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/init-dev.ps1
docker compose up -d --wait postgres redis storage
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/migrate.ps1
```

The migration command reads local credentials from ignored `.env`, uses the real
PostgreSQL server, and explicitly applies reviewed EF migrations. Application
startup never migrates or creates an administrator automatically. The only seeds
are the six system roles, not users, passwords, catalog or geographic/business data.

Trust the ASP.NET development HTTPS certificate on your own development machine:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 dev-certs https --trust
```

This may ask Windows to approve trusting the local developer certificate. It is a
development certificate, not a production certificate. Do not disable certificate
validation in browsers, scripts, reverse proxies or application code.

## Provision the first administrator

With direct access to the server and its database configuration:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1
```

The script builds before collecting a secret, then prompts for your chosen email,
hidden password and hidden password confirmation. Passwords must contain
at least 14 characters with uppercase/lowercase letters, a number and a symbol;
use a unique password manager-generated value. Passwords go to the offline process
through stdin, not command-line arguments, configuration, tracked files or output.
ASP.NET Identity stores a salted PBKDF2 hash with 600,000 iterations.

Provisioning uses a transaction and a database advisory lock. It refuses to run
once **any** Admin already exists and never promotes an existing customer/account.
There is no public registration/provisioning endpoint for staff and no default or
hardcoded administrator credential. No administrator was created in the local
application database during implementation; you must supply your own identity.
Tests create temporary users only in isolated disposable test databases.

Further staff provisioning, account recovery and permission-management UI are not
implemented. Do not work around this by granting customers staff roles, disabling
security, or rerunning initial provisioning against an existing administrator.
Implement audited management/recovery operations in their scheduled phase.

## Start and verify

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1
```

- Secure API / documentation: `https://localhost:7080/openapi/v1.json` (OpenAPI JSON).
- Anonymous public bootstrap / readiness: `http://localhost:5080/api/v1/store`
  and `http://localhost:5080/health/ready`.
- Existing storefront/admin preview: `http://localhost:4200/` and
  `https://localhost:7080/admin/`. Their public connection actions continue working.

Identity endpoints reject HTTP. The Phase 5 Angular admin uses the same HTTPS API
origin. To verify administrator login, session access and logout from a terminal
without exposing a password:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
```

This prompts for your credentials, obtains CSRF protection, signs in, reads `me`
and the administrator status, then fetches a fresh token and signs out. Cookies
stay in that process's memory. It is a diagnostic helper, not a browser login UI.
The helper rejects HTTP redirects and reports success only after both protected
reads and logout succeed. On a protected-read failure it still attempts logout.

To provision and automatically run the existing verification script afterward,
execute this in VS Code's PowerShell terminal after trusting the local certificate:

```powershell
Set-Location C:\Projects\the-ripplers
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1
if ($LASTEXITCODE -eq 0) {
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
}
```

Enter credentials only at those terminal prompts. Do not type a password into the
command itself or into chat. The final success message is
`Admin access verified; session signed out.` Share only that status or a sanitized
error when requesting help. If initial provisioning reports that an Admin already
exists, stop provisioning and use the existing owner's credentials for verification.

## API protocol

| Endpoint | Access / behavior |
| --- | --- |
| GET `/api/v1/auth/admin/csrf` | HTTPS, anonymous or current admin audience; sets HttpOnly CSRF cookie and returns request token |
| POST `/api/v1/auth/admin/login` | HTTPS + CSRF header; JSON email/password; staff role required |
| GET `/api/v1/auth/admin/me` | Admin-session cookie and any enabled staff role |
| POST `/api/v1/auth/admin/logout` | Staff session + fresh CSRF; invalidates the user's security stamp and clears cookie |
| GET `/api/v1/admin/status` | Admin-session cookie + Admin role, returns current Phase 5 state |
| GET `/api/v1/auth/customer/csrf` | Separate customer-audience token |
| POST `/api/v1/auth/customer/register` | HTTPS + CSRF; JSON name/email/password, creates Customer role and linked customer atomically |
| POST `/api/v1/auth/customer/login` | HTTPS + CSRF; Customer account only |
| GET `/api/v1/auth/customer/me` | Customer-session cookie + Customer role |
| POST `/api/v1/auth/customer/logout` | Customer session + fresh CSRF, revokes session stamp |

Always send `X-CSRF-TOKEN` and the cookies from the token response on writes,
including login/registration. Fetch a fresh token after login because it is bound
to the authenticated identity. Tokens for the wrong audience/identity fail. Unknown
JSON fields (including attempted roles/privileges) and invalid inputs return 400.
Errors use Problem Details without passwords, tokens, SQL or stack traces.

Cookies are separate host-only `__Host-ripplers-admin` and
`__Host-ripplers-customer`, Secure, HttpOnly, SameSite Strict, path `/`, without a
Domain attribute. Server tickets expire after two hours for staff and eight hours
for customers, without sliding renewal or persistent browser cookies. No tokens
are stored in localStorage. Do not attempt to reuse a customer cookie for admin.

Each request rechecks user existence, active/lockout status, security stamp and
current roles in PostgreSQL. Role revocation/disablement applies immediately.
Logout invalidates copied cookies and all sessions for that user. Roles are
Admin, CatalogManager, Fulfillment, CustomerSupport, ContentEditor and Customer.
Staff can read only their identity unless an implemented route explicitly grants
their role; current `/admin/status` requires Admin. CatalogWrite and FulfillmentWrite
policy foundations grant Admin plus their respective roles for later modules.

Five failed password attempts lock an account for 15 minutes. Login requests are
also limited to five/minute per IP; registration to three/hour per IP, plus the
global limiter. These are engineering safeguards, not business COD policies.
Multi-instance shared throttling/trusted proxy configuration remains a release gate.

## Durable keys and production configuration

`scripts/load-api-environment.ps1` defaults `DataProtection__KeysPath` to ignored
workspace `.local/data-protection`, preserving keys across process restarts. Windows
uses DPAPI encryption, tied to the operating-system service identity. Testing and
development/production have separate application purposes. An independent-host
integration test verifies that persistent keys can validate an existing cookie.

Production startup fails closed without a durable keys path and, on Linux, a
key-encryption certificate. Configure server-side secrets/settings:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Postgres=<least-privilege application database connection>
DataProtection__KeysPath=<persistent directory writable only by service identity>
DataProtection__CertificatePath=<mounted key-encryption PFX certificate path>
DataProtection__CertificatePassword=<secret from deployment secret store>
```

Use a dedicated migration/provisioning identity for DDL/initial user creation and
a restricted runtime database role. Development Compose's PostgreSQL owner account
is not a production runtime credential. Local single-node services are not a
production hosting setup. The Docker API mounts a persistent key volume, but its
development HTTP configuration intentionally cannot authenticate users: provide
Kestrel HTTPS or a TLS ingress plus explicitly trusted proxy configuration before
container authentication. HTTPS ingress/proxy trust is not silently inferred from
arbitrary `X-Forwarded-Proto` headers.

Keep production certificates, their passwords, keys and database credentials out
of browser code and Git. Back up encryption certificates and key rings securely;
losing them invalidates sessions and may prevent decrypting persisted protected data.
Development Linux keys are unencrypted locally; production refuses that fallback.

## Remaining authentication work

No email/SMS provider, email confirmation, password recovery, MFA enrollment/challenge,
staff management UI or customer account UI is included in Phase 2. Customer email
registration does not prove ownership and cannot authorize an email-based recovery
flow. No SMS verification is made mandatory. If an account has `TwoFactorEnabled`,
password-only login is refused rather than bypassing the second factor. Add an
approved MFA/recovery experience before exposing production staff access.

Implementation follows [Identity configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0)
and [anti-forgery guidance](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).
