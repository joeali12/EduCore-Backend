using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Attendance;
using EduCore.Contracts.Common;

namespace EduCore.Api.Endpoints;

public static class AcademicEndpoints
{
    public static IEndpointRouteBuilder MapAcademicEndpoints(this IEndpointRouteBuilder app)
    {
        MapStudentEndpoints(app);
        MapGroupEndpoints(app);
        MapAttendanceEndpoints(app);
        return app;
    }

    private static void MapStudentEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/students").WithTags("Students");

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                string? search,
                IStudentService students,
                CancellationToken cancellationToken) =>
                Results.Ok(await students.ListAsync(cursor, limit ?? 50, search, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                IStudentService students,
                CancellationToken cancellationToken) =>
                Results.Ok(await students.GetAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsRead);

        group.MapPost("/", async (
                CreateStudentRequest request,
                IStudentService students,
                CancellationToken cancellationToken) =>
            {
                var created = await students.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/students/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapPut("/{id:guid}", async (
                Guid id,
                UpdateStudentRequest request,
                IStudentService students,
                CancellationToken cancellationToken) =>
                Results.Ok(await students.UpdateAsync(id, request, cancellationToken)))
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapDelete("/{id:guid}", async (
                Guid id,
                IStudentService students,
                CancellationToken cancellationToken) =>
            {
                await students.ArchiveAsync(id, cancellationToken);
                return Results.NoContent();
            })
            .RequirePermission(PermissionNames.StudentsWrite);

        group.MapPost("/import", async (
                IFormFile file,
                IStudentService students,
                CancellationToken cancellationToken) =>
            {
                if (file.Length is <= 0 or > 10 * 1024 * 1024)
                {
                    return Results.BadRequest(new ApiError("INVALID_FILE_SIZE", "The import file must be between 1 byte and 10 MB."));
                }

                await using var stream = file.OpenReadStream();
                return Results.Ok(await students.ImportAsync(stream, cancellationToken));
            })
            .RequirePermission(PermissionNames.StudentsWrite)
            .DisableAntiforgery()
            .WithSummary("Import students from an XLSX workbook.");

        group.MapPost("/export", async (IStudentService students, CancellationToken cancellationToken) =>
            {
                var job = await students.QueueExportAsync(cancellationToken);
                return Results.Accepted($"/api/v1/students/exports/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.StudentsRead)
            .WithSummary("Queue an audited tenant-scoped student workbook export.");

        group.MapGet("/exports/{id:guid}", async (
                Guid id,
                IReportingService reports,
                CancellationToken cancellationToken) =>
                Results.Ok(await reports.GetExportAsync(id, cancellationToken, "academic.students.export")))
            .RequirePermission(PermissionNames.StudentsRead)
            .WithSummary("Poll a student export and receive a short-lived private download URL when ready.");
    }

    private static void MapGroupEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/groups").WithTags("Groups");

        group.MapGet("/", async (
                string? cursor,
                int? limit,
                IGroupService groups,
                CancellationToken cancellationToken) =>
                Results.Ok(await groups.ListAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapGet("/{id:guid}", async (
                Guid id,
                IGroupService groups,
                CancellationToken cancellationToken) =>
                Results.Ok(await groups.GetAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapPost("/", async (
                CreateGroupRequest request,
                IGroupService groups,
                CancellationToken cancellationToken) =>
            {
                var created = await groups.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/v1/groups/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapGet("/{groupId:guid}/sessions", async (
                Guid groupId,
                IGroupService groups,
                CancellationToken cancellationToken) =>
                Results.Ok(await groups.ListSessionsAsync(groupId, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsRead);

        group.MapPost("/{groupId:guid}/sessions", async (
                Guid groupId,
                CreateClassSessionRequest request,
                IGroupService groups,
                CancellationToken cancellationToken) =>
                Results.Ok(await groups.CreateSessionAsync(groupId, request, cancellationToken)))
            .RequirePermission(PermissionNames.GroupsWrite);

        group.MapPost("/{groupId:guid}/enrollments", async (
                Guid groupId,
                EnrollmentRequest request,
                IGroupService groups,
                CancellationToken cancellationToken) =>
            {
                await groups.EnrollAsync(groupId, request.StudentId, cancellationToken);
                return Results.NoContent();
            })
            .RequirePermission(PermissionNames.GroupsWrite);
    }

    private static void MapAttendanceEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/attendance").WithTags("Attendance");

        group.MapPost("/", async (
                UpsertAttendanceRequest request,
                IAttendanceService attendance,
                CancellationToken cancellationToken) =>
                Results.Ok(await attendance.UpsertAsync(request, cancellationToken)))
            .RequirePermission(PermissionNames.AttendanceWrite);

        group.MapGet("/class-sessions/{classSessionId:guid}", async (
                Guid classSessionId,
                IAttendanceService attendance,
                CancellationToken cancellationToken) =>
                Results.Ok(await attendance.ListBySessionAsync(classSessionId, cancellationToken)))
            .RequirePermission(PermissionNames.AttendanceRead);
    }
}
