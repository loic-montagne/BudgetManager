using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common;
using MediatR;

namespace BudgetManager.Application.Features.Budget.Dashboard;

public sealed record GetDashboardQuery : IQuery<DashboardDto>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => ApplicationRoles.All;
}

public sealed record DashboardDto(Guid UserId, IReadOnlyCollection<GetAll.BudgetDto> Choices,
    IReadOnlyList<BudgetSummary> Budgets);

public sealed class GetDashboardQueryHandler(IBudgetQueries queries, ICurrentUser user)
    : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<DashboardDto> Handle(GetDashboardQuery request, CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var choices = await queries.GetAllAsync(userId, Domain.Enums.Permission.View, cancellationToken);
        var followed = choices.Where(x => x.IsFollowed).ToList();
        if (followed.Count == 0)
            return new(userId, choices, []);

        var transactions = await queries.GetFollowedTransactionsAsync(userId, cancellationToken);
        var byBudget = transactions.ToLookup(x => x.BudgetId);
        return new(userId, choices, followed.Select(x => new BudgetSummary(x, byBudget[x.Id])).ToList());
    }
}
