using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Exams;

using EduCore.Api.Features.Exams.Controllers;

namespace EduCore.Api.Features.Exams.Routes;

public static class ExamRoutes
{
    public static IEndpointRouteBuilder MapExamRoutes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/exams").WithTags("Exams").WithFeatureValidation();

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.ListAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.GetAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapPost("/", async (
                CreateExamRequest request,
                ExamController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Exams.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/exams/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.ExamsWrite);

        group.MapPut("/{id:guid}", async (
                Guid id,
                UpdateExamRequest request,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.UpdateAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsWrite);

        group.MapDelete("/{id:guid}", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Exams.DeleteAsync(id, cancellationToken);
                return Results.NoContent();
            })
            .RequirePermission(PermissionNames.ExamsWrite);

        group.MapPost("/{id:guid}/approve", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.ApproveAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsApprove);

        group.MapPost("/{id:guid}/grades", async (
                Guid id,
                GradeExamRequest request,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.GradeAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsGrade);

        group.MapGet("/{id:guid}/marks", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.ListMarksAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapPost("/{id:guid}/submit", async (
                Guid id,
                SubmitExamRequest request,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.SubmitAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapGet("/{id:guid}/submissions", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.ListSubmissionsAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapPost("/{id:guid}/print-assignments", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.CreatePrintAssignmentsAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsWrite)
            .WithSummary("Generate personalized print assignments. This rotates and invalidates earlier printed tokens.");

        group.MapGet("/{id:guid}/docx", async (
                Guid id,
                ExamController controller,
                CancellationToken cancellationToken) =>
            {
                var content = await controller.Exams.ExportDocxAsync(id, cancellationToken);
                return Results.File(content,
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    $"exam-{id:N}.docx");
            })
            .RequirePermission(PermissionNames.ExamsRead);

        app.MapGet("/api/v1/print/exams/{token}", async (
                string token,
                ExamController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Exams.ResolvePrintAsync(token, cancellationToken)))
            .AllowPublic()
            .RequireRateLimiting("public-print")
            .WithTags("Printing").WithFeatureValidation()
            .WithSummary("Resolve an opaque printed-exam token without exposing student identifiers in the token.");

        return app;
    }
}
