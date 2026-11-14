using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ShoppingAndCodCheckout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "order_number_seq",
                schema: "ripplers");

            migrationBuilder.CreateTable(
                name: "checkout_discounts",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    minimum_subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    usage_limit = table.Column<int>(type: "integer", nullable: true),
                    uses = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_checkout_discounts", x => x.id);
                    table.CheckConstraint("ck_discount_rules", "kind IN ('Fixed','Percent') AND value > 0 AND (kind <> 'Percent' OR value <= 100) AND minimum_subtotal >= 0 AND uses >= 0 AND (usage_limit IS NULL OR (usage_limit > 0 AND uses <= usage_limit)) AND (starts_at IS NULL OR ends_at IS NULL OR ends_at > starts_at)");
                });

            migrationBuilder.CreateTable(
                name: "shipping_zones",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipping_zones", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shopping_carts",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shopping_carts", x => x.id);
                    table.ForeignKey(
                        name: "FK_shopping_carts_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ripplers",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shipping_rates",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    zone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    shipping_fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    free_shipping_threshold = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    cod_fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipping_rates", x => x.id);
                    table.CheckConstraint("ck_shipping_money", "shipping_fee >= 0 AND cod_fee >= 0 AND (free_shipping_threshold IS NULL OR free_shipping_threshold >= 0)");
                    table.ForeignKey(
                        name: "FK_shipping_rates_shipping_zones_zone_id",
                        column: x => x.zone_id,
                        principalSchema: "ripplers",
                        principalTable: "shipping_zones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shipping_zone_cities",
                schema: "ripplers",
                columns: table => new
                {
                    zone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipping_zone_cities", x => new { x.zone_id, x.city_id });
                    table.ForeignKey(
                        name: "FK_shipping_zone_cities_cities_city_id",
                        column: x => x.city_id,
                        principalSchema: "ripplers",
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_shipping_zone_cities_shipping_zones_zone_id",
                        column: x => x.zone_id,
                        principalSchema: "ripplers",
                        principalTable: "shipping_zones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cart_items",
                schema: "ripplers",
                columns: table => new
                {
                    cart_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    seen_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cart_items", x => new { x.cart_id, x.variant_id });
                    table.CheckConstraint("ck_cart_quantity", "quantity BETWEEN 1 AND 99 AND seen_price >= 0");
                    table.ForeignKey(
                        name: "FK_cart_items_product_variants_variant_id",
                        column: x => x.variant_id,
                        principalSchema: "ripplers",
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cart_items_shopping_carts_cart_id",
                        column: x => x.cart_id,
                        principalSchema: "ripplers",
                        principalTable: "shopping_carts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "checkout_quotes",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cart_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_checkout_quotes", x => x.id);
                    table.ForeignKey(
                        name: "FK_checkout_quotes_shopping_carts_cart_id",
                        column: x => x.cart_id,
                        principalSchema: "ripplers",
                        principalTable: "shopping_carts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "customer_orders",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValueSql: "'RP-' || lpad(nextval('ripplers.order_number_seq')::text, 12, '0')"),
                    cart_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shipping_rate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discount_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                    request_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    phone_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    delivery_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    state = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    payment_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    shipping_fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    cod_fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_orders", x => x.id);
                    table.CheckConstraint("ck_order_states", "state IN ('PendingConfirmation','Cancelled') AND payment_state = 'Uncollected' AND currency = 'PKR'");
                    table.CheckConstraint("ck_order_totals", "subtotal >= 0 AND discount_amount >= 0 AND discount_amount <= subtotal AND shipping_fee >= 0 AND cod_fee >= 0 AND total = subtotal - discount_amount + shipping_fee + cod_fee");
                    table.ForeignKey(
                        name: "FK_customer_orders_checkout_discounts_discount_id",
                        column: x => x.discount_id,
                        principalSchema: "ripplers",
                        principalTable: "checkout_discounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_orders_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "ripplers",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_orders_inventory_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalSchema: "ripplers",
                        principalTable: "inventory_reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_orders_shipping_rates_shipping_rate_id",
                        column: x => x.shipping_rate_id,
                        principalSchema: "ripplers",
                        principalTable: "shipping_rates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_customer_orders_shopping_carts_cart_id",
                        column: x => x.cart_id,
                        principalSchema: "ripplers",
                        principalTable: "shopping_carts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_items",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    options = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    line_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_items", x => x.id);
                    table.CheckConstraint("ck_order_item", "quantity BETWEEN 1 AND 99 AND unit_price > 0 AND line_total = unit_price * quantity");
                    table.ForeignKey(
                        name: "FK_order_items_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_items_product_variants_variant_id",
                        column: x => x.variant_id,
                        principalSchema: "ripplers",
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_status_history",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_status_history", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_status_history_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_status_history_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cart_items_variant_id",
                schema: "ripplers",
                table: "cart_items",
                column: "variant_id");

            migrationBuilder.CreateIndex(
                name: "IX_checkout_discounts_code",
                schema: "ripplers",
                table: "checkout_discounts",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_checkout_quotes_cart_id_expires_at",
                schema: "ripplers",
                table: "checkout_quotes",
                columns: new[] { "cart_id", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_cart_id_idempotency_key",
                schema: "ripplers",
                table: "customer_orders",
                columns: new[] { "cart_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_customer_id",
                schema: "ripplers",
                table: "customer_orders",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_discount_id",
                schema: "ripplers",
                table: "customer_orders",
                column: "discount_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_number",
                schema: "ripplers",
                table: "customer_orders",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_phone_hash_created_at",
                schema: "ripplers",
                table: "customer_orders",
                columns: new[] { "phone_hash", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_reservation_id",
                schema: "ripplers",
                table: "customer_orders",
                column: "reservation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_shipping_rate_id",
                schema: "ripplers",
                table: "customer_orders",
                column: "shipping_rate_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_state_created_at",
                schema: "ripplers",
                table: "customer_orders",
                columns: new[] { "state", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_order_items_order_id_variant_id",
                schema: "ripplers",
                table: "order_items",
                columns: new[] { "order_id", "variant_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_items_variant_id",
                schema: "ripplers",
                table: "order_items",
                column: "variant_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_status_history_actor_id",
                schema: "ripplers",
                table: "order_status_history",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_status_history_order_id_created_at_id",
                schema: "ripplers",
                table: "order_status_history",
                columns: new[] { "order_id", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_shipping_rates_zone_id",
                schema: "ripplers",
                table: "shipping_rates",
                column: "zone_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shipping_zone_cities_city_id",
                schema: "ripplers",
                table: "shipping_zone_cities",
                column: "city_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shopping_carts_customer_id",
                schema: "ripplers",
                table: "shopping_carts",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "IX_shopping_carts_expires_at",
                schema: "ripplers",
                table: "shopping_carts",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_shopping_carts_token_hash",
                schema: "ripplers",
                table: "shopping_carts",
                column: "token_hash",
                unique: true);
            migrationBuilder.Sql("""
                CREATE TRIGGER order_items_append_only BEFORE UPDATE OR DELETE ON ripplers.order_items
                    FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                CREATE TRIGGER order_status_append_only BEFORE UPDATE OR DELETE ON ripplers.order_status_history
                    FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                CREATE FUNCTION ripplers.protect_order_snapshot() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF (to_jsonb(NEW) - ARRAY['state','payment_state','updated_at']) IS DISTINCT FROM
                       (to_jsonb(OLD) - ARRAY['state','payment_state','updated_at']) THEN
                        RAISE EXCEPTION 'Order snapshots are immutable' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER order_snapshot_immutable BEFORE UPDATE ON ripplers.customer_orders
                    FOR EACH ROW EXECUTE FUNCTION ripplers.protect_order_snapshot();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cart_items",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "checkout_quotes",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_items",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_status_history",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shipping_zone_cities",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "customer_orders",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "checkout_discounts",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shipping_rates",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shopping_carts",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shipping_zones",
                schema: "ripplers");

            migrationBuilder.DropSequence(
                name: "order_number_seq",
                schema: "ripplers");
            migrationBuilder.Sql("DROP FUNCTION ripplers.protect_order_snapshot();");
        }
    }
}
