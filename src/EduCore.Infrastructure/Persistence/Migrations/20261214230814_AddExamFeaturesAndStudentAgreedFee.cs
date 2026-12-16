using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExamFeaturesAndStudentAgreedFee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "agreed_fee",
                schema: "academic",
                table: "students",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "difficulty",
                schema: "exams",
                table: "exam_questions",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<string>(
                name: "options_json",
                schema: "exams",
                table: "exam_questions",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "question_type",
                schema: "exams",
                table: "exam_questions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "short_answer");

            migrationBuilder.CreateTable(
                name: "exam_submissions",
                schema: "exams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    answers_json = table.Column<string>(type: "jsonb", nullable: false),
                    auto_score = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    final_score = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    graded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    graded_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_exam_submissions", x => x.id);
                    table.ForeignKey(
                        name: "f_k_exam_submissions_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalSchema: "exams",
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "f_k_exam_submissions_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalSchema: "academic",
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "i_x_exam_submissions_tenant_id_exam_id_student_id",
                schema: "exams",
                table: "exam_submissions",
                columns: new[] { "tenant_id", "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "i_x_exam_submissions_tenant_id_id",
                schema: "exams",
                table: "exam_submissions",
                columns: new[] { "tenant_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "i_x_exam_submissions_tenant_id_student_id",
                schema: "exams",
                table: "exam_submissions",
                columns: new[] { "tenant_id", "student_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_submissions",
                schema: "exams");

            migrationBuilder.DropColumn(
                name: "agreed_fee",
                schema: "academic",
                table: "students");

            migrationBuilder.DropColumn(
                name: "difficulty",
                schema: "exams",
                table: "exam_questions");

            migrationBuilder.DropColumn(
                name: "options_json",
                schema: "exams",
                table: "exam_questions");

            migrationBuilder.DropColumn(
                name: "question_type",
                schema: "exams",
                table: "exam_questions");
        }
    }
}
