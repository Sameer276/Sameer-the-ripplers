using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NationalShipping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_shipping_rates_zone_id",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.AddColumn<string>(
                name: "code",
                schema: "ripplers",
                table: "shipping_zones",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "additional_weight_fee",
                schema: "ripplers",
                table: "shipping_rates",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "approved",
                schema: "ripplers",
                table: "shipping_rates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "base_weight_grams",
                schema: "ripplers",
                table: "shipping_rates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "cod_configured",
                schema: "ripplers",
                table: "shipping_rates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "cod_includes_shipping",
                schema: "ripplers",
                table: "shipping_rates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "cod_percent",
                schema: "ripplers",
                table: "shipping_rates",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "courier_id",
                schema: "ripplers",
                table: "shipping_rates",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "effective_from",
                schema: "ripplers",
                table: "shipping_rates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "effective_until",
                schema: "ripplers",
                table: "shipping_rates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "evidence",
                schema: "ripplers",
                table: "shipping_rates",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "maximum_weight_grams",
                schema: "ripplers",
                table: "shipping_rates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service",
                schema: "ripplers",
                table: "shipping_rates",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "step_weight_grams",
                schema: "ripplers",
                table: "shipping_rates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "code",
                schema: "ripplers",
                table: "provinces",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "code",
                schema: "ripplers",
                table: "cities",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "enabled",
                schema: "ripplers",
                table: "cities",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "source",
                schema: "ripplers",
                table: "cities",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "delivery_localities",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    source = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_delivery_localities", x => x.id);
                    table.UniqueConstraint("AK_delivery_localities_id_city_id", x => new { x.id, x.city_id });
                    table.ForeignKey(
                        name: "FK_delivery_localities_cities_city_id",
                        column: x => x.city_id,
                        principalSchema: "ripplers",
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shipping_couriers",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipping_couriers", x => x.id);
                    table.CheckConstraint("ck_courier_priority", "priority BETWEEN 1 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "courier_coverage",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    zone_id = table.Column<Guid>(type: "uuid", nullable: true),
                    courier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    locality_id = table.Column<Guid>(type: "uuid", nullable: true),
                    city_wide = table.Column<bool>(type: "boolean", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    verified = table.Column<bool>(type: "boolean", nullable: false),
                    evidence = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    valid_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courier_coverage", x => x.id);
                    table.CheckConstraint("ck_coverage_scope", "(city_wide AND locality_id IS NULL) OR (NOT city_wide AND locality_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_courier_coverage_cities_city_id",
                        column: x => x.city_id,
                        principalSchema: "ripplers",
                        principalTable: "cities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_courier_coverage_delivery_localities_locality_id_city_id",
                        columns: x => new { x.locality_id, x.city_id },
                        principalSchema: "ripplers",
                        principalTable: "delivery_localities",
                        principalColumns: new[] { "id", "city_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_courier_coverage_shipping_couriers_courier_id",
                        column: x => x.courier_id,
                        principalSchema: "ripplers",
                        principalTable: "shipping_couriers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_courier_coverage_shipping_zones_zone_id",
                        column: x => x.zone_id,
                        principalSchema: "ripplers",
                        principalTable: "shipping_zones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_shipping_zones_code",
                schema: "ripplers",
                table: "shipping_zones",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shipping_rates_courier_id",
                schema: "ripplers",
                table: "shipping_rates",
                column: "courier_id");

            migrationBuilder.CreateIndex(
                name: "IX_shipping_rates_zone_id",
                schema: "ripplers",
                table: "shipping_rates",
                column: "zone_id");

            migrationBuilder.CreateIndex(
                name: "IX_shipping_rates_zone_id_courier_id_service",
                schema: "ripplers",
                table: "shipping_rates",
                columns: new[] { "zone_id", "courier_id", "service" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_courier_tariff",
                schema: "ripplers",
                table: "shipping_rates",
                sql: "courier_id IS NULL OR (cod_percent BETWEEN 0 AND 100 AND (base_weight_grams IS NULL OR base_weight_grams > 0) AND (step_weight_grams IS NULL OR step_weight_grams > 0) AND (maximum_weight_grams IS NULL OR maximum_weight_grams > 0) AND (additional_weight_fee IS NULL OR additional_weight_fee >= 0))");

            migrationBuilder.CreateIndex(
                name: "IX_provinces_code",
                schema: "ripplers",
                table: "provinces",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cities_code",
                schema: "ripplers",
                table: "cities",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_courier_coverage_city_id_enabled",
                schema: "ripplers",
                table: "courier_coverage",
                columns: new[] { "city_id", "enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_courier_coverage_courier_id_city_id_locality_id",
                schema: "ripplers",
                table: "courier_coverage",
                columns: new[] { "courier_id", "city_id", "locality_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_courier_coverage_locality_id_city_id",
                schema: "ripplers",
                table: "courier_coverage",
                columns: new[] { "locality_id", "city_id" });

            migrationBuilder.CreateIndex(
                name: "IX_courier_coverage_zone_id",
                schema: "ripplers",
                table: "courier_coverage",
                column: "zone_id");

            migrationBuilder.CreateIndex(
                name: "IX_delivery_localities_city_id_code",
                schema: "ripplers",
                table: "delivery_localities",
                columns: new[] { "city_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shipping_couriers_code",
                schema: "ripplers",
                table: "shipping_couriers",
                column: "code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_shipping_rates_shipping_couriers_courier_id",
                schema: "ripplers",
                table: "shipping_rates",
                column: "courier_id",
                principalSchema: "ripplers",
                principalTable: "shipping_couriers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_shipping_rates_shipping_couriers_courier_id",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropTable(
                name: "courier_coverage",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "delivery_localities",
                schema: "ripplers");

            migrationBuilder.DropTable(
                name: "shipping_couriers",
                schema: "ripplers");

            migrationBuilder.DropIndex(
                name: "IX_shipping_zones_code",
                schema: "ripplers",
                table: "shipping_zones");

            migrationBuilder.DropIndex(
                name: "IX_shipping_rates_courier_id",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropIndex(
                name: "IX_shipping_rates_zone_id",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropIndex(
                name: "IX_shipping_rates_zone_id_courier_id_service",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_courier_tariff",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropIndex(
                name: "IX_provinces_code",
                schema: "ripplers",
                table: "provinces");

            migrationBuilder.DropIndex(
                name: "IX_cities_code",
                schema: "ripplers",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "code",
                schema: "ripplers",
                table: "shipping_zones");

            migrationBuilder.DropColumn(
                name: "additional_weight_fee",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "approved",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "base_weight_grams",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "cod_configured",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "cod_includes_shipping",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "cod_percent",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "courier_id",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "effective_from",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "effective_until",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "evidence",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "maximum_weight_grams",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "service",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "step_weight_grams",
                schema: "ripplers",
                table: "shipping_rates");

            migrationBuilder.DropColumn(
                name: "code",
                schema: "ripplers",
                table: "provinces");

            migrationBuilder.DropColumn(
                name: "code",
                schema: "ripplers",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "enabled",
                schema: "ripplers",
                table: "cities");

            migrationBuilder.DropColumn(
                name: "source",
                schema: "ripplers",
                table: "cities");

            migrationBuilder.CreateIndex(
                name: "IX_shipping_rates_zone_id",
                schema: "ripplers",
                table: "shipping_rates",
                column: "zone_id",
                unique: true);
        }
    }
}
