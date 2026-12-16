using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Attendance;
using EduCore.Contracts.Common;

using EduCore.Api.Features.Academic.Controllers;

namespace EduCore.Api.Features.Academic.Routes;

public static class AcademicRoutes
{
    public static IEndpointRouteBuilder MapAcademicRoutes(this IEndpointRouteBuilder app)
    {
        MapStudentEndpoints(app);
        MapGroupEndpoints(app);
        MapGroupClassroomEndpoints(app);
        MapAttendanceEndpoints(app);
        return app;
    }

    private static void MapStudentEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/students").WithTags("Students").WithFeatureValidation();

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                string? search,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Students.ListAsync(cursor, limit ?? 50, search, cancellationToken)))
            .RequireAnyPermission(PermissionNames.StudentsRead, PermissionNames.StudentsRosterRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Students.GetAsync(id, cancellationToken)))
            .RequireAnyPermission(PermissionNames.StudentsRead, PermissionNames.StudentsRosterRead);

        group.MapPost("/", async (
                CreateStudentRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Students.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/students/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapPut("/{id:guid}", async (
                Guid id,
                UpdateStudentRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Students.UpdateAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapDelete("/{id:guid}", async (
                Guid id,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Students.ArchiveAsync(id, cancellationToken);
                return Results.NoContent();
            })
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapPost("/{id:guid}/invite", async (
                Guid id,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Students.ReissueInviteAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsWrite)
            .WithSummary("Re-issue an activation link for an unactivated student.");

        group.MapPost("/{id:guid}/transfer", async (
                Guid id,
                TransferStudentRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.TransferStudentAsync(id, request, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsWrite, PermissionNames.StudentsWrite)
            .WithSummary("Atomically transfer a student from one group to another.");

        group.MapPost("/import", async (
                IFormFile file,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                if (file.Length is <= 0 or > 10 * 1024 * 1024)
                {
                    return Results.BadRequest(new ApiError("INVALID_FILE_SIZE", "The import file must be between 1 byte and 10 MB."));
                }

                await using var stream = file.OpenReadStream();
                return Results.Ok(await controller.Students.ImportAsync(stream, cancellationToken));
            })
            .RequirePermission(PermissionNames.StudentsWrite)
            .DisableAntiforgery()
            .WithSummary("Import students from an XLSX workbook.");

        group.MapPost("/export", async (AcademicController controller, CancellationToken cancellationToken) =>
            {
                var job = await controller.Students.QueueExportAsync(cancellationToken);
                return Results.Accepted($"/api/v1/students/exports/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.StudentsRead)
            .WithSummary("Queue an audited tenant-scoped student workbook export.");

        group.MapGet("/exports/{id:guid}", async (
                Guid id,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Reports.GetExportAsync(id, cancellationToken, "academic.students.export")))
            .RequirePermission(PermissionNames.StudentsRead)
            .WithSummary("Poll a student export and receive a short-lived private download URL when ready.");
    }

    private static void MapGroupEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/groups").WithTags("Groups").WithFeatureValidation();

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.ListAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.GetAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapPost("/", async (
                CreateGroupRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Groups.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/groups/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapPut("/{groupId:guid}/teacher", async (
                Guid groupId,
                AssignGroupTeacherRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.AssignTeacherAsync(groupId, request.TeacherId, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapPut("/{groupId:guid}/schedule", async (
                Guid groupId,
                UpdateGroupScheduleRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.UpdateScheduleAsync(groupId, request, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapGet("/{groupId:guid}/students", async (
                Guid groupId,
                string? cursor,
                int? limit,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.ListStudentsAsync(groupId, cursor, limit ?? 50, cancellationToken)))
            .RequireAnyPermission(PermissionNames.StudentsRead, PermissionNames.StudentsRosterRead);

        group.MapGet("/{groupId:guid}/sessions", async (
                Guid groupId,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.ListSessionsAsync(groupId, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapPost("/{groupId:guid}/sessions", async (
                Guid groupId,
                CreateClassSessionRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.CreateSessionAsync(groupId, request, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapPost("/{groupId:guid}/enrollments", async (
                Guid groupId,
                EnrollmentRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Groups.EnrollAsync(groupId, request.StudentId, cancellationToken);
                return Results.NoContent();
            })
            .RequireAnyPermission(PermissionNames.GroupsWrite, PermissionNames.StudentsWrite);

        group.MapDelete("/{groupId:guid}/enrollments/{studentId:guid}", async (
                Guid groupId,
                Guid studentId,
                AcademicController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Groups.UnenrollAsync(groupId, studentId, cancellationToken);
                return Results.NoContent();
            })
            .RequireAnyPermission(PermissionNames.GroupsWrite, PermissionNames.StudentsWrite);

        group.MapGet("/{groupId:guid}/analysis", async (
                Guid groupId,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.GetAnalysisAsync(groupId, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapGet("/{groupId:guid}/attendance-summary", async (
                Guid groupId,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Groups.GetAttendanceSummaryAsync(groupId, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);
    }

    private static void MapAttendanceEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/attendance").WithTags("Attendance").WithFeatureValidation();

        group.MapPost("/", async (
                UpsertAttendanceRequest request,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Attendance.UpsertAsync(request, cancellationToken)))
            .RequirePermission(PermissionNames.AttendanceWrite);

        group.MapGet("/class-sessions/{classSessionId:guid}", async (
                Guid classSessionId,
                AcademicController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Attendance.ListBySessionAsync(classSessionId, cancellationToken)))
            .RequirePermission(PermissionNames.AttendanceRead);
    }

    private static void MapGroupClassroomEndpoints(IEndpointRouteBuilder app)
    {
        var groups = app.MapGroup("/api/v1/groups/{groupId:guid}").WithTags("Group Classroom").WithFeatureValidation();
        groups.MapGet("/announcements", async (
                Guid groupId, IGroupClassroomService classroom, CancellationToken cancellationToken) =>
                Results.Ok(await classroom.ListAnnouncementsAsync(groupId, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsRead, PermissionNames.ContentRead);
        groups.MapPost("/announcements", async (
                Guid groupId, CreateGroupAnnouncementRequest request, IGroupClassroomService classroom,
                CancellationToken cancellationToken) =>
                Results.Ok(await classroom.CreateAnnouncementAsync(groupId, request, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsWrite, PermissionNames.ContentWrite);

        groups.MapGet("/assignments", async (
                Guid groupId, IGroupClassroomService classroom, CancellationToken cancellationToken) =>
                Results.Ok(await classroom.ListAssignmentsAsync(groupId, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsRead, PermissionNames.ContentRead);
        groups.MapPost("/assignments", async (
                Guid groupId, CreateGroupAssignmentRequest request, IGroupClassroomService classroom,
                CancellationToken cancellationToken) =>
                Results.Ok(await classroom.CreateAssignmentAsync(groupId, request, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsWrite, PermissionNames.ContentWrite);
        groups.MapGet("/assignments/submissions", async (
                Guid groupId, Guid? assignmentId, IGroupClassroomService classroom, CancellationToken cancellationToken) =>
                Results.Ok(await classroom.ListSubmissionsAsync(groupId, assignmentId, cancellationToken)))
            .RequireAnyPermission(PermissionNames.GroupsRead, PermissionNames.ContentRead);

        app.MapPost("/api/v1/assignments/{assignmentId:guid}/submissions", async (
                Guid assignmentId, SubmitGroupAssignmentRequest request, IGroupClassroomService classroom,
                CancellationToken cancellationToken) =>
                Results.Ok(await classroom.SubmitAssignmentAsync(assignmentId, request, cancellationToken)))
            .RequireAnyPermission(PermissionNames.FilesUpload, PermissionNames.ContentWrite)
            .WithTags("Group Classroom").WithFeatureValidation();

        var signals = app.MapGroup("/api/v1/operational-signals").WithTags("Operational Signals").WithFeatureValidation();
        signals.MapGet("/", async (
                Guid? groupId, bool? unresolvedOnly, IGroupClassroomService classroom, CancellationToken cancellationToken) =>
                Results.Ok(await classroom.ListSignalsAsync(groupId, unresolvedOnly ?? false, cancellationToken)))
            .RequirePermission(PermissionNames.AlertsRead);
        signals.MapPost("/groups/{groupId:guid}", async (
                Guid groupId, CreateGroupOperationalSignalRequest request, IGroupClassroomService classroom,
                CancellationToken cancellationToken) =>
                Results.Created("/api/v1/operational-signals", await classroom.CreateSignalAsync(groupId, request, cancellationToken)))
            .RequirePermission(PermissionNames.AlertsWrite);
        signals.MapPost("/{signalId:guid}/resolve", async (
                Guid signalId, IGroupClassroomService classroom, CancellationToken cancellationToken) =>
                Results.Ok(await classroom.ResolveSignalAsync(signalId, cancellationToken)))
            .RequirePermission(PermissionNames.AlertsWrite);
    }
}
