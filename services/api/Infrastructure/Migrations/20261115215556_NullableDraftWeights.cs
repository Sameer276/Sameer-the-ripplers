using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheRipplers.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NullableDraftWeights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(name:"weight_kg",schema:"ripplers",table:"product_variants",type:"numeric(18,2)",precision:18,scale:2,nullable:true,oldClrType:typeof(decimal),oldType:"numeric(18,2)",oldPrecision:18,oldScale:2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Do not fabricate zero weights during rollback; require review first.
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS(SELECT 1 FROM ripplers.product_variants WHERE weight_kg IS NULL) THEN RAISE EXCEPTION 'Resolve unconfigured weights before rollback'; END IF; END $$;");
            migrationBuilder.AlterColumn<decimal>(name:"weight_kg",schema:"ripplers",table:"product_variants",type:"numeric(18,2)",precision:18,scale:2,nullable:false,oldClrType:typeof(decimal),oldType:"numeric(18,2)",oldPrecision:18,oldScale:2,oldNullable:true);
        }
    }
}
