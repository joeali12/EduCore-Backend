using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StudentPortalAndAssignmentSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "student_code",
                schema: "academic",
                table: "students",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "activation_expires_at",
                schema: "academic",
                table: "students",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "activation_token_hash",
                schema: "academic",
                table: "students",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                schema: "academic",
                table: "students",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "qr_payload",
                schema: "academic",
                table: "students",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                schema: "academic",
                table: "students",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "extracted_text",
                schema: "platform",
                table: "file_objects",
                type: "text",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "a_k_group_assignments_tenant_id_id",
                schema: "academic",
                table: "group_assignments",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "assignment_submissions",
                schema: "academic",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_assignment_submissions", x => x.id);
                    table.ForeignKey(
                        name: "f_k_assignment_submissions_group_assignments_tenant_id_assignme~",
                        columns: x => new { x.tenant_id, x.assignment_id },
                        principalSchema: "academic",
                        principalTable: "group_assignments",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "f_k_assignment_submissions_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalSchema: "academic",
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "i_x_assignment_submissions_tenant_id_assignment_id_student_id",
                schema: "academic",
                table: "assignment_submissions",
                columns: new[] { "tenant_id", "assignment_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "i_x_assignment_submissions_tenant_id_student_id",
                schema: "academic",
                table: "assignment_submissions",
                columns: new[] { "tenant_id", "student_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assignment_submissions",
                schema: "academic");

            migrationBuilder.DropUniqueConstraint(
                name: "a_k_group_assignments_tenant_id_id",
                schema: "academic",
                table: "group_assignments");

            migrationBuilder.DropColumn(
                name: "activation_expires_at",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "activation_token_hash",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "phone",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "qr_payload",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "extracted_text",
                schema: "platform",
                table: "file_objects");

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM academic.students
                        WHERE char_length(student_code) > 40)
                    THEN
                        RAISE EXCEPTION
                            'Cannot shrink academic.students.student_code: values longer than 40 characters exist';
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "student_code",
                schema: "academic",
                table: "students",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);
        }
    }
}
