using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class DashboardPreferencesTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Fact]
    public async Task UpdatePreferences_RejectsMissingTokenInvalidWidgetsAndUnfollowedBudgets()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        await new BudgetRepository(Context).SetFollowedAsync(budget.Id, owner.Id, true, ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/Home/Index", ct);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        const string url = "/Home/UpdateDashboardPreferences";
        DashboardCardSettings card = new(budget.Id, DashboardWidget.All, false, null);

        using var missingToken = await client.PostAsJsonAsync(url, new[] { card }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        client.DefaultRequestHeaders.Add("XSRF-TOKEN", WebUtility.HtmlDecode(token.Groups[1].Value));
        using var invalid = await client.PostAsJsonAsync(url, new[] { card with { VisibleWidgets = (DashboardWidget)32 } }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await new BudgetRepository(Context).SetFollowedAsync(budget.Id, owner.Id, false, ct);
        using var stale = await client.PostAsJsonAsync(url, new[] { card }, ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.False(await Context.Set<DashboardBudgetPreferences>().AnyAsync(ct));
    }

    [Fact]
    public async Task LockedBudget_PreferencesBelongToEachReaderAndAreRemovedWithAccess()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        budget.Lock(owner.Id);
        await Context.SaveChangesAsync(ct);
        var version = budget.RowVersion;
        var updatedOn = budget.UpdatedOn;
        var repository = new BudgetRepository(Context);
        await repository.SetFollowedAsync(budget.Id, owner.Id, true, ct);
        await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct);
        var save = new DashboardPreferencesRepository(Context);
        await save.SaveAsync(owner.Id, [new(budget.Id, DashboardWidget.All, false, null)], ct);
        await save.SaveAsync(reader.Id, [new(budget.Id, DashboardWidget.None, true, null)], ct);

        var queries = new BudgetQueries(Context, NullLogger<BudgetQueries>.Instance);
        var preferences = Assert.Single(await queries.GetDashboardPreferencesAsync(reader.Id, ct));
        Assert.Equal(DashboardWidget.None, preferences.VisibleWidgets);
        Assert.True(preferences.IsCollapsed);
        var detail = await queries.GetByIdAsync(budget.Id, owner.Id, Permission.View, ct);
        Assert.Equal(version, detail!.RowVersion);
        Assert.Equal(updatedOn, detail.UpdatedOn);

        await repository.SetFollowedAsync(budget.Id, reader.Id, false, ct);
        Assert.Empty(await queries.GetDashboardPreferencesAsync(reader.Id, ct));
        await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct);
        var restored = Assert.Single(await queries.GetDashboardPreferencesAsync(reader.Id, ct));
        Assert.Null(restored.DisplayOrder);
        Assert.True(restored.IsCollapsed);
        Assert.Equal(DashboardWidget.None, restored.VisibleWidgets);

        Context.ChangeTracker.Clear();
        var tracked = await Context.Budgets.Include(x => x.Accesses).SingleAsync(x => x.Id == budget.Id, ct);
        tracked.Unlock(owner.Id);
        tracked.SetPermissions(reader.Id, Permission.None, owner.Id);
        await Context.SaveChangesAsync(ct);
        var remaining = await Context.Set<DashboardBudgetPreferences>().SingleAsync(ct);
        Assert.Equal(owner.Id, remaining.UserId);
        Assert.Equal(DashboardWidget.All, remaining.VisibleWidgets);
        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            save.SaveAsync(reader.Id, [new(budget.Id, DashboardWidget.All, false, restored.RowVersion)], ct));
    }

    [Fact]
    public async Task DeleteBudget_CascadesPreferencesForAllUsersAndPreservesOtherBudgets()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        var other = Budget.Create("Other", owner.Id);
        Context.Add(other);
        await Context.SaveChangesAsync(ct);

        var budgets = new BudgetRepository(Context);
        await budgets.SetFollowedAsync(budget.Id, owner.Id, true, ct);
        await budgets.SetFollowedAsync(budget.Id, reader.Id, true, ct);
        await budgets.SetFollowedAsync(other.Id, owner.Id, true, ct);
        var preferences = new DashboardPreferencesRepository(Context);
        var versions = await preferences.SaveAsync(owner.Id, [
            new(budget.Id, DashboardWidget.Default, false, null),
            new(other.Id, DashboardWidget.Savings, true, null)
        ], ct);
        await preferences.SaveAsync(reader.Id, [new(budget.Id, DashboardWidget.All, true, null)], ct);

        // Leave dependents untracked so SQL Server must perform both cascade deletes.
        await using var db = CreateContext();
        var rows = db.Set<DashboardBudgetPreferences>().AsNoTracking();
        Assert.Equal(2, await rows.CountAsync(x => x.BudgetId == budget.Id, ct));
        var target = await db.Budgets.SingleAsync(x => x.Id == budget.Id, ct);

        // Act
        await new BudgetRepository(db).DeleteAsync(target, ct);

        // Assert
        Assert.False(await db.BudgetAccesses.AnyAsync(x => x.BudgetId == budget.Id, ct));
        var remaining = await rows.SingleAsync(ct);
        Assert.Equal(other.Id, remaining.BudgetId);
        Assert.Equal(owner.Id, remaining.UserId);
        Assert.Equal(versions[other.Id], remaining.RowVersion);
    }

    [Fact]
    public async Task Save_RejectsStaleVersionsAndChangedFollowListsWithoutPartialWrites()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var other = Budget.Create("Other", owner.Id);
        Context.Add(other);
        await Context.SaveChangesAsync(ct);
        var repository = new BudgetRepository(Context);
        await repository.SetFollowedAsync(budget.Id, owner.Id, true, ct);
        await repository.SetFollowedAsync(other.Id, owner.Id, true, ct);
        DashboardCardSettings first = new(other.Id, DashboardWidget.Savings, true, null);
        DashboardCardSettings second = new(budget.Id, DashboardWidget.Default, false, null);
        var save = new DashboardPreferencesRepository(Context);
        var versions = await save.SaveAsync(owner.Id, [first, second], ct);
        await using var another = CreateContext();
        var concurrent = new DashboardPreferencesRepository(another);
        await Assert.ThrowsAsync<ConcurrencyException>(() => concurrent.SaveAsync(owner.Id, [first, second], ct));
        first = first with { RowVersion = versions[other.Id] };
        second = second with { RowVersion = versions[budget.Id] };
        var latest = await save.SaveAsync(owner.Id, [first, second with { IsCollapsed = true }], ct);
        Assert.NotEqual(versions[budget.Id], latest[budget.Id]);
        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            concurrent.SaveAsync(owner.Id, [first with { VisibleWidgets = DashboardWidget.None }, second], ct));
        await Assert.ThrowsAsync<ConcurrencyException>(() => save.SaveAsync(owner.Id, [first], ct));
        var stored = await Context.Set<DashboardBudgetPreferences>().AsNoTracking().OrderBy(x => x.DisplayOrder).ToListAsync(ct);
        Assert.Equal([other.Id, budget.Id], stored.Select(x => x.BudgetId));
        Assert.Equal(DashboardWidget.Savings, stored[0].VisibleWidgets);
        Assert.True(stored[1].IsCollapsed);
    }
}
