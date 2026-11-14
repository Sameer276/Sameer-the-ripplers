# Pakistan Cash on Delivery checkout

Status: the cart, quote, COD placement, cancellation and pending-expiry foundations
are implemented in Phase 7; see [implementation and verification](phase-7-results.md).
Confirmation, fulfillment and COD collection are implemented in Phase 8; see
[the current lifecycle and verification](phase-8-results.md). Live checkout remains
disabled pending explicit owner approval.
Pakistan, PKR, guest checkout, and COD-only payments are fixed requirements.
No online gateway is included or planned for version 1.

## Input and validation contract

Collect full name, mobile, optional email, province, city, area/locality, complete
street address, optional postal code, and optional address instructions. Use verified
geographic IDs, validate city/province membership and configured delivery coverage,
and store an immutable address snapshot on the order. Keep instructions length-bounded
and treat them as text. Confirm stock/size/color/quantity in the summary.

Proposed phone input normalization accepts common `03xxxxxxxxx`, `923xxxxxxxxx`,
and `+923xxxxxxxxx` representations, removes only approved formatting separators,
and stores `+923xxxxxxxxx` (E.164). Validate the complete input; reject extra digits,
letters, extensions, and non-Pakistan numbers. Validate mobile numbering rules with
an authoritative source/maintained phone library during implementation. Normalizing
a phone number does not prove possession. Verification remains optional unless a
configured SMS provider and business rules explicitly enable it.

## Repricing and placement protocol

1. A server-owned or guest-token-scoped cart records variant IDs and quantities.
2. Quote endpoint reads current catalog, available stock, eligible discounts,
   shipping zones/rates, COD fee, tax rules and rounding. No user-supplied total is trusted.
3. UI shows each amount in PKR and explains changes. A quote is not a stock reservation.
4. Place endpoint accepts shipping input, variant quantities/cart revision,
   optional discount code, and `Idempotency-Key`; payment method must be COD.
5. Backend applies per-IP/phone/cart throttles, abuse checks and delivery eligibility.
   Phone verification is required only when configured and enabled.
6. In one PostgreSQL transaction, claim scoped idempotency key, lock affected stock
   and discount/rate rows in a stable order, recompute authoritative totals, reject
   a changed quote for customer reconfirmation, reserve stock conditionally, create
   order/address/item/price snapshots, append history/movements/redemption/outbox,
   and save the idempotency response. Roll back all side effects on failure.
7. Same key + same canonical request returns the original order result. Same key +
   different request returns 409. Unique keys plus database constraints handle races.
   A timeout/retry must never create a second order or reserve twice.
8. Return order number and an opaque high-entropy confirmation/tracking token.
   Notifications use an outbox after commit; no provider calls hold database locks.

Guest identity uses an opaque scoped token and hashed storage, not a guessed email.
Bind idempotency to that scope; a reused key must not disclose another customer's
order. Decide key retention with retry and reservation policies before checkout ships.
Never include addresses/phone numbers in URLs, shared caches, or ordinary logs.

## State transitions (pending/cancelled implemented; later fulfillment planned)

| Current state | Allowed next state | Stock effect |
| --- | --- | --- |
| Pending Confirmation | Confirmed / Cancelled | Reserve on placement; release on cancellation/approved expiry |
| Confirmed | Processing / Cancelled | Already committed on confirmation; reverse on cancellation |
| Processing | Packed / Cancelled | Retain commitment or reverse |
| Packed | Shipped / Cancelled | Retain commitment or reverse before shipment |
| Shipped | Delivered / DeliveryFailed / Returned | Already committed; do not blindly restock |
| DeliveryFailed | Shipped / Returned | Retain commitment; never use unshipped cancellation |
| Delivered | Returned | Restock only after inspected return decision |
| Cancelled | none | Terminal; do not double-release |
| Returned | none | Terminal order state; separate return/refund ledger |

Fulfillment state is separate (Unfulfilled/Packed/Shipped/Delivered/Returned as
applicable), as is COD payment state. COD starts **Uncollected**. Order placement,
confirmation, packing, or shipping never marks money collected. **Collected** requires
an authorized recorded collection with amount/reference/time. Failed collection is
an explicit event, and a refund requires a prior collection and a reconciled ledger.
Keep transition history and record the actor/reason. Require idempotent operation IDs
for both status changes and money/stock events.

## Reservation lifecycle and shipping

Order reservations expire according to an approved configurable pending-confirmation
window; no business timeout is assumed in Phase 1. The release worker takes locks,
rechecks state and expiry using UTC, transitions pending order to Cancelled with an
expiry reason, releases exactly once, reverses eligible discount usage, and writes
an outbox event. Confirmation and expiry racing must lock the same order/reservations.
Confirmation commits `on_hand -= quantity` and `reserved -= quantity` atomically.
Confirmed orders retain their committed allocation; unshipped cancellation reverses it. Returns
must pass inspection before any positive stock adjustment. Initial release prohibits
overselling/backorders. Guest cart expiration alone does not alter stock.

Admins configure zones, city coverage, delivery charge, COD fee, optional
free shipping threshold and estimated delivery windows. Rate priority, effective
date scheduling and separate tax calculation are outside the current scope. Unconfigured delivery
rules disable checkout for that destination; they do not default to free delivery.
No courier names/rates are hardcoded. The current `ICourierProvider` contract supports future tracking adapters.
Manual shipment records do not call any provider. No external integration is approved.

## Tests required before accepting an order

Real PostgreSQL integration tests cover last-unit concurrent checkouts, repeated
keys, changed payloads, transaction rollback, discount limit races, quote changes,
unsupported destinations, cancellation/expiry races, shipment/cancellation races,
stock release exactly once, and COD remaining uncollected until explicit collection.
Browser journeys cover guest address validation, variant/cart changes, quote review,
retry after timeout, confirmation, and inaccessible order tracking by other users.
