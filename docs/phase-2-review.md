# Phase 2 verification before first administrator setup

Review performed 8 November 2026 (Asia/Karachi). Phase 3 has not started.

## Verified

- Locked NuGet restore and backend Release build pass with zero warnings/errors.
  The restore initially could not reach NuGet's vulnerability service inside the
  sandbox; it passed with network permission. No audit check was disabled.
- All **30 existing backend tests pass**, including real PostgreSQL schema,
  relationship/concurrency checks, real Identity authentication, separate staff/
  customer cookies, role revocation, lockout, CSRF, HTTPS, logout replay rejection,
  inventory reservation idempotency, last-unit contention, rollback, expiry and
  commit/release races. No database tests were skipped.
- Both migrations are applied: `20261108180212_InitialFoundation` and
  `20261108180300_FoundationGuards`. A repeated migration application is a no-op.
  There are 34 application tables and no pending model changes.
- PostgreSQL, Redis and Garage are healthy. The live readiness endpoint returns
  200; the HTTPS OpenAPI and CSRF endpoints return 200 and anonymous admin access
  returns 401. The live TLS check validates against the exported public development
  certificate; certificate validation is not disabled.
- The metadata-only account check found **zero administrators** before owner setup.
  No passwords, hashes, session cookies or account details were read for this check.
- Source inspection found no configured sensitive EF parameter logging, request-body
  password logging, or production in-memory persistence. Credentials are supplied
  through hidden terminal input and the offline process's stdin, not command-line
  arguments, configuration or tracked files.

## Corrections made during this review

1. The access helper previously printed a success message in `finally` even if the
   identity/status read failed. It now prints success only after both reads and
   logout succeed, and distinguishes cleanup after failure.
2. All authentication-helper HTTP calls now refuse redirects, and API URL validation
   requires absolute HTTPS without embedded credentials/query/fragment.
3. Provisioning now compiles before asking for a secret, invokes the offline API
   without build/restore after input, and requests hidden password confirmation.
   Confirmation buffers and SecureStrings are disposed in `finally`.

Six PowerShell control-flow checks pass in `tests/scripts/admin-access-checks.ps1`:
success, login failure, identity failure, status failure, logout failure, and HTTP
rejection before collecting credentials. These checks replace only the helper's
transport/console calls; they use empty SecureStrings, no network requests, no
valid credentials, and no database accounts. They do not substitute for the owner's
real post-provisioning access check.

## Owner action still required

The owner has not yet run provisioning. No real administrator credentials were
generated, selected, entered into chat, or supplied through an agent tool. The
actual owner-account verification cannot be marked complete until the owner runs
the private terminal prompts.

Open VS Code → Terminal → New Terminal → PowerShell and run:

```powershell
Set-Location C:\Projects\the-ripplers

powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/dotnet.ps1 dev-certs https --trust
if ($LASTEXITCODE -ne 0) { throw 'Certificate setup failed. Stop here.' }

powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/provision-admin.ps1
if ($LASTEXITCODE -eq 0) {
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/check-admin-access.ps1
}
```

The API is already running at `https://localhost:7080`. If it stops, start it in a
separate terminal with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/start-api.ps1`.
The certificate command may display a Windows trust confirmation. Do not bypass
certificate validation. Enter your own chosen email, password and password
confirmation only at terminal prompts. The password requires 14+ characters with
upper/lowercase, a number and a symbol. The verifier prompts again and automatically
signs out. It should finish with `Admin access verified; session signed out.`

Only share that success status or a sanitized error. Do not share passwords, full
terminal transcripts, cookies or CSRF tokens. If an Admin already exists, do not
try to recreate/promote another account through first-admin provisioning; verify
using the existing owner's credentials instead.

## Remaining concerns and scope limits

The identified script correctness issues are fixed. Local first-admin setup still
depends on owner input and trusting the development HTTPS certificate. Administrator
creation/real-owner access verification is therefore pending, rather than assumed.

Production exposure remains blocked by missing MFA enrollment/challenge and recovery
flows, production TLS/proxy/least-privilege database deployment, distributed throttle
configuration and operational hardening. Production container builds/remote CI have
not been verified. The current development DB owner is not a production runtime
identity. No production security certification is claimed.

The Angular sign-in/management screens, order/checkout integration, reservation
expiry worker, outbox delivery and later business modules remain outside the Phase 2
foundation. Inventory expiry methods are tested; automatic policy-driven processing
is not implemented. No storefront/admin design changes or Phase 3 work were made.

Further setup details: [secure administrator access](admin-access.md).
