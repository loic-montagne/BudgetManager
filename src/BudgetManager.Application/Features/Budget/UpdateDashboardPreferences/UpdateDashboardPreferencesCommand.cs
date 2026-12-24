using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Common;
using BudgetManager.Application.Features.Budget.Dashboard;

namespace BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;

public sealed record DashboardCardSettings(Guid BudgetId, DashboardWidget VisibleWidgets, bool IsCollapsed, byte[]? RowVersion);

public sealed record UpdateDashboardPreferencesCommand(IReadOnlyList<DashboardCardSettings> Cards)
    : ICommand<IReadOnlyDictionary<Guid, byte[]>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => ApplicationRoles.All;
}
