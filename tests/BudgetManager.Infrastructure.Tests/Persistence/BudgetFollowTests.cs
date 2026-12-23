using System.Data;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class BudgetFollowTests
{
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task SetFollowedAsync_UpdatesOnlyTheCallersVisibleBudget(bool follow, int affectedRows)
    {
        var commands = new InterceptedQueries { AffectedRows = affectedRows };
        await using var context = commands.CreateContext();
        var budgetId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var updated = await new BudgetRepository(context).SetFollowedAsync(
            budgetId, userId, follow, TestContext.Current.CancellationToken);

        Assert.Equal(affectedRows == 1, updated);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("UPDATE", command.Sql);
        Assert.Contains("[IsFollowed]", command.Sql);
        Assert.Contains(budgetId, command.Parameters.Values);
        Assert.Contains(follow, command.Parameters.Values);
        AssertVisibility(command, userId);
    }

    [Fact]
    public async Task GetFollowedTransactionsAsync_RequiresFollowedAccessAndProjectsSavingsAccounts()
    {
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var userId = Guid.NewGuid();
        var queries = new BudgetQueries(context, NullLogger<BudgetQueries>.Instance);

        var items = await queries.GetFollowedTransactionsAsync(userId, TestContext.Current.CancellationToken);

        Assert.Empty(items);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("[IsFollowed] = CAST(1 AS bit)", command.Sql);
        Assert.Contains("[IsSavingsAccount]", command.Sql);
        Assert.Contains("LEFT JOIN [Accounts]", command.Sql);
        AssertVisibility(command, userId);
    }

    [Fact]
    public async Task GetAllAsync_ProjectsFollowStateWithoutFilteringOutUnfollowedBudgets()
    {
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var userId = Guid.NewGuid();
        var queries = new BudgetQueries(context, NullLogger<BudgetQueries>.Instance);

        var choices = await queries.GetAllAsync(userId, Permission.View, TestContext.Current.CancellationToken);

        Assert.Empty(choices);
        var command = Assert.Single(commands.Calls);
        var parts = command.Sql.Split("WHERE");
        Assert.Contains("[IsFollowed]", parts[0]);
        Assert.DoesNotContain("[IsFollowed]", parts[1]);
        Assert.Matches(@"ORDER BY \[\w+\]\.\[Name\](?! DESC)", command.Sql);
        Assert.Contains("LEFT JOIN [AspNetUsers]", command.Sql);
        Assert.Contains("[Id] IS NULL THEN NULL", parts[0]);
        Assert.Matches(@"\[FirstName\].*N' '.*\[LastName\]", parts[0]);
        Assert.Matches(@"\[UserId\] = @\w+ AND \(", parts[1]);
        Assert.Matches(@"\[Permissions\] & (@\w+) = \1", parts[1]);
        AssertVisibility(command, userId);
    }

    private static void AssertVisibility(InterceptedQueries.CapturedQuery command, Guid userId)
    {
        Assert.Contains(userId, command.Parameters.Values);
        Assert.Contains("[UserId] =", command.Sql);
        Assert.Contains("[IsOwner] = CAST(1 AS bit) OR", command.Sql);
        Assert.Contains("[Permissions] &", command.Sql);
    }
}
