using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InventoryManagementIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_inventory_movements_operation_id",
                schema: "ripplers",
                table: "inventory_movements",
                column: "operation_id",
                unique: true,
                filter: "kind = 'Adjustment'");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_movements_variant_id_created_at_id",
                schema: "ripplers",
                table: "inventory_movements",
                columns: new[] { "variant_id", "created_at", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inventory_movements_operation_id",
                schema: "ripplers",
                table: "inventory_movements");

            migrationBuilder.DropIndex(
                name: "IX_inventory_movements_variant_id_created_at_id",
                schema: "ripplers",
                table: "inventory_movements");
        }
    }
}
