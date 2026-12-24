using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Domain.Entities;

namespace BudgetManager.Infrastructure.Persistence;

internal sealed class DashboardBudgetPreferences
{
    public Guid UserId { get; init; }
    public Guid BudgetId { get; init; }
    public BudgetAccess Access { get; init; } = null!;
    public int? DisplayOrder { get; set; }
    public DashboardWidget VisibleWidgets { get; set; }
    public bool IsCollapsed { get; set; }
    public byte[] RowVersion { get; private set; } = null!;
}
