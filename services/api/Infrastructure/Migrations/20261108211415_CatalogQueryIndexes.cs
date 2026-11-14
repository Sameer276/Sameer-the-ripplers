using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_categories_parent_id",
                schema: "ripplers",
                table: "categories");

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_product_id",
                schema: "ripplers",
                table: "product_variants",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_categories_parent_id_sort_order_name_id",
                schema: "ripplers",
                table: "categories",
                columns: new[] { "parent_id", "sort_order", "name", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_product_variants_product_id",
                schema: "ripplers",
                table: "product_variants");

            migrationBuilder.DropIndex(
                name: "IX_categories_parent_id_sort_order_name_id",
                schema: "ripplers",
                table: "categories");

            migrationBuilder.CreateIndex(
                name: "IX_categories_parent_id",
                schema: "ripplers",
                table: "categories",
                column: "parent_id");
        }
    }
}
