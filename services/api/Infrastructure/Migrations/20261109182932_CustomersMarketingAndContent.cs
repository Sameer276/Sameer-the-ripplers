using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CustomersMarketingAndContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account_deletion_requests",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    review = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reviewed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_deletion_requests", x => x.id);
                    table.CheckConstraint("ck_deletion_status", "status IN ('Pending','Reviewed','Withdrawn')");
                    table.ForeignKey(
                        name: "FK_account_deletion_requests_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ripplers",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_account_deletion_requests_users_reviewed_by_id",
                        column: x => x.reviewed_by_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "content_documents",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    slug = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    draft_json = table.Column<string>(type: "jsonb", nullable: false),
                    published_json = table.Column<string>(type: "jsonb", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    archived = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_documents", x => x.id);
                    table.CheckConstraint("ck_content_kind", "kind IN ('Page','Banner','Site')");
                });

            migrationBuilder.CreateTable(
                name: "coupon_categories",
                schema: "ripplers",
                columns: table => new
                {
                    discount_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coupon_categories", x => new { x.discount_id, x.category_id });
                    table.ForeignKey(
                        name: "FK_coupon_categories_categories_category_id",
                        column: x => x.category_id,
                        principalSchema: "ripplers",
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_coupon_categories_checkout_discounts_discount_id",
                        column: x => x.discount_id,
                        principalSchema: "ripplers",
                        principalTable: "checkout_discounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "coupon_products",
                schema: "ripplers",
                columns: table => new
                {
                    discount_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coupon_products", x => new { x.discount_id, x.product_id });
                    table.ForeignKey(
                        name: "FK_coupon_products_checkout_discounts_discount_id",
                        column: x => x.discount_id,
                        principalSchema: "ripplers",
                        principalTable: "checkout_discounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_coupon_products_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "ripplers",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "customer_order_links",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cart_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_order_links", x => x.id);
                    table.ForeignKey(
                        name: "FK_customer_order_links_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_order_links_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ripplers",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_order_links_shopping_carts_cart_id",
                        column: x => x.cart_id,
                        principalSchema: "ripplers",
                        principalTable: "shopping_carts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "customer_wishlist",
                schema: "ripplers",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_wishlist", x => new { x.customer_id, x.product_id });
                    table.ForeignKey(
                        name: "FK_customer_wishlist_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ripplers",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_wishlist_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "ripplers",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "newsletter_subscriptions",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consent_text = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    confirm_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    unsubscribe_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    protected_unsubscribe_token = table.Column<string>(type: "text", nullable: false),
                    confirmation_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    unsubscribed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_newsletter_subscriptions", x => x.id);
                    table.CheckConstraint("ck_newsletter_status", "status IN ('Pending','Active','Unsubscribed')");
                });

            migrationBuilder.CreateTable(
                name: "notification_campaigns",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    body = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_campaigns", x => x.id);
                    table.CheckConstraint("ck_campaign_status", "status IN ('Draft','Queued')");
                });

            migrationBuilder.CreateTable(
                name: "notification_deliveries",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    outbox_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    protected_content = table.Column<string>(type: "text", nullable: true),
                    delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_deliveries", x => x.id);
                    table.CheckConstraint("ck_delivery_status", "status IN ('Queued','Blocked','Local','Sent','Skipped','Failed')");
                    table.ForeignKey(
                        name: "FK_notification_deliveries_outbox_messages_outbox_id",
                        column: x => x.outbox_id,
                        principalSchema: "ripplers",
                        principalTable: "outbox_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_tracking_grants",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_tracking_grants", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_tracking_grants_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "password_recovery",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    stamp_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_recovery", x => x.id);
                    table.ForeignKey(
                        name: "FK_password_recovery_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "content_assets",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    master_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sources_json = table.Column<string>(type: "jsonb", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_assets", x => x.id);
                    table.ForeignKey(
                        name: "FK_content_assets_content_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "ripplers",
                        principalTable: "content_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_account_deletion_requests_customer_id",
                schema: "ripplers",
                table: "account_deletion_requests",
                column: "customer_id",
                unique: true,
                filter: "status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_account_deletion_requests_reviewed_by_id",
                schema: "ripplers",
                table: "account_deletion_requests",
                column: "reviewed_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_content_assets_document_id",
                schema: "ripplers",
                table: "content_assets",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "IX_content_documents_kind_published_at",
                schema: "ripplers",
                table: "content_documents",
                columns: new[] { "kind", "published_at" },
                filter: "published_json IS NOT NULL AND NOT archived");

            migrationBuilder.CreateIndex(
                name: "IX_content_documents_kind_slug",
                schema: "ripplers",
                table: "content_documents",
                columns: new[] { "kind", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coupon_categories_category_id",
                schema: "ripplers",
                table: "coupon_categories",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_coupon_products_product_id",
                schema: "ripplers",
                table: "coupon_products",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_order_links_cart_id",
                schema: "ripplers",
                table: "customer_order_links",
                column: "cart_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_order_links_customer_id_created_at",
                schema: "ripplers",
                table: "customer_order_links",
                columns: new[] { "customer_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_order_links_order_id",
                schema: "ripplers",
                table: "customer_order_links",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_wishlist_product_id",
                schema: "ripplers",
                table: "customer_wishlist",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_newsletter_subscriptions_email_hash",
                schema: "ripplers",
                table: "newsletter_subscriptions",
                column: "email_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_newsletter_subscriptions_status_created_at",
                schema: "ripplers",
                table: "newsletter_subscriptions",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_deliveries_outbox_id",
                schema: "ripplers",
                table: "notification_deliveries",
                column: "outbox_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_deliveries_status_created_at",
                schema: "ripplers",
                table: "notification_deliveries",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_order_tracking_grants_order_id",
                schema: "ripplers",
                table: "order_tracking_grants",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_tracking_grants_token_hash",
                schema: "ripplers",
                table: "order_tracking_grants",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_password_recovery_token_hash",
                schema: "ripplers",
                table: "password_recovery",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_password_recovery_user_id_created_at",
                schema: "ripplers",
                table: "password_recovery",
                columns: new[] { "user_id", "created_at" });
            migrationBuilder.Sql("""
                CREATE INDEX ix_customer_name_search ON ripplers.customers USING gin (name gin_trgm_ops);
                CREATE INDEX ix_customer_email_search ON ripplers.customers USING gin (email gin_trgm_ops);
                CREATE INDEX ix_customer_phone_search ON ripplers.customers USING gin (phone gin_trgm_ops);
                CREATE INDEX ix_customer_admin_page ON ripplers.customers (created_at DESC,id);
                CREATE INDEX ix_content_admin_page ON ripplers.content_documents (kind,updated_at DESC,id);
                CREATE TRIGGER customer_order_links_append_only BEFORE UPDATE OR DELETE ON ripplers.customer_order_links FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_deletion_requests",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "content_assets",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "coupon_categories",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "coupon_products",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "customer_order_links",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "customer_wishlist",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "newsletter_subscriptions",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "notification_campaigns",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "notification_deliveries",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_tracking_grants",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "password_recovery",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "content_documents",
                schema: "ripplers");
        }
    }
}
