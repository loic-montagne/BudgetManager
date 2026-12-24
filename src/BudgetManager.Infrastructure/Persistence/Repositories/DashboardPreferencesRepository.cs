using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace BudgetManager.Infrastructure.Persistence.Repositories;

internal sealed class DashboardPreferencesRepository(ApplicationDbContext context) : IDashboardPreferencesRepository
{
    public async Task<IReadOnlyDictionary<Guid, byte[]>> SaveAsync(Guid userId, IReadOnlyList<DashboardCardSettings> cards,
        CancellationToken cancellationToken)
    {
        // Keep the set of visible, followed accesses stable through the first insert as well as updates.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var preferences = context.Set<DashboardBudgetPreferences>();
        var current = await context.BudgetAccesses
            .Where(a => a.UserId == userId && a.IsFollowed &&
                (a.IsOwner || (EF.Property<Permission>(a, BudgetAccess.PermissionsPropertyName) & Permission.View) == Permission.View))
            .LeftJoin(preferences, a => new { a.UserId, a.BudgetId }, p => new { p.UserId, p.BudgetId },
                (access, settings) => new
                {
                    access.BudgetId,
                    Settings = settings,
                    // Always compare the database version, even if EF already tracks the entity.
                    Version = settings == null ? null : settings.RowVersion
                })
            .ToDictionaryAsync(x => x.BudgetId, cancellationToken);

        if (current.Count != cards.Count || cards.Any(card =>
            !current.TryGetValue(card.BudgetId, out var saved) ||
            !card.RowVersion.AsSpan().SequenceEqual(saved.Version)))
        {
            throw new ConcurrencyException("Dashboard preferences changed.", new InvalidOperationException("Stale dashboard."));
        }

        var updated = new List<DashboardBudgetPreferences>(cards.Count);
        for (var index = 0; index < cards.Count; index++)
        {
            var card = cards[index];
            var settings = current[card.BudgetId].Settings;
            if (settings is null)
            {
                settings = new DashboardBudgetPreferences { UserId = userId, BudgetId = card.BudgetId };
                preferences.Add(settings);
            }

            settings.DisplayOrder = index;
            settings.VisibleWidgets = card.VisibleWidgets;
            settings.IsCollapsed = card.IsCollapsed;
            updated.Add(settings);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return updated.ToDictionary(x => x.BudgetId, x => x.RowVersion);
    }
}
