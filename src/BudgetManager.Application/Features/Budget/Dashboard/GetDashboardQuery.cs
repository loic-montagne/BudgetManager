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

public sealed record DashboardDto(IReadOnlyCollection<GetAll.BudgetDto> Choices,
    IReadOnlyList<DashboardCardDto> Budgets);

public sealed record DashboardCardDto(BudgetSummary Summary, DashboardPreferencesDto Preferences, int DefaultOrder);

public sealed record DashboardPreferencesDto(Guid BudgetId, int? DisplayOrder,
    DashboardWidget VisibleWidgets, bool IsCollapsed, byte[]? RowVersion);

public sealed class GetDashboardQueryHandler(IBudgetQueries queries, ICurrentUser user)
    : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<DashboardDto> Handle(GetDashboardQuery request, CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var choices = await queries.GetAllAsync(userId, Domain.Enums.Permission.View, cancellationToken);
        var followed = choices.Where(x => x.IsFollowed).ToList();
        if (followed.Count == 0)
            return new(choices, []);

        var preferences = await queries.GetDashboardPreferencesAsync(userId, cancellationToken);
        var byId = preferences.ToDictionary(x => x.BudgetId);
        var transactions = await queries.GetFollowedTransactionsAsync(userId, cancellationToken);
        var byBudget = transactions.ToLookup(x => x.BudgetId);
        var cards = followed.Select((budget, index) => new DashboardCardDto(
            new BudgetSummary(budget, byBudget[budget.Id]),
            byId.GetValueOrDefault(budget.Id) ?? new(budget.Id, null, DashboardWidget.Default, false, null),
            index))
            .OrderBy(card => card.Preferences.DisplayOrder ?? int.MaxValue)
            .ToList();

        return new(choices, cards);
    }
}
