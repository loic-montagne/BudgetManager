using BudgetManager.Application.Abstractions.Persistence;
using MediatR;

namespace BudgetManager.Application.Features.User.FindForBudgetSharing;

public sealed class FindUserForBudgetSharingByEmailQueryHandler(IUserQueries queries) : IRequestHandler<FindUserForBudgetSharingByEmailQuery, BudgetShareUserDto?>
{
    public async Task<BudgetShareUserDto?> Handle(FindUserForBudgetSharingByEmailQuery request, CancellationToken cancellationToken)
    {
        return await queries.FindForBudgetSharingByEmailAsync(request.Email, cancellationToken);
    }
}
