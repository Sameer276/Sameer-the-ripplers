using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewImageGallery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "customer_review_images",
                schema: "ripplers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    review_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    original_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sources_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_review_images", x => x.id);
                    table.CheckConstraint("ck_review_image_order", "display_order BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_customer_review_images_customer_reviews_review_id",
                        column: x => x.review_id,
                        principalSchema: "ripplers",
                        principalTable: "customer_reviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_review_images_review_id_display_order",
                schema: "ripplers",
                table: "customer_review_images",
                columns: new[] { "review_id", "display_order" });
            // Copy every existing photo before removing the legacy columns. No storage objects are moved.
            migrationBuilder.Sql("""
                INSERT INTO ripplers.customer_review_images (id, review_id, display_order, original_key, sources_json)
                SELECT image_id, id, 0, original_key, sources_json
                FROM ripplers.customer_reviews WHERE image_id IS NOT NULL;
                ALTER TABLE ripplers.customer_review_images ADD CONSTRAINT uq_review_image_slot
                  UNIQUE (review_id, display_order) DEFERRABLE INITIALLY DEFERRED;
                """);
            migrationBuilder.DropColumn(
                name: "image_id",
                schema: "ripplers",
                table: "customer_reviews");

            migrationBuilder.DropColumn(
                name: "original_key",
                schema: "ripplers",
                table: "customer_reviews");

            migrationBuilder.DropColumn(
                name: "sources_json",
                schema: "ripplers",
                table: "customer_reviews");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "image_id",
                schema: "ripplers",
                table: "customer_reviews",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "original_key",
                schema: "ripplers",
                table: "customer_reviews",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sources_json",
                schema: "ripplers",
                table: "customer_reviews",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM ripplers.customer_review_images GROUP BY review_id HAVING count(*) > 1)
                  THEN RAISE EXCEPTION 'Cannot downgrade while reviews contain multiple photos. Export and resolve them first.'; END IF;
                END $$;
                UPDATE ripplers.customer_reviews r SET image_id=i.id, original_key=i.original_key, sources_json=i.sources_json
                FROM ripplers.customer_review_images i WHERE i.review_id=r.id;
                """);
            migrationBuilder.DropTable(
                name: "customer_review_images",
                schema: "ripplers");


        }
    }
}
