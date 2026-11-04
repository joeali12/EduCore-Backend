using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Exams;

namespace EduCore.Api.Endpoints;

public static class ExamEndpoints
{
    public static IEndpointRouteBuilder MapExamEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/exams").WithTags("Exams");

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.ListAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.GetAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsRead);

        group.MapPost("/", async (
                CreateExamRequest request,
                IExamService exams,
                CancellationToken cancellationToken) =>
            {
                var created = await exams.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/exams/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.ExamsWrite);

        group.MapPost("/{id:guid}/approve", async (
                Guid id,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.ApproveAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsApprove);

        group.MapPost("/{id:guid}/grades", async (
                Guid id,
                GradeExamRequest request,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.GradeAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsGrade);

        group.MapPost("/{id:guid}/print-assignments", async (
                Guid id,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.CreatePrintAssignmentsAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsWrite)
            .WithSummary("Generate personalized print assignments. This rotates and invalidates earlier printed tokens.");

        group.MapGet("/{id:guid}/docx", async (
                Guid id,
                IExamService exams,
                CancellationToken cancellationToken) =>
            {
                var content = await exams.ExportDocxAsync(id, cancellationToken);
                return Results.File(content,
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    $"exam-{id:N}.docx");
            })
            .RequirePermission(PermissionNames.ExamsRead);

        app.MapGet("/api/v1/print/exams/{token}", async (
                string token,
                IExamService exams,
                CancellationToken cancellationToken) =>
                Results.Ok(await exams.ResolvePrintAsync(token, cancellationToken)))
            .AllowPublic()
            .RequireRateLimiting("public-print")
            .WithTags("Printing")
            .WithSummary("Resolve an opaque printed-exam token without exposing student identifiers in the token.");

        return app;
    }
}
