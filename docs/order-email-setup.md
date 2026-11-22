# Gmail order notifications (local development)

The existing PostgreSQL order outbox now creates separate encrypted jobs for the store and customer after an order has committed. Messages use the saved order/line/address snapshots, not current catalog prices. HTML and plain-text alternatives include the order number, customer, products/options, quantities, unit/line prices, subtotal, discount, shipping, COD fee, total, Pakistan delivery address, COD method and order date in Pakistan time. No Angular configuration or SMTP secrets are involved.

New order emails also embed 72 × 96 product thumbnails using MIME Content-ID resources. The selected variant image is preferred; the first ordered product image is used when no variant image is assigned. Small 160 × 212 JPEG copies are generated in memory from public Garage media, preserving the original files and product composition. Image bytes are captured in the encrypted recipient jobs, so delivered emails do not depend on ngrok being online. Missing/unreadable media is optional and does not block the text email. Thumbnail preparation has a shared ten-second time budget and a 1 MiB image cap. Existing delivered emails are not updated or resent.

Thumbnail verification: backend build and 36 focused PostgreSQL/Garage/notification/security tests passed. Tests cover variant/main-image choice, missing media, JPEG bounds, MIME linked resources and prior SMTP duplicate protections. HTML previews at 800px and 390px show two loaded 72 × 96 thumbnails with no horizontal overflow. A new app order is required to confirm the updated appearance in an actual Gmail inbox; no old customer email was resent during this change.

## Configure privately in VS Code PowerShell

Because an App Password was shared in chat, revoke it and generate a replacement. Enter the replacement only at the script's hidden local prompt:

```powershell
Set-Location C:\Projects\the-ripplers
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\configure-order-email.ps1
```

This merges backend .NET User Secrets for `services/api` (ID `the-ripplers-api-development`), preserving other secrets. The password is passed to Secret Manager over stdin, never as a command argument or repository file. Do not run `user-secrets list`, paste its output into chat, or enable a terminal transcript during setup. User Secrets are local development configuration outside the repository; they are not an encrypted production vault. See [Microsoft's Secret Manager documentation](https://learn.microsoft.com/aspnet/core/security/app-secrets?tabs=windows).

Configured keys:

| Key | Value |
| --- | --- |
| `Notifications:Mode` | `GmailSmtp` |
| `Notifications:TransactionalEnabled` | `true` |
| `Notifications:OrderEmailsEnabled` | `true` |
| `Notifications:OrderEmailsFromUtc` | UTC time when setup runs |
| `Notifications:OrderRecipient` | `theripplersclothing@gmail.com` |
| `Notifications:Smtp:Username` | `theripplersclothing@gmail.com` |
| `Notifications:Smtp:Password` | Hidden App Password |
| `Notifications:Smtp:Host` | `smtp.gmail.com` |
| `Notifications:Smtp:Port` | `587` |
| `Notifications:CampaignsApproved` | `false` |

SMTP uses mandatory STARTTLS and normal certificate validation, matching [Google's SMTP documentation](https://developers.google.com/workspace/gmail/imap/imap-smtp). Gmail account policy must allow App Password authentication, with 2-Step Verification enabled. Outbound TCP 587 must be reachable. No OAuth callback or Angular token is needed.

Restart the API after setup. This configuration enables only new-order store/customer emails; password recovery, newsletters and order-update notifications are not sent through this adapter. Old `Order.Placed` jobs before the configured timestamp are skipped to avoid emailing historical customers. Rerunning setup resets that cutoff, so do not rerun it during active order processing without reviewing pending notifications.

## Test both actual emails without enabling checkout

Run from the repository root after configuration:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_CLI_HOME = Join-Path $PWD '.tools/dotnet-home'
$env:NUGET_PACKAGES = Join-Path $PWD '.tools/nuget'
& .\.tools\dotnet\dotnet.exe run --project .\services\api -c Release --no-launch-profile -- --test-order-email
```

Enter an email inbox you control at the test-customer prompt. This explicit operator command sends a `TEST-EMAIL-...` owner notification to the configured store inbox and a customer confirmation to your test inbox. Both contain obviously synthetic sample details. It creates no database orders, reservations or real products, and makes no checkout/shipping changes. Inspect both inboxes, spam folders, phone/desktop HTML rendering, amounts and address. An SMTP acceptance message proves Gmail accepted the send, not final inbox delivery. The command reports only sanitized error types. If the first send succeeds and the second fails, do not repeat the entire test unless you want another sample owner email.

For actual checkout integration, automated tests use disposable PostgreSQL databases and fake/local transport. Keep live checkout and provisional shipping rates disabled. A customer confirmation can only be sent if an order contains a valid customer email; email is currently optional, so the owner notification still sends when the customer did not provide one. This change does not make email mandatory or weaken checkout validation.

## Delivery, retry and duplicate behavior

- Checkout's existing idempotency and `Order.Placed` event remain unchanged. Expansion into two recipient jobs and completion of the original event commit atomically under the existing PostgreSQL row lock. Concurrent workers use `FOR UPDATE SKIP LOCKED`.
- Each recipient has its own durable outbox ID, delivery status and stable Message-ID. One recipient failing does not prevent the other job being processed.
- SMTP has no exactly-once/idempotency API; repeated Message-ID alone is not a deduplication guarantee. Before an SMTP attempt, a durable claim is committed with a five-minute lease. Accepted sends become `Sent`. Failures are logged by job ID and exception type without addresses, bodies, credentials or SMTP server text.
- SMTP failures are terminal `Failed` with `processed_at` set, for manual reconciliation. After a crash, a stale claimed job also becomes `Failed`, without automatic resend. This favors avoiding duplicate notifications over automatic recovery. Non-SMTP/local providers retain their existing retry behavior.
- Review delivery statuses at `/admin/notifications` (notification history), and inspect job IDs using authorized local operations. Check Gmail Sent and recipient inboxes before any deliberate resend. Never clear all processed flags or reset notification history. The existing retry endpoint rejects completed or in-flight SMTP attempts and the admin UI directs staff to review instead; an operator-approved resend must target only the confirmed missing recipient.
- The email worker cannot roll back or change the saved order, inventory or payment status. Protected bodies remain encrypted in the outbox using the existing Data Protection keys; retain those keys with database backups.

## Current limits and activation

No real email has been sent by the automated tests. SMTP credentials and real inbox delivery still require the private setup and explicit smoke test above. No password was embedded in source. Existing production-readiness settings still reject live notifications in Production; this task configures local development only and does not remove that deployment gate. Gmail sending quotas, spam placement and final delivery require monitoring before launch; move to an approved transactional provider if guaranteed provider idempotency/automatic retries are required.

To stop local SMTP, set `Notifications:Mode` to `Disabled` and `Notifications:TransactionalEnabled` to `false` with Secret Manager, then restart the API. This does not change checkout activation.
