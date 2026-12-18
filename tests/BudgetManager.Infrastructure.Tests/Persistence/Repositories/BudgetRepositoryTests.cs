using System.Text.RegularExpressions;
using BudgetManager.Application.Exceptions;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence.Repositories;

public sealed class BudgetRepositoryTests
{
    [Fact]
    public async Task UpdateAsync_WhenOnlyAnAccessChanges_MarksTheBudgetAsModified()
    {
        var saves = new InterceptedSaves();
        await using var context = saves.CreateContext();
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var budget = Budget.Create("Household", ownerId);
        budget.SetPermissions(memberId, Permission.View, ownerId);
        context.Attach(budget);
        var access = budget.Accesses.Single(item => item.UserId == memberId);
        budget.SetPermissions(memberId, Permission.View | Permission.Edit, ownerId);
        Assert.Equal(EntityState.Unchanged, context.Entry(budget).State);

        await new BudgetRepository(context).UpdateAsync(budget, TestContext.Current.CancellationToken);

        var save = Assert.Single(saves.Calls);
        Assert.Contains((budget, EntityState.Modified), save.Entries);
        Assert.Contains((access, EntityState.Modified), save.Entries);
    }

    [Fact]
    public async Task UpdateAsync_WhenTheBudgetIsDetached_RejectsItBeforeSaving()
    {
        var saves = new InterceptedSaves();
        await using var context = saves.CreateContext();
        var budget = Budget.Create("Household", Guid.NewGuid());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new BudgetRepository(context).UpdateAsync(budget, TestContext.Current.CancellationToken));

        Assert.Contains("budget must be tracked", error.Message);
        Assert.Empty(saves.Calls);
        Assert.Equal(EntityState.Detached, context.Entry(budget).State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateOrTransfer_WhenTheBudgetIsNull_RejectsTheBudgetArgument(bool transfer)
    {
        await using var context = new InterceptedQueries().CreateContext();
        var repository = new BudgetRepository(context);
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentNullException>("budget", () => transfer
            ? repository.TransferOwnershipAsync(null!, Guid.NewGuid(), token)
            : repository.UpdateAsync(null!, token));
    }

    [Fact]
    public async Task UpdateAsync_WhenTheBudgetIsRenamed_OnlyMarksTheNameAsModified()
    {
        var saves = new InterceptedSaves();
        await using var context = saves.CreateContext();
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Household", ownerId);
        context.Attach(budget);
        budget.Rename("Family", ownerId);

        await new BudgetRepository(context).UpdateAsync(budget, TestContext.Current.CancellationToken);

        Assert.Contains((budget, EntityState.Modified), Assert.Single(saves.Calls).Entries);
        var modifiedProperty = Assert.Single(context.Entry(budget).Properties, property => property.IsModified);
        Assert.Equal(nameof(Budget.Name), modifiedProperty.Metadata.Name);
    }

    [Fact]
    public async Task TransferOwnershipAsync_DemotesThePreviousOwnerAndSavesTheBudgetInTheSameTransaction()
    {
        var commands = new InterceptedQueries { AffectedRows = 1 };
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var previousOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var budget = Budget.Create("Household", previousOwnerId);
        budget.GrantAccess(newOwnerId, Permission.View, previousOwnerId);
        context.Attach(budget);
        budget.TransferOwnership(newOwnerId, previousOwnerId);
        var token = TestContext.Current.CancellationToken;

        await new BudgetRepository(context).TransferOwnershipAsync(budget, previousOwnerId, token);

        var command = Assert.Single(commands.Calls);
        Assert.True(command.IsInTransaction);
        var assignment = Regex.Match(command.Sql, @"SET \[\w+\]\.\[IsOwner\] = (@\w+)");
        Assert.True(assignment.Success, command.Sql);
        Assert.Equal(false, command.Parameters[assignment.Groups[1].Value]);
        Assert.Matches(@"WHERE \[\w+\]\.\[BudgetId\] = @\w+ AND \[\w+\]\.\[UserId\] = @\w+ AND \[\w+\]\.\[IsOwner\] = CAST\(1 AS bit\)", command.Sql);
        Assert.Contains(budget.Id, command.Parameters.Values);
        Assert.Contains(previousOwnerId, command.Parameters.Values);
        var save = Assert.Single(saves.Calls);
        Assert.True(save.IsInTransaction);
        Assert.Contains((budget, EntityState.Modified), save.Entries);
        Assert.Contains(save.Entries, entry => entry is { Entity: BudgetAccess { IsOwner: true } access, State: EntityState.Modified }
            && access.UserId == newOwnerId);
        Assert.Equal(token, Assert.Single(transactions.Starts).CancellationToken);
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task TransferOwnershipAsync_WhenTheDemotionDoesNotAffectExactlyOneRow_RollsBackBeforeSaving(int affectedRows)
    {
        var commands = new InterceptedQueries { AffectedRows = affectedRows };
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var previousOwnerId = Guid.NewGuid();
        var budget = Budget.Create("Household", previousOwnerId);
        context.Attach(budget);

        var error = await Assert.ThrowsAsync<BudgetManager.Application.Exceptions.ConcurrencyException>(() => new BudgetRepository(context)
            .TransferOwnershipAsync(budget, previousOwnerId, TestContext.Current.CancellationToken));

        Assert.Equal("The previous budget owner could not be updated.", error.Message);
        Assert.Single(commands.Calls);
        Assert.Empty(saves.Calls);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Fact]
    public async Task TransferOwnershipAsync_WhenSavingFails_RollsBackThePreviousOwnerDemotion()
    {
        var commands = new InterceptedQueries { AffectedRows = 1 };
        var cause = new DbUpdateException("The new owner violates a constraint.");
        var saves = new InterceptedSaves { Failure = cause };
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var previousOwnerId = Guid.NewGuid();
        var budget = Budget.Create("Household", previousOwnerId);
        context.Attach(budget);

        var error = await Assert.ThrowsAsync<UpdateException>(() => new BudgetRepository(context)
            .TransferOwnershipAsync(budget, previousOwnerId, TestContext.Current.CancellationToken));

        Assert.Same(cause, error.InnerException);
        Assert.Single(commands.Calls);
        Assert.True(Assert.Single(saves.Calls).IsInTransaction);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Fact]
    public async Task TransferOwnershipAsync_WhenTheBudgetIsDetached_FailsBeforeStartingATransaction()
    {
        var commands = new InterceptedQueries();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(transactions);
        var previousOwnerId = Guid.NewGuid();
        var budget = Budget.Create("Household", previousOwnerId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new BudgetRepository(context)
            .TransferOwnershipAsync(budget, previousOwnerId, TestContext.Current.CancellationToken));

        Assert.Equal("The budget must be tracked before it can be updated.", error.Message);
        Assert.Empty(transactions.Starts);
        Assert.Empty(commands.Calls);
    }
}
