using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Finance.Controllers;

public sealed class FinanceController(IFinanceService finance)
{
    public IFinanceService Finance => finance;
}
