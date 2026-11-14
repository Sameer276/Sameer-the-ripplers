using Microsoft.EntityFrameworkCore.Migrations;

namespace TheRipplers.Api.Infrastructure.Migrations;

public sealed partial class FoundationGuards : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE FUNCTION ripplers.reject_history_mutation() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'History is append-only' USING ERRCODE = '23514';
            END;
            $$;
            CREATE TRIGGER audit_append_only BEFORE UPDATE OR DELETE ON ripplers.audit_logs
                FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();
            CREATE TRIGGER inventory_history_append_only BEFORE UPDATE OR DELETE ON ripplers.inventory_movements
                FOR EACH ROW EXECUTE FUNCTION ripplers.reject_history_mutation();

            CREATE FUNCTION ripplers.reject_category_cycle() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM pg_advisory_xact_lock(547190221603);
                IF EXISTS (
                    WITH RECURSIVE ancestors AS (
                        SELECT parent_id AS id FROM ripplers.categories WHERE id = NEW.id
                        UNION
                        SELECT c.parent_id FROM ripplers.categories c JOIN ancestors a ON c.id = a.id
                    ) SELECT 1 FROM ancestors WHERE id = NEW.id
                ) THEN
                    RAISE EXCEPTION 'Category hierarchy cannot contain a cycle' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE CONSTRAINT TRIGGER category_acyclic AFTER INSERT OR UPDATE ON ripplers.categories
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION ripplers.reject_category_cycle();
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER category_acyclic ON ripplers.categories;
            DROP FUNCTION ripplers.reject_category_cycle();
            DROP TRIGGER audit_append_only ON ripplers.audit_logs;
            DROP TRIGGER inventory_history_append_only ON ripplers.inventory_movements;
            DROP FUNCTION ripplers.reject_history_mutation();
            """);
    }
}
