# Pakistan shipping configuration and verification

Reviewed **12 November 2026, Asia/Karachi**. Live checkout remains disabled.
This continues the existing shipping module; it does not deploy the store or
approve any courier contract, coverage or charge.

## Current development configuration

Open [Shipping administration](https://localhost:7080/admin/shipping) using your
existing administrator account. The API and trusted localhost certificate must
be available. Storefront: https://localhost:7080/ (same-origin HTTPS proxy), or
http://localhost:4200/ for the direct SSR preview. Admin login:
https://localhost:7080/admin/login.

| Setting | Saved state |
| --- | --- |
| Origin / country / currency / payment | Lahore / Pakistan (`PK`) / PKR / Cash on Delivery |
| Regions | Punjab, Sindh, Khyber Pakhtunkhwa, Balochistan, Islamabad Capital Territory, Azad Jammu and Kashmir, Gilgit-Baltistan |
| Directory | 34 starter cities, all disabled; no localities or verified coverage |
| Zone A | Major cities; provisional customer shipping charge Rs. 200; disabled |
| Zone B | Other serviced cities; provisional charge Rs. 250; disabled |
| Zone C | Remote and extended-service areas; provisional charge Rs. 350; disabled |
| Couriers | Leopards priority 1, PostEx priority 2, TCS priority 3; all disabled |
| Tariffs | Three legacy zone templates and nine courier/zone drafts; all inactive, unapproved |
| Unset approvals | Packaging weight, tariff weight rules, COD terms, validity dates, coverage, delivery windows |
| Checkout | Disabled in database; application activation approval remains false |

The five proposed Zone A cities are Lahore, Karachi, Islamabad, Rawalpindi and
Faisalabad; the other 29 starter cities are proposed Zone B. Zone C initially
has no assigned destinations. These are editable geographic groupings, not
claims that any courier services them. The customer-facing destination list
contains no enabled cities at this point.

The [versioned starter dataset](../services/api/Data/pakistan-shipping.json)
records its source and explicitly states that it is not exhaustive. Pakistan's
[PBS GIS resources](https://www.pbs.gov.pk/gis/) provide administrative geography;
they do not establish courier coverage. Courier marketing statements are not
substitutes for a dated merchant coverage file or contract.

## Entering actual courier information later

1. Obtain a merchant rate card and exact serviceable city/locality list for
   dispatch from Lahore. Record courier service names, exclusions, validity
   dates, written verification reference and the operator who checked them.
   Keep routing, zones, coverage and tariffs disabled during entry.
2. In **Nationwide shipping workbench**, review candidate courier names, notes
   and routing priorities. Lower numbers select the first eligible courier;
   this is not a cheapest-rate optimizer or an automatic booking integration.
3. Expand **Import a verified city/locality directory**. Upload a UTF-8 JSON
   file with a source reference and at most 500 rows per batch (UI file limit
   1 MiB). Use stable lowercase city/locality codes. Imports are transactional
   and idempotent; new records start disabled. They do not rewrite existing
   customer addresses, rename established identities, change postal codes or
   infer coverage. Reassignment conflicts require review.
4. Search the destination and select **Manage**. Enable only destinations you
   explicitly approve. Where localities are registered for a city, checkout
   requires an enabled registered locality; free text cannot bypass this rule.
   A configured postal code must match. Avoid claiming city-wide coverage when
   a courier confirms only specific localities.
5. Use **Refresh settings** in the upper shipping settings panel after preparing
   or importing destinations. Edit Zone A/B/C there to assign a city default,
   delivery window and enabled state. Save without enabling checkout. Reload
   the page when changing zones so both editors display current metadata.
6. In the workbench, record coverage for each courier and city/locality.
   Explicit city-wide scope requires courier confirmation. Set verification
   evidence and an expiry date. Choose a **Coverage shipping-zone override**
   for a remote locality (for example Zone C) without moving its whole city.
   A specific locality record, even disabled or expired, shadows that courier's
   city-wide record; it cannot fall back around an exclusion. Another courier
   still needs its own valid coverage.
7. Edit each relevant courier tariff. Enter the actual approved customer-facing
   base charge, included grams, additional weight step and charge, maximum
   parcel grams, fixed COD charge, COD percentage and its basis, optional
   free-shipping threshold, evidence and effective dates. Explicitly verify
   COD charges even when an approved charge is zero. Blank weight/COD terms
   cannot become an approved active tariff. Replace provisional store charges
   only with your decisions; the current Rs. 200/250/350 are not quotations.
8. Weigh the actual packaging and every physical variant. Save packaging grams
   in the workbench and variant kilograms in the product editor. Explicit zero
   packaging is supported only if verified product weights include packaging.
   Missing product weight or packaging approval blocks checkout calculations.
9. Use **Compare configured couriers** for a selected city/locality, parcel grams
   and merchandise value after discounts. It uses backend calculations and
   shows eligibility reasons for disabled, expired, unverified or overweight
   services. It creates no cart, reservation or order. The comparison total is
   merchandise plus shipping plus COD, not the courier's cost to your business.
10. Review evidence and business policies before any separately authorized
    activation. This verification does **not** authorize enabling couriers,
    rates, zones or live checkout in the development store.

Example import structure, for format illustration only; these are synthetic
names, not serviceable destinations or a file to import into the actual store:

```json
{
  "source": "TEST ONLY format illustration; replace with dated courier reference",
  "rows": [
    {
      "provinceCode": "PK-PB",
      "cityCode": "test-only-city",
      "city": "TEST ONLY City",
      "localityCode": "test-only-sector",
      "locality": "TEST ONLY Sector"
    }
  ]
}
```

Supported region codes: `PK-PB`, `PK-SD`, `PK-KP`, `PK-BA`, `PK-ICT`, `PK-AJK`,
`PK-GB`. `postalCode` is optional; if supplied it must be five digits and verified.
Omit locality fields for a city-only row. The importer does not automatically
assign zones to imported destinations. The localities/coverage editor currently
loads at most 500 records per city; larger per-city directories need pagination
before importing them for operational use.

## Calculation and safety behavior

Parcel grams = ceiling(sum of variant kilograms × quantities × 1000) + approved
packaging grams. A tariff charges its base fee plus a rounded-up additional
weight step for each increment beyond included grams. Over-maximum parcels fail.
An optional free-shipping threshold uses merchandise after discounts. COD is
fixed COD fee + percentage of discounted merchandise, optionally including
shipping. PKR money rounds to two decimal places. Shipping windows are configured
zone estimates; business/calendar days, cutoff and handling promises need policy
wording approved by the owner.

For example, **isolated synthetic tests only** use base Rs. 200/500 g, another
Rs. 50 per 500 g, maximum 2000 g, fixed COD Rs. 15 plus 2% of merchandise. At
600 g and Rs. 1000 merchandise, shipping is Rs. 250, COD Rs. 35 and total Rs.
1285. These are test assertions, not proposed additional business charges.

National checkout requires an enabled city/locality, enabled zone with delivery
window, enabled courier, verified unexpired coverage, approved active tariff
within effective dates, and supported parcel weight. Unsupported destinations
fail server-side before order creation/reservation. The request cannot supply a
foreign country or override shipping totals; the profile is fixed to PK.

Configuration writes require administrator authorization, HTTPS, CSRF and
optimistic concurrency (`If-Match` for edited records). They write audit history.
A shared PostgreSQL configuration lock serializes edits with final order
revalidation. Changes invalidate stale quotes through version fingerprints;
customers must obtain a fresh quote. Orders retain frozen shipping details.
No public shipping configuration cache bypasses current database state.

Legacy orders and isolated legacy tests remain compatible when no national
profile exists. The actual development database has that profile, so national
eligibility cannot fall back to legacy flat zone rates.

## Business information still required

- Signed merchant terms and approved coverage/exclusion files from the chosen
  courier(s), including remote localities, collection limits and pickup details.
- Full Lahore dispatch/return address, pickup contact, cutoff and fulfillment
  procedures. Lahore city alone is not a pickup arrangement.
- Actual weight slabs, maximum weight, rounding/billing basis and customer
  shipping charges; COD fixed/percentage terms and whether shipping is included.
- Fuel, taxes, remote surcharges, return-to-origin fees and responsibility for
  each charge. There is no automatic separate surcharge/tax engine or volumetric
  weight calculation; a contract requiring these needs reviewed follow-up.
- Delivery windows, definition of days, exclusions, free-shipping policy if any,
  packaging weights and verified physical weights for saleable variants.
- Pending-confirmation stock-hold window and manual COD confirmation,
  reconciliation, failed-delivery and return procedures.

Courier API booking, labels, courier tracking/webhooks, settlement imports,
merchant COD value caps and automated contract/coverage refresh are not
implemented by this configuration. Existing manual order/shipping/COD operations
remain available. Compare actual merchant offers; no courier is contracted here.

## Evidence and repeatable verification

See [verification results](shipping-verification-results.md),
[machine-readable checks](verification/shipping-configuration-checks.json) and
[shipping screenshots](visual-qa/shipping/README.md). Browser orders and enabled
synthetic rates exist only inside disposable PostgreSQL fixtures, never in the
development store. Tests do not use or change the owner's account.

The additive migration is `20261110212829_NationalShipping`. The existing
`scripts/migrate.ps1` applies pending migrations using the configured development
database. `scripts/prepare-pakistan-shipping.ps1` is idempotent and preserves an
existing national profile. Both have already run; do not reset the database or
repeat setup to overwrite reviewed configuration.
