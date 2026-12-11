using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Contexts;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Exceptions;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class RequiredEntityTests
{
    [Fact]
    public async Task Account_MissingLookupDoesNotPreventLaterLoadAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var entity = Account.Create("Checking", Guid.NewGuid(), Iban.Create("FR7630006000011234567890189"));
        var repository = Substitute.For<IAccountRepository>();
        var context = new AccountContext(repository, new EntityCacheContext());

        Assert.False(await context.ExistsAsync(entity.Id, token));
        var error = await Assert.ThrowsAsync<NotFoundException<Account>>(() => context.GetRequiredAsync(entity.Id, token));
        Assert.Contains(nameof(Account), error.Message);
        Assert.Contains(entity.Id.ToString(), error.Message);

        repository.GetTrackedByIdAsync(entity.Id, token).Returns(entity);
        repository.ClearReceivedCalls();

        Assert.True(await context.ExistsAsync(entity.Id, token));
        Assert.Same(entity, await context.GetRequiredAsync(entity.Id, token));
        await repository.Received(1).GetTrackedByIdAsync(entity.Id, token);
    }

    [Fact]
    public async Task Bank_MissingLookupDoesNotPreventLaterLoadAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var entity = Bank.Create("Bank", Bic.Create("BNPAFRPP"));
        var repository = Substitute.For<IBankRepository>();
        var context = new BankContext(repository, new EntityCacheContext());

        Assert.False(await context.ExistsAsync(entity.Id, token));
        var error = await Assert.ThrowsAsync<NotFoundException<Bank>>(() => context.GetRequiredAsync(entity.Id, token));
        Assert.Contains(nameof(Bank), error.Message);
        Assert.Contains(entity.Id.ToString(), error.Message);

        repository.GetTrackedByIdAsync(entity.Id, token).Returns(entity);
        repository.ClearReceivedCalls();

        Assert.True(await context.ExistsAsync(entity.Id, token));
        Assert.Same(entity, await context.GetRequiredAsync(entity.Id, token));
        await repository.Received(1).GetTrackedByIdAsync(entity.Id, token);
    }

    [Fact]
    public async Task Budget_MissingLookupDoesNotPreventLaterLoadAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var entity = Budget.Create("Home", Guid.NewGuid());
        var repository = Substitute.For<IBudgetRepository>();
        var context = new BudgetContext(repository, new EntityCacheContext(), new TestCurrentUser());

        Assert.False(await context.ExistsAsync(entity.Id, token));
        var error = await Assert.ThrowsAsync<NotFoundException<Budget>>(() => context.GetRequiredAsync(entity.Id, token));
        Assert.Contains(nameof(Budget), error.Message);
        Assert.Contains(entity.Id.ToString(), error.Message);

        repository.GetTrackedByIdAsync(entity.Id, token).Returns(entity);
        repository.ClearReceivedCalls();

        Assert.True(await context.ExistsAsync(entity.Id, token));
        Assert.Same(entity, await context.GetRequiredAsync(entity.Id, token));
        await repository.Received(1).GetTrackedByIdAsync(entity.Id, token);
    }

    [Fact]
    public async Task BudgetCategory_MissingLookupDoesNotPreventLaterLoadAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var entity = BudgetCategory.Create("Food", null);
        var repository = Substitute.For<IBudgetCategoryRepository>();
        var context = new BudgetCategoryContext(repository, new EntityCacheContext());

        Assert.False(await context.ExistsAsync(entity.Id, token));
        var error = await Assert.ThrowsAsync<NotFoundException<BudgetCategory>>(() => context.GetRequiredAsync(entity.Id, token));
        Assert.Contains(nameof(BudgetCategory), error.Message);
        Assert.Contains(entity.Id.ToString(), error.Message);

        repository.GetTrackedByIdAsync(entity.Id, token).Returns(entity);
        repository.ClearReceivedCalls();

        Assert.True(await context.ExistsAsync(entity.Id, token));
        Assert.Same(entity, await context.GetRequiredAsync(entity.Id, token));
        await repository.Received(1).GetTrackedByIdAsync(entity.Id, token);
    }

    [Fact]
    public async Task Transaction_MissingLookupDoesNotPreventLaterLoadAndReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var entity = CreateTransaction();
        var repository = Substitute.For<ITransactionRepository>();
        var context = new TransactionContext(repository, new EntityCacheContext());

        Assert.False(await context.ExistsAsync(entity.Id, token));
        var error = await Assert.ThrowsAsync<NotFoundException<Transaction>>(() => context.GetRequiredAsync(entity.Id, token));
        Assert.Contains(nameof(Transaction), error.Message);
        Assert.Contains(entity.Id.ToString(), error.Message);

        repository.GetTrackedByIdAsync(entity.Id, token).Returns(entity);
        repository.ClearReceivedCalls();

        Assert.True(await context.ExistsAsync(entity.Id, token));
        Assert.Same(entity, await context.GetRequiredAsync(entity.Id, token));
        await repository.Received(1).GetTrackedByIdAsync(entity.Id, token);
    }

    [Fact]
    public async Task Budget_ReadOnlyMemberCannotEditAnUnlockedBudget()
    {
        var owner = Guid.NewGuid();
        var member = new TestCurrentUser();
        var budget = Budget.Create("Home", owner);
        budget.SetPermissions(member.RequiredUserId, Permission.View, owner);
        var token = TestContext.Current.CancellationToken;
        var repository = Substitute.For<IBudgetRepository>();
        repository.GetTrackedByIdAsync(budget.Id, token).Returns(budget);
        var context = new BudgetContext(repository, new EntityCacheContext(), member);

        Assert.Equal(BudgetEditableStatus.NotAuthorized, await context.IsEditableAsync(budget.Id, token));
    }

    [Fact]
    public async Task Budget_ReportsLockedEvenForOwner()
    {
        var user = new TestCurrentUser();
        var budget = Budget.Create("Home", user.RequiredUserId);
        budget.Lock(user.RequiredUserId);
        var token = TestContext.Current.CancellationToken;
        var repository = Substitute.For<IBudgetRepository>();
        repository.GetTrackedByIdAsync(budget.Id, token).Returns(budget);
        var context = new BudgetContext(repository, new EntityCacheContext(), user);

        Assert.Equal(BudgetEditableStatus.Locked, await context.IsEditableAsync(budget.Id, token));
    }

    private static Transaction CreateTransaction()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Home", owner);
        var category = Guid.NewGuid();
        budget.AssociateCategory(category, owner);
        return budget.AddTransaction(category, Guid.NewGuid(), "Lunch", TransactionType.Expense,
            10m, PaymentMethod.Cash, null, owner);
    }
}
