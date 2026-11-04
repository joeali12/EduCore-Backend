using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationStudentLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "student_id",
                schema: "notifications",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "i_x_notifications_tenant_id_student_id_channel_created_at",
                schema: "notifications",
                table: "notifications",
                columns: new[] { "tenant_id", "student_id", "channel", "created_at" });

            migrationBuilder.AddForeignKey(
                name: "f_k_notifications_students_tenant_id_student_id",
                schema: "notifications",
                table: "notifications",
                columns: new[] { "tenant_id", "student_id" },
                principalSchema: "academic",
                principalTable: "students",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "f_k_notifications_students_tenant_id_student_id",
                schema: "notifications",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "i_x_notifications_tenant_id_student_id_channel_created_at",
                schema: "notifications",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "student_id",
                schema: "notifications",
                table: "notifications");
        }
    }
}
