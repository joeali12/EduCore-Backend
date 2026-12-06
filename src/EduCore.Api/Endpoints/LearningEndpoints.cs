using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;

namespace EduCore.Api.Endpoints;

public static class LearningEndpoints
{
    public static IEndpointRouteBuilder MapLearningEndpoints(this IEndpointRouteBuilder app)
    {
        var ai = app.MapGroup("/api/v1/ai").WithTags("AI");

        ai.MapGet("/jobs", async (
                string? cursor,
                int? limit,
                IAiService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.ListJobsAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate);

        ai.MapGet("/jobs/{id:guid}", async (
                Guid id,
                IAiService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.GetJobAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate);

        ai.MapPost("/exams", async (
                CreateAiExamRequest request,
                IAiService service,
                CancellationToken cancellationToken) =>
            {
                var job = await service.QueueExamAsync(request, cancellationToken);
                return Results.Accepted($"/api/v1/ai/jobs/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Queue an AI draft exam. Output remains a draft until a teacher approves it.");

        ai.MapPost("/jobs/{id:guid}/review", async (
                Guid id,
                ReviewAiJobRequest request,
                IAiService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.ReviewAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsApprove)
            .WithSummary("Teacher review: approve or reject an AI draft. Approval creates or finalizes the draft exam.");

        var files = app.MapGroup("/api/v1/files").WithTags("Files");

        files.MapPost("/uploads", async (
                CreateFileUploadRequest request,
                IFileService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.CreateUploadAsync(request, cancellationToken)))
            .RequirePermission(PermissionNames.FilesUpload)
            .WithSummary("Create a short-lived direct-upload URL. The file is not trusted until completed.");

        files.MapPost("/{id:guid}/complete", async (
                Guid id,
                IFileService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.CompleteUploadAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.FilesUpload);

        files.MapGet("/{id:guid}/download", async (
                Guid id,
                IFileService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.CreateDownloadAsync(id, cancellationToken)))
            // Model B: uploaders (FilesUpload), readers (FilesRead), and owners
            // (UsersManage) must reach the service ACL; FilesUpload alone was
            // rejecting read-only principals before CreateDownloadAsync ran.
            .RequireAnyPermission(
                PermissionNames.FilesUpload,
                PermissionNames.FilesRead,
                PermissionNames.UsersManage);

        app.MapPost("/api/v1/notifications", async (
                QueueNotificationRequest request,
                INotificationService service,
                CancellationToken cancellationToken) =>
            {
                var id = await service.QueueAsync(request, cancellationToken);
                return Results.Accepted($"/api/v1/notifications/{id}", new { id });
            })
            .RequirePermission(PermissionNames.NotificationsSend)
            .WithTags("Notifications");

        var preferences = app.MapGroup("/api/v1/students/{studentId:guid}/communication-preferences")
            .WithTags("Notifications");
        preferences.MapGet("/", async (
                Guid studentId,
                INotificationService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.ListPreferencesAsync(studentId, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsRead);

        preferences.MapPut("/", async (
                Guid studentId,
                SetCommunicationPreferenceRequest request,
                INotificationService service,
                CancellationToken cancellationToken) =>
                Results.Ok(await service.SetPreferenceAsync(studentId, request, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsWrite)
            .WithSummary("Record or withdraw a student's communication consent for a channel.");

        return app;
    }
}
