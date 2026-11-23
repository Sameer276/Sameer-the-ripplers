# Newsletter signup and delivery

Updated 24 November 2026 (Asia/Karachi).

The homepage uses the existing database-backed newsletter service: email field,
Subscribe button, explicit consent and a published privacy-policy link. Subscriptions
stay Pending until the recipient confirms the emailed link. Confirmation expires
after 48 hours; unsubscribe remains available. Signing up twice does not create
duplicate subscribers. Orders and newsletter consent are separate.

## Enabled locally

- Published `Site/main` has `newsletterEnabled: true`.
- `Notifications:NewsletterEnabled=true` is in .NET User Secrets.
- Existing Gmail SMTP credentials are reused only on the backend.
- The notification worker allows newsletter confirmation messages through Gmail.
  It checks the pending subscription, current confirmation token and expiry before
  delivery. Superseded, expired or unsubscribed requests are skipped.
- Bulk campaigns remain separately gated. No campaign was queued by activation.
- Existing unrelated draft business settings were preserved, not published. The
  activation command publishes minimal site settings if no site was published.
- No migrations or product, order, stock, courier or credential changes are needed.

Manage subscribers: `/admin/newsletter`. Delivery status: `/admin/notifications`.
Signup and unsubscribe: `/newsletter`. CMS settings: `/admin/content/site`.

## Test in the app

1. Open the HTTPS storefront, scroll to **Stay in the loop**, enter an inbox you
   control, check consent and Subscribe.
2. Check inbox and spam for **Confirm your The Ripplers newsletter subscription**.
   Open the link and click **Confirm newsletter subscription**. The subscriber
   becomes Active in the admin.
3. Open the email's Unsubscribe link and confirm. The subscriber becomes
   Unsubscribed. No newsletter should be sent to that subscription afterward.
4. Inspect notification status in the admin. SMTP acceptance does not prove inbox
   delivery. An uncertain SMTP failure requires manual reconciliation; automatic
   resend is suppressed to avoid duplicates. Do not blindly retry uncertain sends.

Automated tests use disposable PostgreSQL databases and captured/local email
transport. They never send fixtures to real recipients.

## Configuration

Use .NET User Secrets in local development:

```powershell
Set-Location C:\Projects\the-ripplers
& .tools\dotnet\dotnet.exe user-secrets set "Notifications:NewsletterEnabled" "true" --project services/api
```

Existing Gmail SMTP setup remains documented in `order-email-setup.md`; never put
the password into source, chat, screenshots or command output. Restart the API
after configuration changes. The guarded `--enable-newsletter` API offline command
is restricted to Development and a loopback database named `ripplers`. It requires
a published privacy policy and validated Gmail configuration. It changes only the
newsletter setting and CMS revision, and records `Newsletter.OwnerActivated`.

Before local activation, a PostgreSQL custom-format backup was saved at
`.local/backups/newsletter-before-activation-20261124.dump`. Its table of contents
was readable using `pg_restore -l`; this check is not a full disaster-recovery drill.
Do not restore that entire backup over subsequent orders or customer changes.
To stop new signups, disable newsletter collection in the site CMS and publish
that reviewed change; to stop pending confirmation delivery, set
`Notifications:NewsletterEnabled=false` and restart the API.

## Before production

Read `production-launch-review.md`. User Secrets do not configure a Linux host.
Provision secrets through the existing production secret-file mechanism; configure
the final HTTPS origin so email links use the owned domain, not localhost/ngrok.
Existing production startup guards still prohibit checkout and real messaging;
they must be deliberately reviewed and tested as part of the later release.
No such guards were removed here. For bulk campaigns, select a provider and verify
domain authentication, suppression, bounce handling and dispatch approval first.
