using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Common;

namespace BudgetManager.Application.Features.User.FindForBudgetSharing;

public sealed record FindUserForBudgetSharingByEmailQuery(string Email) : IQuery<BudgetShareUserDto?>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => ApplicationRoles.All;
}
