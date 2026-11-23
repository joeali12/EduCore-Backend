using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReversalAllocationLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reversal_allocations",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reversal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_allocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_reversal_allocations", x => x.id);
                    table.CheckConstraint("ck_reversal_allocations_amount", "amount > 0");
                    table.ForeignKey(
                        name: "f_k_reversal_allocations_payment_allocations_payment_allocation~",
                        column: x => x.payment_allocation_id,
                        principalSchema: "finance",
                        principalTable: "payment_allocations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "f_k_reversal_allocations_reversals_reversal_id",
                        column: x => x.reversal_id,
                        principalSchema: "finance",
                        principalTable: "reversals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "i_x_reversal_allocations_payment_allocation_id",
                schema: "finance",
                table: "reversal_allocations",
                column: "payment_allocation_id");

            migrationBuilder.CreateIndex(
                name: "i_x_reversal_allocations_reversal_id",
                schema: "finance",
                table: "reversal_allocations",
                column: "reversal_id");

            migrationBuilder.CreateIndex(
                name: "i_x_reversal_allocations_tenant_id_reversal_id_payment_allocati~",
                schema: "finance",
                table: "reversal_allocations",
                columns: new[] { "tenant_id", "reversal_id", "payment_allocation_id" },
                unique: true);

            // Lineage rows are financial evidence. Enforce append-only at the
            // database level as well as through role privileges.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION finance.reject_reversal_allocation_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'finance.reversal_allocations is append-only'
                        USING ERRCODE = '55000';
                END;
                $$;

                DROP TRIGGER IF EXISTS prevent_reversal_allocation_mutation ON finance.reversal_allocations;
                CREATE TRIGGER prevent_reversal_allocation_mutation
                    BEFORE UPDATE OR DELETE ON finance.reversal_allocations
                    FOR EACH ROW EXECUTE FUNCTION finance.reject_reversal_allocation_mutation();
                """);

            // Preserve existing lineage before dropping the legacy single-FK
            // column. Older rows only carry the most recent reversal id and the
            // aggregate reversed amount, which is the best information the old
            // schema retained.
            migrationBuilder.Sql("""
                INSERT INTO finance.reversal_allocations
                    (id, reversal_id, payment_allocation_id, amount, tenant_id, created_at, updated_at)
                SELECT gen_random_uuid(), allocation.reversal_id, allocation.id,
                       allocation.reversed_amount, allocation.tenant_id, now(), now()
                FROM finance.payment_allocations AS allocation
                WHERE allocation.reversal_id IS NOT NULL AND allocation.reversed_amount > 0
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.DropColumn(
                name: "reversal_id",
                schema: "finance",
                table: "payment_allocations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "reversal_id",
                schema: "finance",
                table: "payment_allocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE finance.payment_allocations AS allocation
                SET reversal_id = latest.reversal_id
                FROM (
                    SELECT DISTINCT ON (payment_allocation_id)
                           payment_allocation_id, reversal_id
                    FROM finance.reversal_allocations
                    ORDER BY payment_allocation_id, created_at DESC, id DESC
                ) AS latest
                WHERE allocation.id = latest.payment_allocation_id;
                """);

            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS prevent_reversal_allocation_mutation ON finance.reversal_allocations;
                DROP FUNCTION IF EXISTS finance.reject_reversal_allocation_mutation();
                """);

            migrationBuilder.DropTable(
                name: "reversal_allocations",
                schema: "finance");
        }
    }
}
