# Three-photo customer reviews

Admin: https://localhost:7080/admin/reviews  
Storefront: https://localhost:7080/#happy-customers

## Administrator workflow

1. Open an existing review or select **Add customer review**.
2. Use **Customer/review images** to select one or several still JPEG, PNG or WebP files. Photos are optional, with a maximum of three and 5 MB (5 × 1024 × 1024 bytes) per new upload.
3. Review the selected thumbnails and counter. Use **Replace photo**, **Remove**, **Move earlier** or **Move later**. The first photo is primary.
4. Save the draft or use **Save & Publish**. Photo changes are staged until Save; Cancel discards staged photo changes. Private originals remain in Garage and public previews use processed derivatives.

When photo changes are being saved, the review stays draft until uploads and ordering finish. If a request fails, successful steps remain saved as a draft and can be retried. Failed batch uploads queue any completed temporary files for cleanup and do not persist a partial batch. Review mutations retain existing HTTPS, admin authorization, CSRF and version checks.

## Public gallery

- Existing card design, 4:3 image frame, centered cover crop, review text, ratings and product association remain intact.
- Zero-photo reviews have no image wrapper; one-photo reviews have no image navigation controls.
- Two/three-photo reviews have subtle previous/next buttons and a photo counter, cycling through the ordered images.
- Mobile horizontal swipes within a multi-photo frame change photos without scrolling the parent reviews rail. Swiping elsewhere still uses the existing reviews carousel.
- Arrow keys on photo controls navigate the gallery independently. Images can still be opened using their link.
- Reserved image dimensions keep the card height stable when changing photos. Only the active photo is displayed.

## Storage and migration

`20261121195819_ReviewImageGallery` adds `ripplers.customer_review_images` with review ownership, stable image ID, display order, private original key and processed-source metadata. It copies each existing photo before removing the old single-photo columns. No original or derivative storage object is moved or replaced by migration.

A check constrains order to 0–2; a deferred unique `(review_id, display_order)` constraint enforces three slots while allowing transactional reordering. The review row is locked for every image mutation to prevent concurrent additions exceeding the limit. Cleanup queues only the removed/replaced review's owned objects through the existing catalog outbox. Product media are not modified.

Applied to confirmed local database `127.0.0.1/ripplers`. Before/after fingerprints matched for all four existing review records and both existing photo IDs/storage references. The backup is `.local/backups/reviews-before-gallery.dump`; its PostgreSQL archive listing was verified before migration. No genuine customer records or product data were changed.

Downgrading restores a single photo to the old fields, but deliberately refuses to proceed if any review has multiple photos, preventing silent loss of extra images. Export/resolve those photos or restore a verified backup before any downgrade.

## API additions

- `POST /api/v1/admin/reviews/{id}/images`: append 1–3 multipart files, subject to remaining slots.
- `PUT /api/v1/admin/reviews/{id}/images/{imageId}`: replace exactly one owned image, preserving its slot.
- `DELETE /api/v1/admin/reviews/{id}/images/{imageId}`: remove one owned image and normalize order.
- `PUT /api/v1/admin/reviews/{id}/images/order`: `{ "imageIds": [...] }`, containing every current image exactly once.

These mutations require the existing quoted `If-Match` review version. Review DTOs now include ordered `images: [{id,imageUrl,displayOrder}]`. `imageUrl` remains available as the primary image for compatibility. Existing single-image endpoints remain supported. Public image requests still enforce publication and never serve originals or private keys. Pagination uses a bounded five queries even with product and image associations.

## Verification

- Release API and test-host builds passed with zero warnings/errors.
- Ten focused PostgreSQL/Garage review tests passed, including 0–3 photos, fourth-photo rejection, per-file size validation, ordering, replacement, removal/deletion, failed-batch compensation, concurrent uploads and preservation through the migration.
- Complete backend suite: **188 passed**, zero failed/skipped.
- Admin workflow: **2 passed**, desktop/mobile, using disposable PostgreSQL and Garage namespaces. Covers multi-select preview, fourth-photo rejection, replacement of pending and saved photos, moving, removal, save/reload, publication and public hiding.
- Complete storefront desktop/mobile browser suite: **140 passed, 4 existing large-catalog skips**. Gallery-specific cases include 0/1/2/3 photos, portrait/landscape crops, stable frame height, keyboard controls, touch swipes independent of the main rail and WCAG A/AA checks. Instagram, hero and product regression coverage also passed.
- Both Angular production builds passed. Existing initial bundle budget warnings remain: storefront 345.93 kB and admin 305.49 kB against 300 kB budgets.
- Real local-store checks at 1440/1920/768/375px: migrated images accessible, no page errors or horizontal overflow. Multi-photo scenarios use isolated test fixtures; no extra images were added to the live local reviews.

Screenshots: [Admin desktop](admin-editor-desktop.png), [admin mobile](admin-editor-mobile.png), [gallery desktop](gallery-desktop.png), [gallery mobile](gallery-mobile.png). Fixture screenshots are clearly labeled TEST ONLY, not real customer endorsements.

No deployment, checkout activation, provisional rate activation or credential changes.
