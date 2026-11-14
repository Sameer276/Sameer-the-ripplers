using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AdminCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "description_document",
                schema: "ripplers",
                table: "products",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "continue_selling_when_out_of_stock",
                schema: "ripplers",
                table: "product_variants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "low_stock_threshold",
                schema: "ripplers",
                table: "product_variants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "media_id",
                schema: "ripplers",
                table: "product_variants",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "option_signature",
                schema: "ripplers",
                table: "product_variants",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "ripplers",
                table: "product_options",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "ripplers",
                table: "product_option_values",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_product_media_id_product_id",
                schema: "ripplers",
                table: "product_media",
                columns: new[] { "id", "product_id" });

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_media_id_product_id",
                schema: "ripplers",
                table: "product_variants",
                columns: new[] { "media_id", "product_id" });

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_product_id_option_signature",
                schema: "ripplers",
                table: "product_variants",
                columns: new[] { "product_id", "option_signature" },
                unique: true,
                filter: "archived_at IS NULL AND option_signature IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_variant_threshold",
                schema: "ripplers",
                table: "product_variants",
                sql: "low_stock_threshold >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_product_variants_product_media_media_id_product_id",
                schema: "ripplers",
                table: "product_variants",
                columns: new[] { "media_id", "product_id" },
                principalSchema: "ripplers",
                principalTable: "product_media",
                principalColumns: new[] { "id", "product_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_product_variants_product_media_media_id_product_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropIndex(
                name: "IX_product_variants_media_id_product_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropIndex(
                name: "IX_product_variants_product_id_option_signature",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropCheckConstraint(
                name: "ck_variant_threshold",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_product_media_id_product_id",
                schema: "ripplers",
                table: "product_media");

            migrationBuilder.DropColumn(
                name: "description_document",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropColumn(
                name: "continue_selling_when_out_of_stock",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropColumn(
                name: "low_stock_threshold",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropColumn(
                name: "media_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropColumn(
                name: "option_signature",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "ripplers",
                table: "product_options");

            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "ripplers",
                table: "product_option_values");
        }
    }
}
