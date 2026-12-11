using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Features.Budget.AssociateCategories;
using BudgetManager.Application.Features.Budget.AssociateCategory;
using BudgetManager.Application.Features.Budget.DissociateCategory;
using BudgetManager.Application.Features.Budget.ReorderCategories;
using BudgetManager.Application.Features.Budget.Update;
using BudgetManager.Application.Features.Transaction.Create;
using BudgetManager.Application.Features.Transaction.Delete;
using BudgetManager.Application.Features.Transaction.Update;
using BudgetManager.Domain.Enums;
using FluentValidation;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class BudgetEditabilityTests
{
    private readonly IBudgetContext budgets = Substitute.For<IBudgetContext>();
    private readonly IBudgetCategoryContext categories = Substitute.For<IBudgetCategoryContext>();
    private readonly IAccountContext accounts = Substitute.For<IAccountContext>();
    private readonly ITransactionContext transactions = Substitute.For<ITransactionContext>();
    private readonly ITransactionRepository repository = Substitute.For<ITransactionRepository>();
    private readonly Guid budgetId = Guid.NewGuid();
    private readonly Guid categoryId = Guid.NewGuid();

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task UpdateBudget_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new UpdateBudgetCommandValidator(Substitute.For<IBudgetRepository>(), budgets);
        var command = new UpdateBudgetCommand(budgetId, "Home");

        return AssertEditabilityAsync(validator, command, nameof(command.Id), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task AssociateCategory_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new AssociateCategoryCommandValidator(budgets, categories);
        var command = new AssociateCategoryCommand(budgetId, categoryId);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task AssociateCategories_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new AssociateCategoriesCommandValidator(budgets, categories);
        var command = new AssociateCategoriesCommand(budgetId, [categoryId]);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task DissociateCategory_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new DissociateCategoryCommandValidator(budgets, categories, Substitute.For<IBudgetCategoryRepository>());
        var command = new DissociateCategoryCommand(budgetId, categoryId);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task ReorderCategories_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new ReorderCategoriesCommandValidator(budgets, categories);
        var command = new ReorderCategoriesCommand(budgetId, [categoryId]);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task CreateTransaction_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new CreateTransactionCommandValidator(budgets, categories, accounts, repository);
        var command = new CreateTransactionCommand(budgetId, categoryId, Guid.NewGuid(), "Rent",
            TransactionType.Expense, 10m, PaymentMethod.Cash, null);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task UpdateTransaction_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new UpdateTransactionCommandValidator(budgets, accounts, transactions, repository);
        var command = new UpdateTransactionCommand(budgetId, Guid.NewGuid(), "Rent", 10m, PaymentMethod.Cash, null);

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    [Theory]
    [InlineData(BudgetEditableStatus.Locked, ErrorCodes.BudgetIsLocked)]
    [InlineData(BudgetEditableStatus.NotAuthorized, ErrorCodes.BudgetPermissionInvalid)]
    [InlineData(BudgetEditableStatus.Editable, null)]
    public Task DeleteTransaction_ValidatesBudgetEditability(BudgetEditableStatus status, string? expectedCode)
    {
        var validator = new DeleteTransactionCommandValidator(budgets, transactions);
        var command = new DeleteTransactionCommand(budgetId, Guid.NewGuid());

        return AssertEditabilityAsync(validator, command, nameof(command.BudgetId), status, expectedCode);
    }

    private async Task AssertEditabilityAsync<T>(IValidator<T> validator, T command, string property,
        BudgetEditableStatus status, string? expectedCode)
    {
        var token = TestContext.Current.CancellationToken;
        budgets.ExistsAsync(budgetId, token).Returns(true);
        budgets.IsEditableAsync(budgetId, token).Returns(status);

        var result = await validator.ValidateAsync(command, options => options.IncludeProperties(property), token);

        if (expectedCode is null)
        {
            Assert.Empty(result.Errors);
            return;
        }

        var error = Assert.Single(result.Errors);
        Assert.Equal(property, error.PropertyName);
        Assert.Equal(expectedCode, error.ErrorCode);
        Assert.NotEmpty(error.ErrorMessage);
    }
}
