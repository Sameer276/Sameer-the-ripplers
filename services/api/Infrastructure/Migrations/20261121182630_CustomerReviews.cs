using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CustomerReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customer_reviews",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    review_date = table.Column<DateOnly>(type: "date", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    image_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sources_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_reviews", x => x.id);
                    table.CheckConstraint("ck_review_order", "display_order BETWEEN 0 AND 1000000");
                    table.CheckConstraint("ck_review_rating", "rating BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_review_text", "length(btrim(customer_name)) > 0 AND length(btrim(title)) > 0 AND length(btrim(description)) > 0");
                    table.ForeignKey(
                        name: "FK_customer_reviews_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "ripplers",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_reviews_is_published_display_order_created_at_id",
                schema: "ripplers",
                table: "customer_reviews",
                columns: new[] { "is_published", "display_order", "created_at", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_customer_reviews_product_id",
                schema: "ripplers",
                table: "customer_reviews",
                column: "product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "customer_reviews",
                schema: "ripplers");
        }
    }
}
