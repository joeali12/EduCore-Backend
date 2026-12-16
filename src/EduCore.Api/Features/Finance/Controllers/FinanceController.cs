using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Finance.Controllers;

public sealed class FinanceController(IFinanceService finance, IF6CollectService f6)
{
    public IFinanceService Finance => finance;
    public IF6CollectService F6 => f6;
}
