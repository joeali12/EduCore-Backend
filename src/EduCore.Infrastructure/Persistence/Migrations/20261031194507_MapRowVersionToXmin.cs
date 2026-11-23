using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MapRowVersionToXmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The previous model mapped row_version to a real xid column. PostgreSQL's
            // xmin system column is the correct concurrency token and requires no DDL.
            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "subscriptions",
                table: "tenant_subscriptions");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "finance",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "finance",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "exams",
                table: "exams");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "row_version",
                schema: "subscriptions",
                table: "tenant_subscriptions",
                type: "xid",
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "row_version",
                schema: "finance",
                table: "payments",
                type: "xid",
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "row_version",
                schema: "finance",
                table: "invoices",
                type: "xid",
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "row_version",
                schema: "exams",
                table: "exams",
                type: "xid",
                nullable: false,
                defaultValue: 0u);
        }
    }
}
