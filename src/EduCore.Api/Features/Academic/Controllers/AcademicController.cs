using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Academic.Controllers;

public sealed class AcademicController(
    IStudentService students,
    IGroupService groups,
    IAttendanceService attendance,
    IReportingService reports)
{
    public IStudentService Students => students;
    public IGroupService Groups => groups;
    public IAttendanceService Attendance => attendance;
    public IReportingService Reports => reports;
}
