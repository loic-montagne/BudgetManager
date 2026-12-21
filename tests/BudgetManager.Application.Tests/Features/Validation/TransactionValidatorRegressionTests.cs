using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Features.Transaction.Create;
using BudgetManager.Application.Features.Transaction.Delete;
using BudgetManager.Application.Features.Transaction.Update;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class TransactionValidatorRegressionTests
{
    [Fact]
    public async Task CreateTransactionValidator_WhenAccountDoesNotExist_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture();

        fixture.AccountContext
            .ExistsAsync(fixture.AccountId, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.AccountId)
            .WithErrorCode(ErrorCodes.TransactionAccountNotExists);

        await fixture.AccountContext
            .DidNotReceive()
            .IsOpenedAsync(fixture.AccountId, fixture.CancellationToken);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenAccountIsClosed_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture();

        fixture.AccountContext
            .IsOpenedAsync(fixture.AccountId, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.AccountId)
            .WithErrorCode(ErrorCodes.TransactionAccountIsClosed);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenCategoryDoesNotExist_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture();

        fixture.CategoryContext
            .ExistsAsync(fixture.CategoryId, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.CategoryId)
            .WithErrorCode(ErrorCodes.TransactionCategoryNotExists);

        await fixture.CategoryContext
            .DidNotReceive()
            .IsAssociatedToBudgetAsync(
                fixture.CategoryId,
                fixture.BudgetId,
                fixture.CancellationToken);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenCategoryIsNotAssociated_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture();

        fixture.CategoryContext
            .IsAssociatedToBudgetAsync(
                fixture.CategoryId,
                fixture.BudgetId,
                fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.CategoryId)
            .WithErrorCode(ErrorCodes.TransactionCategoryNotAssociatedWithBudget);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenNameAlreadyExists_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture();

        fixture.TransactionRepository
            .IsNameUniqueAsync(
                fixture.Command.Name,
                fixture.BudgetId,
                fixture.CategoryId,
                null,
                fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorCode(ErrorCodes.TransactionNameAlreadyUsed)
            .WithErrorMessage("Name is already used.");
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenTransferAccountEqualsSource_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture(
            PaymentMethod.BankTransfer,
            useSourceAsTransferAccount: true);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountEqualToAccount)
            .WithErrorMessage("TransferAccountId cannot be equal to AccountId.");
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenTransferAccountDoesNotExist_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture(PaymentMethod.BankTransfer);

        fixture.AccountContext
            .ExistsAsync(fixture.TransferAccountId!.Value, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountNotExists);

        await fixture.AccountContext
            .DidNotReceive()
            .IsOpenedAsync(
                fixture.TransferAccountId.Value,
                fixture.CancellationToken);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenTransferAccountIsClosed_ReturnsExpectedError()
    {
        var fixture = CreateCreateFixture(PaymentMethod.BankTransfer);

        fixture.AccountContext
            .IsOpenedAsync(fixture.TransferAccountId!.Value, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountIsClosed);
    }

    [Fact]
    public async Task CreateTransactionValidator_WhenInternalTransferHasNoDestinationOrBankTransferMethod_ReturnsExpectedErrors()
    {
        var fixture = CreateCreateFixture();
        var command = fixture.Command with { Type = TransactionType.Transfer };

        var result = await fixture.Validator.TestValidateAsync(command, cancellationToken: fixture.CancellationToken);

        result.ShouldHaveValidationErrorFor(x => x.Method)
            .WithErrorCode(ErrorCodes.TransactionMethodInvalid);
        result.ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountRequired);
    }

    [Fact]
    public async Task UpdateTransactionValidator_WhenNameAlreadyExists_ReturnsExpectedError()
    {
        var fixture = CreateUpdateFixture();

        fixture.TransactionRepository
            .IsNameUniqueAsync(
                fixture.Command.Name,
                fixture.BudgetId,
                fixture.Transaction.CategoryId,
                fixture.Transaction.Id,
                fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorCode(ErrorCodes.TransactionNameAlreadyUsed)
            .WithErrorMessage("Name is already used.");
    }

    [Fact]
    public async Task UpdateTransactionValidator_WhenTransferAccountDoesNotExist_ReturnsExpectedError()
    {
        var fixture = CreateUpdateFixture(PaymentMethod.BankTransfer);

        fixture.AccountContext
            .ExistsAsync(fixture.TransferAccountId!.Value, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountNotExists);
    }

    [Fact]
    public async Task UpdateTransactionValidator_WhenTransferAccountIsClosed_ReturnsExpectedError()
    {
        var fixture = CreateUpdateFixture(PaymentMethod.BankTransfer);

        fixture.AccountContext
            .IsOpenedAsync(fixture.TransferAccountId!.Value, fixture.CancellationToken)
            .Returns(false);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountIsClosed);
    }

    [Fact]
    public async Task UpdateTransactionValidator_WhenTransferAccountEqualsSource_ReturnsExpectedError()
    {
        var fixture = CreateUpdateFixture(
            PaymentMethod.BankTransfer,
            useSourceAsTransferAccount: true);

        var result = await fixture.Validator.TestValidateAsync(
            fixture.Command,
            cancellationToken: fixture.CancellationToken);

        result
            .ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountEqualToAccount)
            .WithErrorMessage("TransferAccountId cannot be equal to AccountId.");
    }

    [Fact]
    public async Task UpdateTransactionValidator_WhenInternalTransferHasNoDestinationOrBankTransferMethod_ReturnsExpectedErrors()
    {
        var fixture = CreateUpdateFixtureForInternalTransfer();
        var command = fixture.Command with { Method = PaymentMethod.Cash, TransferAccountId = null };

        var result = await fixture.Validator.TestValidateAsync(command, cancellationToken: fixture.CancellationToken);

        result.ShouldHaveValidationErrorFor(x => x.Method)
            .WithErrorCode(ErrorCodes.TransactionMethodInvalid);
        result.ShouldHaveValidationErrorFor(x => x.TransferAccountId)
            .WithErrorCode(ErrorCodes.TransactionTransferAccountRequired);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_MissingReferenceSkipsUniquenessAndAssociationChecks(bool missingBudget)
    {
        var fixture = CreateCreateFixture();
        var command = missingBudget
            ? fixture.Command with { BudgetId = Guid.Empty }
            : fixture.Command with { CategoryId = Guid.Empty };

        var result = await fixture.Validator.ValidateAsync(command, fixture.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal(missingBudget ? ErrorCodes.BudgetIdRequired : ErrorCodes.TransactionCategoryRequired, error.ErrorCode);
        await fixture.TransactionRepository.DidNotReceiveWithAnyArgs()
            .IsNameUniqueAsync(default!, default, default, null, fixture.CancellationToken);
        await fixture.CategoryContext.DidNotReceiveWithAnyArgs()
            .IsAssociatedToBudgetAsync(default, default, fixture.CancellationToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAndDelete_MissingEntitySkipsMembershipValidation(bool missingBudget)
    {
        var fixture = CreateUpdateFixture();
        var token = fixture.CancellationToken;
        var command = missingBudget
            ? fixture.Command with { BudgetId = Guid.Empty }
            : fixture.Command with { TransactionId = Guid.Empty };
        var delete = new DeleteTransactionCommandValidator(fixture.BudgetContext, fixture.TransactionContext);

        var updateResult = await fixture.Validator.ValidateAsync(command, token);
        var deleteResult = await delete.ValidateAsync(new DeleteTransactionCommand(command.BudgetId, command.TransactionId), token);

        var expected = missingBudget ? ErrorCodes.BudgetIdRequired : ErrorCodes.TransactionIdRequired;
        Assert.Contains(updateResult.Errors, e => e.ErrorCode == expected);
        Assert.DoesNotContain(updateResult.Errors, e => e.ErrorCode == ErrorCodes.TransactionNotExistsInBudget);
        Assert.Equal(expected, Assert.Single(deleteResult.Errors).ErrorCode);
        if (!missingBudget)
            Assert.DoesNotContain(updateResult.Errors, e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task UpdateAndDelete_RejectTransactionFromAnotherBudget()
    {
        var fixture = CreateUpdateFixture();
        var token = fixture.CancellationToken;
        var other = Budget.Create("Other", Guid.NewGuid());
        fixture.BudgetContext.GetAsync(other.Id, token).Returns(other);
        fixture.BudgetContext.ExistsAsync(other.Id, token).Returns(true);
        var delete = new DeleteTransactionCommandValidator(fixture.BudgetContext, fixture.TransactionContext);
        var command = fixture.Command with { BudgetId = other.Id };

        var updateResult = await fixture.Validator.ValidateAsync(command, token);
        var deleteResult = await delete.ValidateAsync(new DeleteTransactionCommand(other.Id, command.TransactionId), token);

        foreach (var result in new[] { updateResult, deleteResult })
        {
            Assert.Contains(result.Errors, e => e.PropertyName == "TransactionId"
                && e.ErrorCode == ErrorCodes.TransactionNotExistsInBudget && e.ErrorMessage.Contains("in budget"));
        }
    }

    private static CreateFixture CreateCreateFixture(
        PaymentMethod method = PaymentMethod.Cash,
        bool useSourceAsTransferAccount = false)
    {
        var budgetContext = Substitute.For<IBudgetContext>();
        var categoryContext = Substitute.For<IBudgetCategoryContext>();
        var accountContext = Substitute.For<IAccountContext>();
        var transactionRepository = Substitute.For<ITransactionRepository>();

        var cancellationToken = TestContext.Current.CancellationToken;
        var budgetId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        Guid? transferAccountId = method == PaymentMethod.BankTransfer
            ? useSourceAsTransferAccount ? accountId : Guid.NewGuid()
            : null;

        budgetContext
            .ExistsAsync(budgetId, cancellationToken)
            .Returns(true);

        budgetContext
            .IsEditableAsync(budgetId, cancellationToken)
            .Returns(BudgetEditableStatus.Editable);

        categoryContext
            .ExistsAsync(categoryId, cancellationToken)
            .Returns(true);

        categoryContext
            .IsAssociatedToBudgetAsync(categoryId, budgetId, cancellationToken)
            .Returns(true);

        accountContext
            .ExistsAsync(accountId, cancellationToken)
            .Returns(true);

        accountContext
            .IsOpenedAsync(accountId, cancellationToken)
            .Returns(true);

        if (transferAccountId.HasValue &&
            transferAccountId.Value != accountId)
        {
            accountContext
                .ExistsAsync(transferAccountId.Value, cancellationToken)
                .Returns(true);

            accountContext
                .IsOpenedAsync(transferAccountId.Value, cancellationToken)
                .Returns(true);
        }

        transactionRepository
            .IsNameUniqueAsync(
                Arg.Any<string>(),
                budgetId,
                categoryId,
                null,
                cancellationToken)
            .Returns(true);

        var validator = new CreateTransactionCommandValidator(
            budgetContext,
            categoryContext,
            accountContext,
            transactionRepository);

        var command = new CreateTransactionCommand(
            budgetId,
            categoryId,
            accountId,
            "Operation",
            TransactionType.Expense,
            10m,
            method,
            transferAccountId);

        return new CreateFixture(
            validator,
            budgetContext,
            categoryContext,
            accountContext,
            transactionRepository,
            command,
            budgetId,
            categoryId,
            accountId,
            transferAccountId,
            cancellationToken);
    }

    private static UpdateFixture CreateUpdateFixture(
        PaymentMethod method = PaymentMethod.Cash,
        bool useSourceAsTransferAccount = false)
    {
        var budgetContext = Substitute.For<IBudgetContext>();
        var accountContext = Substitute.For<IAccountContext>();
        var transactionContext = Substitute.For<ITransactionContext>();
        var transactionRepository = Substitute.For<ITransactionRepository>();

        var cancellationToken = TestContext.Current.CancellationToken;
        var ownerId = Guid.NewGuid();
        var category = BudgetCategory.Create(
            "Category",
            "Description");
        var sourceAccountId = Guid.NewGuid();
        var budget = Budget.Create(
            "Budget",
            ownerId);

        budget.AssociateCategory(
            category.Id,
            ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            sourceAccountId,
            "Operation",
            TransactionType.Expense,
            10m,
            PaymentMethod.Cash,
            null,
            ownerId);

        Guid? transferAccountId = method == PaymentMethod.BankTransfer
            ? useSourceAsTransferAccount ? sourceAccountId : Guid.NewGuid()
            : null;

        budgetContext
            .ExistsAsync(budget.Id, cancellationToken)
            .Returns(true);

        budgetContext
            .IsEditableAsync(budget.Id, cancellationToken)
            .Returns(BudgetEditableStatus.Editable);

        budgetContext
            .GetAsync(budget.Id, cancellationToken)
            .Returns(budget);

        transactionContext
            .ExistsAsync(transaction.Id, cancellationToken)
            .Returns(true);

        transactionContext
            .GetAsync(transaction.Id, cancellationToken)
            .Returns(transaction);

        if (transferAccountId.HasValue)
        {
            accountContext
                .ExistsAsync(transferAccountId.Value, cancellationToken)
                .Returns(true);

            accountContext
                .IsOpenedAsync(transferAccountId.Value, cancellationToken)
                .Returns(true);
        }

        transactionRepository
            .IsNameUniqueAsync(
                Arg.Any<string>(),
                budget.Id,
                category.Id,
                transaction.Id,
                cancellationToken)
            .Returns(true);

        var validator = new UpdateTransactionCommandValidator(
            budgetContext,
            accountContext,
            transactionContext,
            transactionRepository);

        var command = new UpdateTransactionCommand(
            budget.Id,
            transaction.Id,
            "Updated operation",
            20m,
            method,
            transferAccountId);

        return new UpdateFixture(
            validator,
            budgetContext,
            accountContext,
            transactionContext,
            transactionRepository,
            command,
            budget.Id,
            transaction,
            transferAccountId,
            cancellationToken);
    }

    private static UpdateFixture CreateUpdateFixtureForInternalTransfer()
    {
        var fixture = CreateUpdateFixture(PaymentMethod.BankTransfer);
        var owner = Guid.NewGuid();
        var category = BudgetCategory.Create("Internal transfer category", "Description");
        var budget = Budget.Create("Internal transfer budget", owner);
        budget.AssociateCategory(category.Id, owner);
        var sourceAccountId = Guid.NewGuid();
        var destinationAccountId = Guid.NewGuid();
        var transfer = budget.AddTransaction(category.Id, sourceAccountId, "Internal transfer",
            TransactionType.Transfer, 10m, PaymentMethod.BankTransfer, destinationAccountId, owner);

        fixture.BudgetContext.GetAsync(budget.Id, fixture.CancellationToken).Returns(budget);
        fixture.BudgetContext.ExistsAsync(budget.Id, fixture.CancellationToken).Returns(true);
        fixture.BudgetContext.IsEditableAsync(budget.Id, fixture.CancellationToken).Returns(BudgetEditableStatus.Editable);
        fixture.TransactionContext.ExistsAsync(transfer.Id, fixture.CancellationToken).Returns(true);
        fixture.TransactionContext.GetAsync(transfer.Id, fixture.CancellationToken).Returns(transfer);
        fixture.AccountContext.ExistsAsync(destinationAccountId, fixture.CancellationToken).Returns(true);
        fixture.AccountContext.IsOpenedAsync(destinationAccountId, fixture.CancellationToken).Returns(true);
        fixture.TransactionRepository.IsNameUniqueAsync(Arg.Any<string>(), budget.Id, category.Id, transfer.Id,
            fixture.CancellationToken).Returns(true);

        return fixture with
        {
            Command = new UpdateTransactionCommand(budget.Id, transfer.Id, "Updated transfer", 20m,
                PaymentMethod.BankTransfer, destinationAccountId),
            BudgetId = budget.Id,
            Transaction = transfer,
            TransferAccountId = destinationAccountId
        };
    }

    private sealed record CreateFixture(
        CreateTransactionCommandValidator Validator,
        IBudgetContext BudgetContext,
        IBudgetCategoryContext CategoryContext,
        IAccountContext AccountContext,
        ITransactionRepository TransactionRepository,
        CreateTransactionCommand Command,
        Guid BudgetId,
        Guid CategoryId,
        Guid AccountId,
        Guid? TransferAccountId,
        CancellationToken CancellationToken);

    private sealed record UpdateFixture(
        UpdateTransactionCommandValidator Validator,
        IBudgetContext BudgetContext,
        IAccountContext AccountContext,
        ITransactionContext TransactionContext,
        ITransactionRepository TransactionRepository,
        UpdateTransactionCommand Command,
        Guid BudgetId,
        Transaction Transaction,
        Guid? TransferAccountId,
        CancellationToken CancellationToken);
}
