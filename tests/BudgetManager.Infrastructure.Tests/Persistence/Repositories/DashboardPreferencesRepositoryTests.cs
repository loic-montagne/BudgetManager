using System.Data;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence.Repositories;

public sealed class DashboardPreferencesRepositoryTests
{
    [Fact]
    public async Task SaveAsync_InsertsAndUpdatesCardsInSubmittedOrderInOneTransaction()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var userId = Guid.NewGuid();
        var existingId = Guid.NewGuid();
        var newId = Guid.NewGuid();
        byte[] version = [0, 0, 0, 0, 0, 0, 0, 1];
        var rows = FollowedCards();
        rows.Rows.Add(existingId, userId, existingId, 0, false, version, (int)DashboardWidget.Default);
        rows.Rows.Add(newId);
        var queries = new InterceptedQueries();
        queries.AddRows(rows);
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = queries.CreateContext(saves, transactions);

        // Act
        var versions = await new DashboardPreferencesRepository(context).SaveAsync(userId, [
            new(newId, DashboardWidget.Savings, false, null),
            new(existingId, DashboardWidget.None, true, version)
        ], token);

        // Assert
        var save = Assert.Single(saves.Calls);
        Assert.True(save.IsInTransaction);
        Assert.Equal(token, save.CancellationToken);
        var added = Assert.IsType<DashboardBudgetPreferences>(Assert.Single(save.Entries, x => x.State == EntityState.Added).Entity);
        Assert.Equal((userId, newId), (added.UserId, added.BudgetId));
        Assert.Equal(0, added.DisplayOrder);
        Assert.Equal(DashboardWidget.Savings, added.VisibleWidgets);
        Assert.False(added.IsCollapsed);
        var updated = Assert.IsType<DashboardBudgetPreferences>(Assert.Single(save.Entries, x => x.State == EntityState.Modified).Entity);
        Assert.Equal((userId, existingId), (updated.UserId, updated.BudgetId));
        Assert.Equal(1, updated.DisplayOrder);
        Assert.Equal(DashboardWidget.None, updated.VisibleWidgets);
        Assert.True(updated.IsCollapsed);
        Assert.Equal(1, transactions.Commits);
        Assert.Equal(2, versions.Count);
        Assert.Equal(version, versions[existingId]);
        Assert.Contains(newId, versions.Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveAsync_WhenBudgetOrVersionChanged_RejectsTheEntireListBeforeSaving(bool sameBudget)
    {
        // Arrange
        var userId = Guid.NewGuid();
        var budgetId = Guid.NewGuid();
        byte[] version = [0, 0, 0, 0, 0, 0, 0, 1];
        var rows = FollowedCards();
        rows.Rows.Add(budgetId, userId, budgetId, 0, false, version, (int)DashboardWidget.Default);
        var queries = new InterceptedQueries();
        queries.AddRows(rows);
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = queries.CreateContext(saves, transactions);
        var card = new DashboardCardSettings(sameBudget ? budgetId : Guid.NewGuid(),
            DashboardWidget.All, true, sameBudget ? new byte[8] : version);

        // Act
        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            new DashboardPreferencesRepository(context).SaveAsync(userId, [card], TestContext.Current.CancellationToken));

        // Assert
        Assert.Empty(saves.Calls);
        Assert.Equal(0, transactions.Commits);
    }

    private static DataTable FollowedCards()
    {
        // The left join returns an access even when the user has never saved its card.
        var rows = new DataTable();
        rows.Columns.Add("BudgetId", typeof(Guid));
        rows.Columns.Add("UserId", typeof(Guid));
        rows.Columns.Add("SettingsBudgetId", typeof(Guid));
        rows.Columns.Add("DisplayOrder", typeof(int));
        rows.Columns.Add("IsCollapsed", typeof(bool));
        rows.Columns.Add("RowVersion", typeof(byte[]));
        rows.Columns.Add("VisibleWidgets", typeof(int));
        return rows;
    }
}
