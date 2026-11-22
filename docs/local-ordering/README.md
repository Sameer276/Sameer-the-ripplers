# Temporary local ordering configuration

Owner-authorized for **local development and the temporary ngrok tunnel only**. This is not production deployment or confirmation of real inventory/courier serviceability.

## Applied configuration

- Exactly 58 imported products / 175 non-archived variants receive 10 units each in the separate `LOCAL TEST ONLY - temporary stock` inventory location (1,750 units total). Every addition has an inventory movement and reason. Other products and existing inventory locations are preserved.
- Missing or nonpositive weights use temporary 0.5 kg values; existing positive weights are retained. Packaging uses a temporary 100 grams.
- Existing Pakistan starter-city mappings (34 configured cities) are enabled for local checkout simulation. Other localities/destinations are still subject to backend validation; this is not a complete verified Pakistan courier directory.
- A separately labeled `local-test` simulated courier has Rs. 200/250/350 zone rates, zero COD surcharge, and a placeholder 1–7 day window. These are test values, not quotations or delivery promises. Real Leopards/PostEx/TCS configurations and their rates remain inactive.
- Simulated rates expire after seven days. No valid active rate means the backend rejects new orders after expiry. Do not extend expiry for actual customer sales without real coverage and tariff approval.
- Checkout uses the existing reservation, idempotency, price, COD, shipping, authorization and CSRF validation. Pending confirmation is 30 minutes. No backend validation was disabled.
- The local API startup wrapper `.local/start-ngrok-api.ps1` sets `Checkout:ActivationApproved=true` and `Checkout:LocalTestMode=true` in its process environment. Production startup restrictions remain intact.
- A visible **LOCAL TEST STORE / TEST ORDERS ONLY** announcement identifies this mode. Prices, images, product names, passwords and customer records are unchanged.

## Use the app

1. Visit https://localhost:7080/products or the active ngrok storefront.
2. Choose an imported product, select an available size/color, add it to the bag, and proceed to checkout.
3. Enter your own contact details and an email inbox you control. Email remains optional in the existing form; **provide it to receive a customer confirmation**.
4. Select a configured province/city, enter the address, calculate delivery, and review the server total and clearly labeled local-test service.
5. Place the COD order only for testing. The order and reservation will be saved in the local development database. Do not fulfill these test orders.
6. Review orders at https://localhost:7080/admin/orders and email delivery at https://localhost:7080/admin/notifications.

## Real emails are a separate remaining setup step

Gmail credentials have not yet been entered through the secure local prompt. Emails cannot be delivered until that is done:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\Projects\the-ripplers\scripts\configure-order-email.ps1
```

Enter the password only in that terminal's hidden prompt, then restart the API using the existing local startup wrapper. Place the email test order **after** setup and restart: setup records a cutoff so older orders are not emailed. The outbox worker checks every 15 seconds. Check both store and customer inboxes/spam folders; inspect notification statuses for failures. See [email setup](../order-email-setup.md). Do not paste passwords into chat or commands.

## Backup, idempotency and resetting

- Recoverable backup: `.local/backups/before-local-ordering.dump`. Its archive listing was checked and the archive was successfully restored to an independent disposable PostgreSQL database with 60 product records, then that recovery database was removed.
- `LocalOrderingTestSetup` in commerce settings records original weights, tracking flags, city/zone settings and checkout/shipping profile as a Base64 gzip JSON snapshot, plus the test inventory location/courier IDs. No credentials are in that snapshot.
- The operator command `--configure-local-ordering` requires Development, a loopback PostgreSQL host, the exact `ripplers` database, an existing backup, and the 58/175 source catalog counts. It is transactional and idempotent: rerunning it **never replenishes stock consumed by test orders**. There is no public setup endpoint.
- To stop new orders, disable Checkout in admin shipping settings or remove the process activation flag and restart the API. Disable the `local-test` courier as well.
- Before removing temporary quantities, cancel test orders/release their reservations. Use compensating adjustments at the test inventory location, preserving the movement history. Restore original weights/profile/city/zone fields from the snapshot after reviewing later edits. Keep real courier tariffs disabled until verified.
- Do not restore the entire backup after new orders or other changes unless you explicitly intend to discard those newer records. A targeted reset is safer and should preserve customer accounts, real records and audit history.

## Verification

Backend/runtime build and storefront production build passed. The storefront retains its initial bundle warning (346.10 kB). All 198 backend tests passed, as did 46 focused tests and two desktop/mobile isolated customer/order/notification browser regressions. Live localhost desktop and ngrok mobile review returned a PKR 200 shipping charge, zero test COD surcharge and PKR 1,120 total for the PKR 920 polo, with an enabled order button, no overflow and no page errors. Evidence is recorded in [verification.json](verification.json) and [screenshots](screenshots). These browser checks stop before submitting an order in the real development database; its order count remained zero.

## Email setup still required

The private Gmail setup was not completed during this activation. Order placement is enabled, but real SMTP delivery is not verified or active. Complete `scripts/configure-order-email.ps1` using its hidden local prompt, then restart the API before placing the email-verification order. Use your own inbox in the checkout Email field; it remains optional. Orders placed before the SMTP setup cutoff are not automatically emailed later. See [order email instructions](../order-email-setup.md). No password was written into source or a startup script.
