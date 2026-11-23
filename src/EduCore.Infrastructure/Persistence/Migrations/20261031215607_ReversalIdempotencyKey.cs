using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReversalIdempotencyKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "idempotency_key",
                schema: "finance",
                table: "reversals",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "i_x_reversals_tenant_id_idempotency_key",
                schema: "finance",
                table: "reversals",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true,
                filter: "\"idempotency_key\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "i_x_reversals_tenant_id_idempotency_key",
                schema: "finance",
                table: "reversals");

            migrationBuilder.DropColumn(
                name: "idempotency_key",
                schema: "finance",
                table: "reversals");
        }
    }
}
