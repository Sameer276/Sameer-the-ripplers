using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderFulfillmentAndCod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_order_states",
                schema: "ripplers",
                table: "customer_orders");

            migrationBuilder.AddColumn<int>(
                name: "maximum_delivery_days",
                schema: "ripplers",
                table: "shipping_zones",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "minimum_delivery_days",
                schema: "ripplers",
                table: "shipping_zones",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cod_entries",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    expected = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cod_entries", x => x.id);
                    table.CheckConstraint("ck_cod_entry", "expected >= 0 AND amount >= 0 AND kind IN ('Collection','Failure','Refund','Reconciliation') AND ((kind IN ('Failure','Reconciliation') AND amount = 0) OR (kind IN ('Collection','Refund') AND amount = expected))");
                    table.ForeignKey(
                        name: "FK_cod_entries_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cod_entries_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_actions",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<Guid>(type: "uuid", nullable: false),
                    hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_actions", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_actions_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_actions_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_restocks",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inspection = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_restocks", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_restocks_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_restocks_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_shipments",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    courier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tracking_number = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    shipped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_shipments", x => x.id);
                    table.ForeignKey(
                        name: "FK_order_shipments_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shipment_events",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    @event = table.Column<string>(name: "event", type: "character varying(40)", maxLength: 40, nullable: false),
                    courier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tracking_number = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    shipped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipment_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_shipment_events_customer_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_shipment_events_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "ripplers",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_delivery_window",
                schema: "ripplers",
                table: "shipping_zones",
                sql: "(minimum_delivery_days IS NULL AND maximum_delivery_days IS NULL) OR (minimum_delivery_days IS NOT NULL AND maximum_delivery_days IS NOT NULL AND minimum_delivery_days BETWEEN 0 AND 365 AND maximum_delivery_days BETWEEN minimum_delivery_days AND 365)");

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_created_at_id",
                schema: "ripplers",
                table: "customer_orders",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_orders_payment_state_created_at",
                schema: "ripplers",
                table: "customer_orders",
                columns: new[] { "payment_state", "created_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_order_states",
                schema: "ripplers",
                table: "customer_orders",
                sql: "state IN ('PendingConfirmation','Cancelled','Confirmed','Processing','Packed','Shipped','Delivered','DeliveryFailed','Returned') AND payment_state IN ('Uncollected','Collected','FailedCollection','Refunded') AND currency = 'PKR'");

            migrationBuilder.CreateIndex(
                name: "IX_cod_entries_actor_id",
                schema: "ripplers",
                table: "cod_entries",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_cod_entries_kind_occurred_at",
                schema: "ripplers",
                table: "cod_entries",
                columns: new[] { "kind", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_cod_entries_order_id_kind",
                schema: "ripplers",
                table: "cod_entries",
                columns: new[] { "order_id", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_actions_actor_id",
                schema: "ripplers",
                table: "order_actions",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_actions_order_id_key",
                schema: "ripplers",
                table: "order_actions",
                columns: new[] { "order_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_restocks_actor_id",
                schema: "ripplers",
                table: "order_restocks",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_restocks_order_id",
                schema: "ripplers",
                table: "order_restocks",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_shipments_order_id",
                schema: "ripplers",
                table: "order_shipments",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shipment_events_actor_id",
                schema: "ripplers",
                table: "shipment_events",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_shipment_events_order_id_created_at_id",
                schema: "ripplers",
                table: "shipment_events",
                columns: new[] { "order_id", "created_at", "id" });
            migrationBuilder.Sql("""
                CREATE EXTENSION IF NOT EXISTS pg_trgm;
                CREATE INDEX ix_order_number_search ON ripplers.customer_orders USING gin (number gin_trgm_ops);
                CREATE INDEX ix_order_customer_search ON ripplers.customer_orders USING gin ((delivery_snapshot->'Details'->>'FullName') gin_trgm_ops);
                CREATE INDEX ix_order_phone_search ON ripplers.customer_orders USING gin ((delivery_snapshot->'Details'->>'Phone') gin_trgm_ops);
                CREATE TRIGGER order_actions_append_only BEFORE UPDATE OR DELETE ON ripplers.order_actions FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                CREATE TRIGGER cod_entries_append_only BEFORE UPDATE OR DELETE ON ripplers.cod_entries FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                CREATE TRIGGER shipment_events_append_only BEFORE UPDATE OR DELETE ON ripplers.shipment_events FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                CREATE TRIGGER order_restocks_append_only BEFORE UPDATE OR DELETE ON ripplers.order_restocks FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ripplers.ix_order_number_search; DROP INDEX ripplers.ix_order_customer_search; DROP INDEX ripplers.ix_order_phone_search;");
            migrationBuilder.DropTable(
                name: "cod_entries",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_actions",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_restocks",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "order_shipments",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shipment_events",
                schema: "ripplers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_delivery_window",
                schema: "ripplers",
                table: "shipping_zones");

            migrationBuilder.DropIndex(
                name: "IX_customer_orders_created_at_id",
                schema: "ripplers",
                table: "customer_orders");

            migrationBuilder.DropIndex(
                name: "IX_customer_orders_payment_state_created_at",
                schema: "ripplers",
                table: "customer_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_order_states",
                schema: "ripplers",
                table: "customer_orders");

            migrationBuilder.DropColumn(
                name: "maximum_delivery_days",
                schema: "ripplers",
                table: "shipping_zones");

            migrationBuilder.DropColumn(
                name: "minimum_delivery_days",
                schema: "ripplers",
                table: "shipping_zones");

            migrationBuilder.AddCheckConstraint(
                name: "ck_order_states",
                schema: "ripplers",
                table: "customer_orders",
                sql: "state IN ('PendingConfirmation','Cancelled') AND payment_state = 'Uncollected' AND currency = 'PKR'");
        }
    }
}
