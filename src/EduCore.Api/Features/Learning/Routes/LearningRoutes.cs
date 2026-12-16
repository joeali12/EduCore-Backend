using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;

using EduCore.Api.Features.Learning.Controllers;

namespace EduCore.Api.Features.Learning.Routes;

public static class LearningRoutes
{
    public static IEndpointRouteBuilder MapLearningRoutes(this IEndpointRouteBuilder app)
    {
        var ai = app.MapGroup("/api/v1/ai").WithTags("AI").WithFeatureValidation();

        ai.MapGet("/jobs", async (
                string? cursor,
                int? limit,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.ListJobsAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate);

        ai.MapGet("/jobs/{id:guid}", async (
                Guid id,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.GetJobAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate);

        ai.MapGet("/status", async (
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.GetStatusAsync(cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Report whether the configured AI service is reachable.");

        ai.MapPost("/ask", async (
                AskAiRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.AskAsync(request, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Answer a teacher/student question from selected course material.");

        ai.MapPost("/ask/stream", async (
                AskAiRequest request,
                HttpContext http,
                LearningController controller,
                CancellationToken cancellationToken) =>
            {
                http.Response.StatusCode = StatusCodes.Status200OK;
                http.Response.ContentType = "text/event-stream; charset=utf-8";
                http.Response.Headers.CacheControl = "no-cache";
                http.Response.Headers["X-Accel-Buffering"] = "no";

                await foreach (var chunk in controller.Ai.AskStreamAsync(request, cancellationToken))
                {
                    var line = $"data: {System.Text.Json.JsonSerializer.Serialize(new { token = chunk })}\n\n";
                    await http.Response.WriteAsync(line, cancellationToken);
                    await http.Response.Body.FlushAsync(cancellationToken);
                }

                await http.Response.WriteAsync("data: {\"done\":true,\"model\":\"Volt IQ\"}\n\n", cancellationToken);
                await http.Response.Body.FlushAsync(cancellationToken);
            })
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Stream a real-time SSE response from Volt IQ.");

        ai.MapPost("/exams", async (
                CreateAiExamRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
            {
                var job = await controller.Ai.QueueExamAsync(request, cancellationToken);
                return Results.Accepted($"/api/v1/ai/jobs/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Queue an AI draft exam. Output remains a draft until a teacher approves it.");

        ai.MapPost("/exams/draft", async (
                CreateAiExamRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.DraftExamAsync(request, cancellationToken)))
            .RequirePermission(PermissionNames.AiGenerate)
            .WithSummary("Generate a structured AI exam draft synchronously with optional difficulty mix.");

        ai.MapPost("/jobs/{id:guid}/review", async (
                Guid id,
                ReviewAiJobRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Ai.ReviewAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.ExamsApprove)
            .WithSummary("Teacher review: approve or reject an AI draft. Approval creates or finalizes the draft exam.");

        var files = app.MapGroup("/api/v1/files").WithTags("Files").WithFeatureValidation();

        files.MapGet("/", async (
                Guid? groupId,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Files.ListAsync(groupId, cancellationToken)))
            .RequireAnyPermission(PermissionNames.FilesRead, PermissionNames.FilesUpload, PermissionNames.ContentRead);

        files.MapPost("/uploads", async (
                CreateFileUploadRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Files.CreateUploadAsync(request, cancellationToken)))
            .RequireAnyPermission(PermissionNames.FilesUpload, PermissionNames.ContentWrite)
            .WithSummary("Create a short-lived direct-upload URL. The file is not trusted until completed.");

        files.MapPut("/{id:guid}/content", async (
                Guid id,
                HttpRequest http,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Files.AcceptDirectUploadAsync(id, http.Body, http.ContentType, cancellationToken)))
            .RequireAnyPermission(PermissionNames.FilesUpload, PermissionNames.ContentWrite)
            .DisableAntiforgery()
            .WithSummary("Receive the file bytes through the API so the browser never talks to object storage directly.");

        files.MapPost("/{id:guid}/complete", async (
                Guid id,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Files.CompleteUploadAsync(id, cancellationToken)))
            .RequireAnyPermission(PermissionNames.FilesUpload, PermissionNames.ContentWrite);

        files.MapPost("/{id:guid}/text", async (
                Guid id,
                AttachFileTextRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Files.AttachExtractedTextAsync(id, request.Text, cancellationToken);
                return Results.NoContent();
            })
            .RequirePermission(PermissionNames.ContentWrite)
            .WithSummary("Store extracted course text for AI. The raw extraction is never returned to clients.");

        files.MapGet("/{id:guid}/download", async (
                Guid id,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Files.CreateDownloadAsync(id, cancellationToken)))
            // Model B: uploaders (FilesUpload), readers (FilesRead), and owners
            // (UsersManage) must reach the service ACL; FilesUpload alone was
            // rejecting read-only principals before CreateDownloadAsync ran.
            .RequireAnyPermission(
                PermissionNames.FilesUpload,
                PermissionNames.FilesRead,
                PermissionNames.ContentRead,
                PermissionNames.ContentWrite,
                PermissionNames.UsersManage);

        app.MapPost("/api/v1/notifications", async (
                QueueNotificationRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
            {
                var id = await controller.Notifications.QueueAsync(request, cancellationToken);
                return Results.Accepted($"/api/v1/notifications/{id}", new { id });
            })
            .RequirePermission(PermissionNames.NotificationsSend)
            .WithTags("Notifications").WithFeatureValidation();

        var preferences = app.MapGroup("/api/v1/students/{studentId:guid}/communication-preferences")
            .WithTags("Notifications").WithFeatureValidation();
        preferences.MapGet("/", async (
                Guid studentId,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Notifications.ListPreferencesAsync(studentId, cancellationToken)))
            .RequireAnyPermission(PermissionNames.StudentsRead, PermissionNames.StudentsParentsRead);

        preferences.MapPut("/", async (
                Guid studentId,
                SetCommunicationPreferenceRequest request,
                LearningController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Notifications.SetPreferenceAsync(studentId, request, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsWrite)
            .WithSummary("Record or withdraw a student's communication consent for a channel.");

        return app;
    }
}
