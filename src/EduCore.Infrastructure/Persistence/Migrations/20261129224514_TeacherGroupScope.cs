using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeacherGroupScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "i_x_memberships_tenant_id_user_id",
                schema: "tenancy",
                table: "memberships");

            migrationBuilder.AddColumn<List<string>>(
                name: "schedule_days",
                schema: "academic",
                table: "groups",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "schedule_time",
                schema: "academic",
                table: "groups",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "teacher_id",
                schema: "academic",
                table: "groups",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "group_id",
                schema: "platform",
                table: "file_objects",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "group_id",
                schema: "learning",
                table: "ai_jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "a_k_memberships_tenant_id_user_id",
                schema: "tenancy",
                table: "memberships",
                columns: new[] { "tenant_id", "user_id" });

            migrationBuilder.CreateTable(
                name: "group_announcements",
                schema: "academic",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_group_announcements", x => x.id);
                    table.ForeignKey(
                        name: "f_k_group_announcements_groups_tenant_id_group_id",
                        columns: x => new { x.tenant_id, x.group_id },
                        principalSchema: "academic",
                        principalTable: "groups",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "group_assignments",
                schema: "academic",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    instructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    due_on = table.Column<DateOnly>(type: "date", nullable: true),
                    attachment_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    linked_exam_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_group_assignments", x => x.id);
                    table.ForeignKey(
                        name: "f_k_group_assignments_exams_tenant_id_linked_exam_id",
                        columns: x => new { x.tenant_id, x.linked_exam_id },
                        principalSchema: "exams",
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "f_k_group_assignments_file_objects_tenant_id_attachment_file_id",
                        columns: x => new { x.tenant_id, x.attachment_file_id },
                        principalSchema: "platform",
                        principalTable: "file_objects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "f_k_group_assignments_groups_tenant_id_group_id",
                        columns: x => new { x.tenant_id, x.group_id },
                        principalSchema: "academic",
                        principalTable: "groups",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "group_operational_signals",
                schema: "academic",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    signal_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    detail = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    suggested_message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("p_k_group_operational_signals", x => x.id);
                    table.ForeignKey(
                        name: "f_k_group_operational_signals_groups_tenant_id_group_id",
                        columns: x => new { x.tenant_id, x.group_id },
                        principalSchema: "academic",
                        principalTable: "groups",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "f_k_group_operational_signals_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalSchema: "academic",
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "i_x_groups_tenant_id_teacher_id_status",
                schema: "academic",
                table: "groups",
                columns: new[] { "tenant_id", "teacher_id", "status" });

            migrationBuilder.CreateIndex(
                name: "i_x_file_objects_tenant_id_group_id",
                schema: "platform",
                table: "file_objects",
                columns: new[] { "tenant_id", "group_id" });

            migrationBuilder.CreateIndex(
                name: "i_x_ai_jobs_tenant_id_group_id_created_at",
                schema: "learning",
                table: "ai_jobs",
                columns: new[] { "tenant_id", "group_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_announcements_tenant_id_group_id_published_at",
                schema: "academic",
                table: "group_announcements",
                columns: new[] { "tenant_id", "group_id", "published_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_assignments_tenant_id_attachment_file_id",
                schema: "academic",
                table: "group_assignments",
                columns: new[] { "tenant_id", "attachment_file_id" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_assignments_tenant_id_group_id_due_on",
                schema: "academic",
                table: "group_assignments",
                columns: new[] { "tenant_id", "group_id", "due_on" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_assignments_tenant_id_linked_exam_id",
                schema: "academic",
                table: "group_assignments",
                columns: new[] { "tenant_id", "linked_exam_id" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_operational_signals_tenant_id_group_id_created_at",
                schema: "academic",
                table: "group_operational_signals",
                columns: new[] { "tenant_id", "group_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "i_x_group_operational_signals_tenant_id_student_id_resolved_at",
                schema: "academic",
                table: "group_operational_signals",
                columns: new[] { "tenant_id", "student_id", "resolved_at" });

            migrationBuilder.AddForeignKey(
                name: "f_k_ai_jobs_groups_tenant_id_group_id",
                schema: "learning",
                table: "ai_jobs",
                columns: new[] { "tenant_id", "group_id" },
                principalSchema: "academic",
                principalTable: "groups",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "f_k_file_objects_groups_tenant_id_group_id",
                schema: "platform",
                table: "file_objects",
                columns: new[] { "tenant_id", "group_id" },
                principalSchema: "academic",
                principalTable: "groups",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "f_k_groups_memberships_tenant_id_teacher_id",
                schema: "academic",
                table: "groups",
                columns: new[] { "tenant_id", "teacher_id" },
                principalSchema: "tenancy",
                principalTable: "memberships",
                principalColumns: new[] { "tenant_id", "user_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "f_k_ai_jobs_groups_tenant_id_group_id",
                schema: "learning",
                table: "ai_jobs");

            migrationBuilder.DropForeignKey(
                name: "f_k_file_objects_groups_tenant_id_group_id",
                schema: "platform",
                table: "file_objects");

            migrationBuilder.DropForeignKey(
                name: "f_k_groups_memberships_tenant_id_teacher_id",
                schema: "academic",
                table: "groups");

            migrationBuilder.DropTable(
                name: "group_announcements",
                schema: "academic");

            migrationBuilder.DropTable(
                name: "group_assignments",
                schema: "academic");

            migrationBuilder.DropTable(
                name: "group_operational_signals",
                schema: "academic");

            migrationBuilder.DropUniqueConstraint(
                name: "a_k_memberships_tenant_id_user_id",
                schema: "tenancy",
                table: "memberships");

            migrationBuilder.DropIndex(
                name: "i_x_groups_tenant_id_teacher_id_status",
                schema: "academic",
                table: "groups");

            migrationBuilder.DropIndex(
                name: "i_x_file_objects_tenant_id_group_id",
                schema: "platform",
                table: "file_objects");

            migrationBuilder.DropIndex(
                name: "i_x_ai_jobs_tenant_id_group_id_created_at",
                schema: "learning",
                table: "ai_jobs");

            migrationBuilder.DropColumn(
                name: "schedule_days",
                schema: "academic",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "schedule_time",
                schema: "academic",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "teacher_id",
                schema: "academic",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "group_id",
                schema: "platform",
                table: "file_objects");

            migrationBuilder.DropColumn(
                name: "group_id",
                schema: "learning",
                table: "ai_jobs");

            migrationBuilder.CreateIndex(
                name: "i_x_memberships_tenant_id_user_id",
                schema: "tenancy",
                table: "memberships",
                columns: new[] { "tenant_id", "user_id" },
                unique: true);
        }
    }
}
