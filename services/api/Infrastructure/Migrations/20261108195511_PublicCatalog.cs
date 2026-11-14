using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PublicCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_product_variants_product_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.AddColumn<bool>(
                name: "is_featured",
                schema: "ripplers",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "size_guide",
                schema: "ripplers",
                table: "products",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_featured",
                schema: "ripplers",
                table: "collections",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "search_vector",
                schema: "ripplers",
                table: "products",
                type: "tsvector",
                nullable: true,
                computedColumnSql: "to_tsvector('simple', coalesce(title, '') || ' ' || coalesce(description, ''))",
                stored: true);

            migrationBuilder.CreateTable(
                name: "product_media_sources",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_media_sources", x => x.id);
                    table.CheckConstraint("ck_media_source_size", "size_bytes > 0 AND width > 0 AND height > 0");
                    table.ForeignKey(
                        name: "FK_product_media_sources_product_media_media_id",
                        column: x => x.media_id,
                        principalSchema: "ripplers",
                        principalTable: "product_media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_products_search_vector",
                schema: "ripplers",
                table: "products",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_products_status_is_featured_created_at_id",
                schema: "ripplers",
                table: "products",
                columns: new[] { "status", "is_featured", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_product_id_price_id",
                schema: "ripplers",
                table: "product_variants",
                columns: new[] { "product_id", "price", "id" },
                filter: "archived_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_product_option_values_label",
                schema: "ripplers",
                table: "product_option_values",
                column: "label");

            migrationBuilder.CreateIndex(
                name: "IX_collections_status_is_featured_created_at_id",
                schema: "ripplers",
                table: "collections",
                columns: new[] { "status", "is_featured", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_product_media_sources_media_id_width",
                schema: "ripplers",
                table: "product_media_sources",
                columns: new[] { "media_id", "width" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_media_sources_object_key",
                schema: "ripplers",
                table: "product_media_sources",
                column: "object_key",
                unique: true);

            // One committed revision invalidates taxonomy cache keys across every
            // writer, including direct SQL. Inventory is deliberately never cached.
            migrationBuilder.Sql("""
                CREATE TABLE ripplers.catalog_revision (
                    id boolean PRIMARY KEY DEFAULT TRUE CHECK (id),
                    revision bigint NOT NULL DEFAULT 0
                );
                INSERT INTO ripplers.catalog_revision (id) VALUES (TRUE);
                CREATE FUNCTION ripplers.bump_catalog_revision() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE ripplers.catalog_revision SET revision = revision + 1 WHERE id = TRUE;
                    RETURN NULL;
                END;
                $$;
                """);
            foreach (var table in new[] { "products", "product_variants", "product_options", "product_option_values", "variant_option_values", "product_media", "product_media_sources", "categories", "collections", "product_categories", "product_collections", "vendors", "product_types", "tags", "product_tags" })
                migrationBuilder.Sql($"CREATE TRIGGER catalog_revision_changed AFTER INSERT OR UPDATE OR DELETE ON ripplers.{table} FOR EACH STATEMENT EXECUTE FUNCTION ripplers.bump_catalog_revision();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION ripplers.bump_catalog_revision() CASCADE; DROP TABLE ripplers.catalog_revision;");
            migrationBuilder.DropTable(
                name: "product_media_sources",
                schema: "ripplers");

            migrationBuilder.DropIndex(
                name: "IX_products_search_vector",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_products_status_is_featured_created_at_id",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_product_variants_product_id_price_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropIndex(
                name: "IX_product_option_values_label",
                schema: "ripplers",
                table: "product_option_values");

            migrationBuilder.DropIndex(
                name: "IX_collections_status_is_featured_created_at_id",
                schema: "ripplers",
                table: "collections");

            migrationBuilder.DropColumn(
                name: "search_vector",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropColumn(
                name: "is_featured",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropColumn(
                name: "size_guide",
                schema: "ripplers",
                table: "products");

            migrationBuilder.DropColumn(
                name: "is_featured",
                schema: "ripplers",
                table: "collections");

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_product_id",
                schema: "ripplers",
                table: "product_variants",
                column: "product_id");
        }
    }
}
