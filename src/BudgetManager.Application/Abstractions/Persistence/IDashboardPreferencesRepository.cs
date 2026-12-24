using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;

namespace BudgetManager.Application.Abstractions.Persistence;

public interface IDashboardPreferencesRepository
{
    /// <summary>Saves the complete ordered list of followed cards and returns their new row versions.</summary>
    Task<IReadOnlyDictionary<Guid, byte[]>> SaveAsync(Guid userId, IReadOnlyList<DashboardCardSettings> cards,
        CancellationToken cancellationToken);
}
