using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Exams.Controllers;

public sealed class ExamController(IExamService exams)
{
    public IExamService Exams => exams;
}
