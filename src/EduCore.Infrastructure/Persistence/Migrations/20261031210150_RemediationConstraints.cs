using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemediationConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "i_x_invitations_tenant_id_normalized_email_status",
                schema: "tenancy",
                table: "invitations");

            // Pre-existing tenants can contain more than one pending invitation
            // for the same normalized email. Resolve those duplicates
            // deterministically (keep the newest, expire the rest) before the
            // unique index is created; otherwise the migration aborts on data
            // that the old schema allowed.
            migrationBuilder.Sql("""
                WITH ranked AS (
                    SELECT id,
                           row_number() OVER (
                               PARTITION BY tenant_id, normalized_email
                               ORDER BY created_at DESC, id DESC) AS position
                    FROM tenancy.invitations
                    WHERE status = 'Pending'
                )
                UPDATE tenancy.invitations AS invitation
                SET status = 'Expired', updated_at = now()
                FROM ranked
                WHERE invitation.id = ranked.id AND ranked.position > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "i_x_invitations_tenant_id_normalized_email",
                schema: "tenancy",
                table: "invitations",
                columns: new[] { "tenant_id", "normalized_email" },
                unique: true,
                filter: "\"status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "i_x_invitations_tenant_id_status",
                schema: "tenancy",
                table: "invitations",
                columns: new[] { "tenant_id", "status" });

            // Reversals are financial evidence, not mutable state. The
            // application derives the effective payment status instead of
            // rewriting the original payment row; the database enforces the
            // same append-only rule for direct SQL and future code paths.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION finance.reject_reversal_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'finance.reversals is append-only'
                        USING ERRCODE = '55000';
                END;
                $$;

                DROP TRIGGER IF EXISTS prevent_reversal_mutation ON finance.reversals;
                CREATE TRIGGER prevent_reversal_mutation
                    BEFORE UPDATE OR DELETE ON finance.reversals
                    FOR EACH ROW EXECUTE FUNCTION finance.reject_reversal_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS prevent_reversal_mutation ON finance.reversals;
                DROP FUNCTION IF EXISTS finance.reject_reversal_mutation();
                """);

            migrationBuilder.DropIndex(
                name: "i_x_invitations_tenant_id_normalized_email",
                schema: "tenancy",
                table: "invitations");

            migrationBuilder.DropIndex(
                name: "i_x_invitations_tenant_id_status",
                schema: "tenancy",
                table: "invitations");

            migrationBuilder.CreateIndex(
                name: "i_x_invitations_tenant_id_normalized_email_status",
                schema: "tenancy",
                table: "invitations",
                columns: new[] { "tenant_id", "normalized_email", "status" });
        }
    }
}
