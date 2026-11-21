# Customer reviews management

The current review gallery supports **up to three ordered photos**, maximum **5 MB per new photo**. See [Three-photo enhancement](reviews/gallery.md) for migration, controls, endpoints and current verification results.

## Access and workflow

- Admin: https://localhost:7080/admin/reviews
- Storefront: https://localhost:7080/
- Open **Reviews** in the existing administration sidebar. Existing administrator authentication is required.

1. Select **Add customer review**.
2. Enter genuine customer feedback: customer name, title, description and a 1–5 star rating.
3. Optionally upload an image, search for an existing associated product, set the review date and set display order. Lower display orders appear first; ties use newest creation date first.
4. Use **Save** with publishing unchecked to keep a draft, or **Save & Publish** after approval. The image preview is available before saving.
5. Search/filter the listing to edit, publish, unpublish or delete reviews. Cancel exits the editor; unsaved changes prompt before navigation.
6. Published feedback appears in **Happy Customers**, below Instagram and above the newsletter. Edits and unpublishing take effect on the next public fetch without redeployment.

Reviews are entered manually by administrators. They do not carry a Verified Purchase claim. No testimonials were seeded into the development store.

## Implemented behavior

- PostgreSQL persistence, nullable association to the existing product entity, modification auditing and optimistic concurrency.
- Required name (100 characters), title (150), description (2000), rating (1–5); backend and form validation.
- Optional review date, nonnegative display order and up to three ordered images. Secure uploads reuse the existing Garage/catalog image pipeline: JPEG, PNG or WebP, maximum 5 MB per image. Originals remain private; processed derivatives are served through visibility-checked review image endpoints. Replaced/deleted assets use the existing cleanup outbox.
- Public product footers only expose eligible published products. Deleted associated products leave the review intact with no product association.
- Three cards on desktop, two on tablets and one on mobile; consistent heights, optional photo/product footer, scrollable long descriptions, arrows, counter, touch scrolling and keyboard navigation. No carousel autoplay or extra dependency.
- Empty, loading and retry states. Existing hero, Instagram, product sections and newsletter remain in place.
- Review endpoints use `Cache-Control: no-store` so unpublished content is not retained by an application response cache. An already open homepage refreshes feedback when the document becomes visible again.

## Database migration

`20261121182630_CustomerReviews` creates `ripplers.customer_reviews`, validation checks, the product foreign key (`ON DELETE SET NULL`) and pagination/publication indexes.

Applied successfully to the existing local development database at `127.0.0.1`, database `ripplers`. Verification found this as the latest migration and **zero review records**. Existing products, inventory, customers, orders and credentials were not modified by the migration.

## API

All routes follow the existing `/api/v1` convention and return DTOs.

| Method | Route | Purpose |
| --- | --- | --- |
| GET | `/api/v1/reviews?page=1&pageSize=12` | Published reviews, ordered and paginated |
| GET | `/api/v1/reviews/{id}/image?imageId={imageId}` | Current image of a published review |
| GET | `/api/v1/admin/reviews?q=&status=Draft&page=1&pageSize=20` | Search/filter/list |
| GET | `/api/v1/admin/reviews/products?q=` | Search existing product associations |
| GET | `/api/v1/admin/reviews/{id}` | Editor data, including version |
| POST | `/api/v1/admin/reviews` | Create |
| PUT | `/api/v1/admin/reviews/{id}` | Edit |
| PATCH | `/api/v1/admin/reviews/{id}/publish` | Set `isPublished` |
| DELETE | `/api/v1/admin/reviews/{id}` | Delete review |
| POST / DELETE | `/api/v1/admin/reviews/{id}/image` | Upload/remove image |
| GET | `/api/v1/admin/reviews/{id}/image?imageId={imageId}` | Authenticated draft image preview |

Admin routes enforce existing admin authorization, HTTPS and CSRF protection. Mutations of existing reviews require `If-Match` with the quoted DTO version; missing/stale versions receive 428/412. Public routes never expose private storage keys or draft reviews/images.

## Changed areas

- Backend: `Modules/Reviews/{CustomerReview,ReviewService,ReviewEndpoints}.cs`, `Program.cs`, `RipplersDbContext.cs`, `FoundationMapping.cs` and generated migration/snapshot.
- Admin: `reviews/reviews.{ts,html,scss}`, lazy route and navigation entry.
- Storefront: `home/happy-customers.{ts,html,scss}`, homepage placement and the server's strict public API proxy allowlist.
- Tests: `ReviewTests.cs`, disposable fixture image cleanup, admin workflow and catalog carousel browser specifications.

## Initial implementation verification results (before the gallery enhancement)

- Release backend build: passed, zero warnings/errors.
- Complete PostgreSQL backend suite: **185 passed, zero failed/skipped**. Includes review authorization/CSRF, required-field validation, draft/public visibility, CRUD, concurrency, image security, product deletion behavior and bounded query count.
- Complete catalog desktop/mobile browser suite: **138 passed, 4 skipped**. Skips are existing large-catalog-only scenarios. Includes carousel geometry, pagination, keyboard behavior, accessibility and existing storefront regression coverage.
- Real PostgreSQL admin review workflow browser tests: **2 passed**, desktop and mobile. Create draft → image upload → associate product → publish → homepage display → edit → unpublish → delete. All test content stayed in disposable database/storage fixtures.
- Both Angular production builds passed. Existing initial bundle budget warnings remain: storefront **345.93 kB**, admin **305.49 kB**, against 300 kB budgets. No new Lighthouse score is claimed.
- Read-only real-browser checks against the running local store: desktop/mobile empty state displayed; public API 200 with `no-store`; anonymous admin API 401; no page errors or horizontal overflow.

## Screenshots

Workflow screenshots contain clearly labeled isolated TEST ONLY data, not genuine endorsements:

- [Admin editor desktop](reviews/admin-editor-desktop.png), [mobile](reviews/admin-editor-mobile.png)
- [Admin listing desktop](reviews/admin-list-desktop.png), [mobile](reviews/admin-list-mobile.png)
- [Database-backed homepage desktop](reviews/homepage-desktop.png), [mobile](reviews/homepage-mobile.png)
- [Three-card desktop layout](reviews/layout-desktop-1440.png), [two-card tablet](reviews/layout-desktop-900.png), [one-card mobile](reviews/layout-mobile-390.png)
- [Actual local empty state desktop](reviews/live-empty-desktop.png), [mobile](reviews/live-empty-mobile.png)

No deployment, checkout activation, shipping-rate activation or credential change was performed. Genuine approved feedback and permission to use any customer photos remain business inputs for the administrator.
