using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.GetById;
using BudgetManager.Application.Features.Budget.ReorderCategories;
using BudgetManager.Application.Features.Budget.TransferOwnership;
using BudgetManager.Application.Features.Budget.UpdateAccesses;
using BudgetManager.Application.Features.Transaction.Reorder;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class MutationCoverageRegressionTests
{
    [Fact]
    public void SupportedPictureFormats_ContainsOnlyDocumentedTypesAndCaseInsensitiveExtensions()
    {
        var formats = SupportedPictureFormats.All.ToDictionary(format => format.ContentType);

        Assert.Equal(3, formats.Count);
        Assert.True(formats[SupportedPictureFormats.JpgContentType].FileExtensions.SetEquals(["jpg", "jpeg"]));
        Assert.True(formats[SupportedPictureFormats.PngContentType].FileExtensions.SetEquals(["png"]));
        Assert.True(formats[SupportedPictureFormats.WebpContentType].FileExtensions.SetEquals(["webp"]));
        Assert.Contains("JPG", formats[SupportedPictureFormats.JpgContentType].FileExtensions);
        Assert.DoesNotContain("gif", formats[SupportedPictureFormats.JpgContentType].FileExtensions);
    }

    [Fact]
    public void SupportedPreferences_ExposeExpectedKeysAndValues()
    {
        Assert.Equal(SupportedCultures.French, SupportedCultures.Default);
        Assert.Equal(new Dictionary<string, string>
        {
            [nameof(SupportedCultures.French)] = SupportedCultures.French,
            [nameof(SupportedCultures.English)] = SupportedCultures.English
        }, SupportedCultures.AllWithKeys);
        Assert.Equal(new Dictionary<string, string>
        {
            [nameof(SupportedThemes.System)] = SupportedThemes.System,
            [nameof(SupportedThemes.Light)] = SupportedThemes.Light,
            [nameof(SupportedThemes.Dark)] = SupportedThemes.Dark
        }, SupportedThemes.AllWithKeys);
    }

    [Fact]
    public void TransactionDto_MapsExternalIncomingTransferToDestinationAccountOnly()
    {
        var account = new AccountDto(Guid.NewGuid(), "Checking", false, "FR761234", new BankDto(Guid.NewGuid(), "Bank", "BANKFRPP"));
        var category = new BudgetCategoryDto(Guid.NewGuid(), "Income", null, 0, 0, 0, 0);
        var transaction = new TransactionDto(
            Guid.NewGuid(), "Salary", category, TransactionType.Income, 100, 100,
            PaymentMethod.BankTransfer, account, null);

        Assert.Null(transaction.OriginAccount);
        Assert.Same(account, transaction.DestinationAccount);
    }

    [Fact]
    public async Task ReorderCategoriesHandler_WhenExpectedOrderIsStale_ThrowsAndDoesNotPersist()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);
        var budgetContext = Substitute.For<IBudgetContext>();
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetContext.GetRequiredAsync(budget.Id, Arg.Any<CancellationToken>()).Returns(budget);
        var handler = new ReorderCategoriesCommandHandler(budgetRepository, budgetContext, new TestCurrentUser(true, ownerId));
        var command = new ReorderCategoriesCommand(budget.Id, [secondCategoryId, firstCategoryId])
        {
            ExpectedCategoriesIds = [secondCategoryId, firstCategoryId]
        };

        await Assert.ThrowsAsync<ConcurrencyException>(() => handler.Handle(command, TestContext.Current.CancellationToken));

        await budgetRepository.DidNotReceive().UpdateAsync(Arg.Any<Budget>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransferOwnershipHandler_WhenRowVersionIsStale_ThrowsAndDoesNotTransfer()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var budgetContext = Substitute.For<IBudgetContext>();
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetContext.GetRequiredAsync(budget.Id, Arg.Any<CancellationToken>()).Returns(budget);
        var handler = new TransferBudgetOwnershipCommandHandler(budgetRepository, budgetContext, new TestCurrentUser(true, ownerId));
        var command = new TransferBudgetOwnershipCommand(budget.Id, Guid.NewGuid()) { RowVersion = [1] };

        await Assert.ThrowsAsync<ConcurrencyException>(() => handler.Handle(command, TestContext.Current.CancellationToken));

        await budgetRepository.DidNotReceive().TransferOwnershipAsync(Arg.Any<Budget>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateBudgetAccessesHandler_WhenRowVersionIsStale_ThrowsAndDoesNotUpdate()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var budgetContext = Substitute.For<IBudgetContext>();
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetContext.GetRequiredAsync(budget.Id, Arg.Any<CancellationToken>()).Returns(budget);
        var handler = new UpdateBudgetAccessesCommandHandler(budgetRepository, budgetContext, new TestCurrentUser(true, ownerId));
        var command = new UpdateBudgetAccessesCommand(budget.Id, []) { RowVersion = [1] };

        await Assert.ThrowsAsync<ConcurrencyException>(() => handler.Handle(command, TestContext.Current.CancellationToken));

        await budgetRepository.DidNotReceive().UpdateAsync(Arg.Any<Budget>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReorderTransactionsHandler_WhenExpectedOrderMatches_ReordersAndPersistsBudget()
    {
        var (budget, ownerId, categoryId, transactions) = CreateBudgetWithTwoTransactions();
        var budgetContext = Substitute.For<IBudgetContext>();
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetContext.GetRequiredAsync(budget.Id, Arg.Any<CancellationToken>()).Returns(budget);
        var handler = new ReorderTransactionsCommandHandler(budgetRepository, budgetContext, new TestCurrentUser(true, ownerId));
        var command = new ReorderTransactionsCommand(
            budget.Id,
            categoryId,
            [transactions[1].Id, transactions[0].Id],
            [transactions[0].Id, transactions[1].Id]);

        await handler.Handle(command, TestContext.Current.CancellationToken);

        Assert.Equal(0, transactions[1].Order);
        Assert.Equal(1, transactions[0].Order);
        await budgetRepository.Received(1).UpdateAsync(budget, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ReorderTransactionsHandler_WhenExpectedOrderIsStale_ThrowsAndDoesNotPersist()
    {
        var (budget, ownerId, categoryId, transactions) = CreateBudgetWithTwoTransactions();
        var budgetContext = Substitute.For<IBudgetContext>();
        var budgetRepository = Substitute.For<IBudgetRepository>();
        budgetContext.GetRequiredAsync(budget.Id, Arg.Any<CancellationToken>()).Returns(budget);
        var handler = new ReorderTransactionsCommandHandler(budgetRepository, budgetContext, new TestCurrentUser(true, ownerId));
        var command = new ReorderTransactionsCommand(
            budget.Id,
            categoryId,
            [transactions[1].Id, transactions[0].Id],
            [transactions[1].Id, transactions[0].Id]);

        await Assert.ThrowsAsync<ConcurrencyException>(() => handler.Handle(command, TestContext.Current.CancellationToken));

        await budgetRepository.DidNotReceive().UpdateAsync(Arg.Any<Budget>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReorderTransactionsValidator_WhenIdsExactlyMatchCategoryTransactions_Succeeds()
    {
        var (budget, _, categoryId, transactions) = CreateBudgetWithTwoTransactions();
        var budgetContext = Substitute.For<IBudgetContext>();
        var token = TestContext.Current.CancellationToken;
        budgetContext.ExistsAsync(budget.Id, token).Returns(true);
        budgetContext.IsEditableAsync(budget.Id, token).Returns(BudgetEditableStatus.Editable);
        budgetContext.GetRequiredAsync(budget.Id, token).Returns(budget);
        var validator = new ReorderTransactionsCommandValidator(budgetContext);
        var command = new ReorderTransactionsCommand(
            budget.Id,
            categoryId,
            [transactions[1].Id, transactions[0].Id],
            [transactions[0].Id, transactions[1].Id]);

        var result = await validator.ValidateAsync(command, token);

        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ReorderTransactionsValidator_WhenIdsDoNotExactlyMatchCategoryTransactions_ReturnsOrderError()
    {
        var (budget, _, categoryId, transactions) = CreateBudgetWithTwoTransactions();
        var budgetContext = Substitute.For<IBudgetContext>();
        var token = TestContext.Current.CancellationToken;
        budgetContext.ExistsAsync(budget.Id, token).Returns(true);
        budgetContext.IsEditableAsync(budget.Id, token).Returns(BudgetEditableStatus.Editable);
        budgetContext.GetRequiredAsync(budget.Id, token).Returns(budget);
        var validator = new ReorderTransactionsCommandValidator(budgetContext);
        var command = new ReorderTransactionsCommand(
            budget.Id,
            categoryId,
            [transactions[0].Id, Guid.NewGuid()],
            [transactions[0].Id, transactions[1].Id]);

        var result = await validator.ValidateAsync(command, token);

        Assert.Contains(result.Errors, error => error.ErrorCode == ErrorCodes.TransactionOrderInvalid);
    }

    private static (Budget Budget, Guid OwnerId, Guid CategoryId, Transaction[] Transactions) CreateBudgetWithTwoTransactions()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);
        budget.AssociateCategory(category.Id, ownerId);
        var first = budget.AddTransaction(category.Id, Guid.NewGuid(), "First", TransactionType.Expense, new UDecimal(10m), PaymentMethod.Cash, null, ownerId);
        var second = budget.AddTransaction(category.Id, Guid.NewGuid(), "Second", TransactionType.Expense, new UDecimal(20m), PaymentMethod.Cash, null, ownerId);
        return (budget, ownerId, category.Id, [first, second]);
    }
}
