using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReportAndReconciliationIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "i_x_reversals_tenant_id_created_at",
                schema: "finance",
                table: "reversals",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_payments_tenant_id_paid_at",
                schema: "finance",
                table: "payments",
                columns: new[] { "tenant_id", "paid_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_payment_attempts_provider_status_updated_at",
                schema: "finance",
                table: "payment_attempts",
                columns: new[] { "provider", "status", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_invoices_tenant_id_issue_date",
                schema: "finance",
                table: "invoices",
                columns: new[] { "tenant_id", "issue_date" });

            migrationBuilder.CreateIndex(
                name: "i_x_invoices_tenant_id_status_due_date",
                schema: "finance",
                table: "invoices",
                columns: new[] { "tenant_id", "status", "due_date" });

            migrationBuilder.CreateIndex(
                name: "i_x_background_jobs_tenant_id_idempotency_key",
                schema: "platform",
                table: "background_jobs",
                columns: new[] { "tenant_id", "idempotency_key" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "i_x_reversals_tenant_id_created_at",
                schema: "finance",
                table: "reversals");

            migrationBuilder.DropIndex(
                name: "i_x_payments_tenant_id_paid_at",
                schema: "finance",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "i_x_payment_attempts_provider_status_updated_at",
                schema: "finance",
                table: "payment_attempts");

            migrationBuilder.DropIndex(
                name: "i_x_invoices_tenant_id_issue_date",
                schema: "finance",
                table: "invoices");

            migrationBuilder.DropIndex(
                name: "i_x_invoices_tenant_id_status_due_date",
                schema: "finance",
                table: "invoices");

            migrationBuilder.DropIndex(
                name: "i_x_background_jobs_tenant_id_idempotency_key",
                schema: "platform",
                table: "background_jobs");
        }
    }
}
