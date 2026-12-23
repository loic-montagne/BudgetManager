using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Contexts;
using BudgetManager.Application.Enums;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class ContextBranchCoverageTests
{
    [Fact]
    public async Task BudgetCategoryContext_RetriesMissingCategoryAndCachesItOnceAvailable()
    {
        var category = BudgetCategory.Create("Category", null);
        var token = TestContext.Current.CancellationToken;
        var repository = Substitute.For<IBudgetCategoryRepository>();
        repository.GetTrackedByIdAsync(category.Id, token).Returns((BudgetCategory?)null, category);
        var context = new BudgetCategoryContext(repository, new EntityCacheContext());

        Assert.False(await context.IsAssociatedToBudgetAsync(category.Id, Guid.NewGuid(), token));
        Assert.Same(category, await context.GetRequiredAsync(category.Id, token));
        Assert.True(await context.ExistsAsync(category.Id, token));
        await repository.Received(2).GetTrackedByIdAsync(category.Id, token);
    }

    [Fact]
    public async Task BudgetContext_RevocationImmediatelyAffectsCachedMemberPermissions()
    {
        var owner = Guid.NewGuid();
        var member = new TestCurrentUser();
        var budget = Budget.Create("Household", owner);
        budget.SetPermissions(member.RequiredUserId, Permission.View, owner);
        var repository = Substitute.For<IBudgetRepository>();
        var token = TestContext.Current.CancellationToken;
        repository.GetTrackedByIdAsync(budget.Id, token).Returns(budget);
        var context = new BudgetContext(repository, new EntityCacheContext(), member);

        Assert.True(await context.HasCurrentUserPermissionAsync(budget.Id, Permission.View, token));
        Assert.False(await context.HasCurrentUserPermissionAsync(budget.Id, Permission.Edit, token));
        budget.RevokeAccess(member.RequiredUserId, Permission.View, owner);

        Assert.False(await context.HasCurrentUserPermissionAsync(budget.Id, Permission.View, token));
        await repository.Received(1).GetTrackedByIdAsync(budget.Id, token);
    }

    [Fact]
    public async Task TransactionContext_WhenTransactionIsMissing_DeniesCombinedMembership()
    {
        var repository = Substitute.For<ITransactionRepository>();
        var id = Guid.NewGuid();
        var token = TestContext.Current.CancellationToken;
        repository.GetTrackedByIdAsync(id, token).Returns((Transaction?)null);
        var context = new TransactionContext(repository, new EntityCacheContext());

        Assert.False(await context.IsInBudgetAndCategoryAsync(id, Guid.NewGuid(), Guid.NewGuid(), token));
    }

    [Fact]
    public async Task BudgetContext_WhenBudgetIsMissing_DeniesPermissionsAndLockOperations()
    {
        var repository = Substitute.For<IBudgetRepository>();
        var user = new TestCurrentUser();
        var budgetId = Guid.NewGuid();
        var token = TestContext.Current.CancellationToken;
        repository.GetTrackedByIdAsync(budgetId, token).Returns((Budget?)null);
        var context = new BudgetContext(repository, new EntityCacheContext(), user);

        Assert.False(await context.IsOwnerAsync(budgetId, user.RequiredUserId, token));
        Assert.True(await context.IsNotOwnerAsync(budgetId, user.RequiredUserId, token));
        Assert.False(await context.HasCurrentUserPermissionAsync(budgetId, Permission.View, token));
        Assert.Equal(BudgetLockableStatus.NotAuthorized, await context.IsLockableAsync(budgetId, token));
        Assert.Equal(BudgetUnlockableStatus.NotAuthorized, await context.IsUnlockableAsync(budgetId, token));
    }

    [Fact]
    public async Task AccountContext_WhenAccountDoesNotExist_IsOpenedAndIsClosedReturnFalse()
    {
        var repository = Substitute.For<IAccountRepository>();
        var accountId = Guid.NewGuid();
        var cancellationToken = TestContext.Current.CancellationToken;

        repository
            .GetTrackedByIdAsync(accountId, cancellationToken)
            .Returns((Account?)null);

        var context = new AccountContext(repository, new EntityCacheContext());

        var isOpened = await context.IsOpenedAsync(accountId, cancellationToken);
        var isClosed = await context.IsClosedAsync(accountId, cancellationToken);

        Assert.False(isOpened);
        Assert.False(isClosed);
    }

    [Fact]
    public async Task BudgetCategoryContext_WhenCategoryExistsButIsNotAssociated_ReturnsFalse()
    {
        var category = BudgetCategory.Create("Category", null);
        var repository = Substitute.For<IBudgetCategoryRepository>();
        var cancellationToken = TestContext.Current.CancellationToken;

        repository
            .GetTrackedByIdAsync(category.Id, cancellationToken)
            .Returns(category);

        var context = new BudgetCategoryContext(repository, new EntityCacheContext());

        var result = await context.IsAssociatedToBudgetAsync(
            category.Id,
            Guid.NewGuid(),
            cancellationToken);

        Assert.False(result);
    }
        
    [Fact]
    public async Task TransactionContext_WhenBudgetDoesNotMatch_IsInBudgetReturnsFalseWhileCategoryMatches()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            TransactionType.Expense,
            10m,
            PaymentMethod.Cash,
            null,
            ownerId);

        var repository = Substitute.For<ITransactionRepository>();
        var cancellationToken = TestContext.Current.CancellationToken;

        repository
            .GetTrackedByIdAsync(transaction.Id, cancellationToken)
            .Returns(transaction);

        var context = new TransactionContext(repository, new EntityCacheContext());

        var otherBudgetId = Guid.NewGuid();
        var isInBudget = await context.IsInBudgetAsync(transaction.Id, otherBudgetId, cancellationToken);
        var matchesBoth = await context.IsInBudgetAndCategoryAsync(
            transaction.Id, otherBudgetId, category.Id, cancellationToken);

        var isInCategory = await context.IsInCategoryAsync(
            transaction.Id,
            category.Id,
            cancellationToken);

        Assert.False(isInBudget);
        Assert.True(isInCategory);
        Assert.False(matchesBoth);
        await repository.Received(1).GetTrackedByIdAsync(transaction.Id, cancellationToken);
    }

    [Fact]
    public async Task TransactionContext_WhenCategoryDoesNotMatch_IsInCategoryReturnsFalseWhileBudgetMatches()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            TransactionType.Expense,
            10m,
            PaymentMethod.Cash,
            null,
            ownerId);

        var repository = Substitute.For<ITransactionRepository>();
        var cancellationToken = TestContext.Current.CancellationToken;

        repository
            .GetTrackedByIdAsync(transaction.Id, cancellationToken)
            .Returns(transaction);

        var context = new TransactionContext(repository, new EntityCacheContext());

        var isInBudget = await context.IsInBudgetAsync(
            transaction.Id,
            budget.Id,
            cancellationToken);

        var isInCategory = await context.IsInCategoryAsync(
            transaction.Id,
            Guid.NewGuid(),
            cancellationToken);

        Assert.True(isInBudget);
        Assert.False(isInCategory);
    }
}
