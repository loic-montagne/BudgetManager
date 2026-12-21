using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Exceptions;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class TransactionTests
{
    [Fact]
    public void AddTransaction_RejectsBlankNameWithoutRecordingExpense()
    {
        var (budget, owner, category) = CreateEditableBudget();

        Assert.Throws<ArgumentException>("name", () => budget.AddTransaction(category.Id,
            Guid.NewGuid(), "  ", TransactionType.Expense, 10m, PaymentMethod.Cash, null, owner));

        Assert.Empty(budget.Transactions);
        Assert.Equal(0m, budget.Balance);
    }

    [Fact]
    public void RenameTransaction_RejectsBlankNameAndPreservesOriginal()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var transaction = budget.AddTransaction(category.Id, Guid.NewGuid(), "Rent",
            TransactionType.Expense, 10m, PaymentMethod.Cash, null, owner);

        Assert.Throws<ArgumentException>("name", () => budget.RenameTransaction(transaction.Id, "  ", owner));

        Assert.Equal("Rent", transaction.Name);
    }

    [Fact]
    public void ChangeTransactionAmount_RejectsZeroAndPreservesBalance()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var transaction = budget.AddTransaction(category.Id, Guid.NewGuid(), "Rent",
            TransactionType.Expense, 10m, PaymentMethod.Cash, null, owner);

        var error = Assert.Throws<ArgumentException>("amount", () =>
            budget.ChangeTransactionAmount(transaction.Id, 0m, owner));

        Assert.Contains("greater than 0", error.Message);
        Assert.Equal(-10m, budget.Balance);
    }

    [Fact]
    public void RemoveTransaction_RemovesOnlyRequestedEntryAndRecalculatesTotals()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var account = Guid.NewGuid();
        var income = budget.AddTransaction(category.Id, account, "Salary", TransactionType.Income,
            500m, PaymentMethod.Cash, null, owner);
        var expense = budget.AddTransaction(category.Id, account, "Rent", TransactionType.Expense,
            250m, PaymentMethod.Cash, null, owner);

        budget.RemoveTransaction(expense.Id, owner);

        Assert.Same(income, Assert.Single(budget.Transactions));
        Assert.Equal(0m, budget.Expenses);
        Assert.Equal(500m, budget.Incomes);
        Assert.Equal(500m, budget.Balance);
        Assert.Throws<BudgetTransactionNotAssociatedException>(() => budget.RemoveTransaction(expense.Id, owner));
    }

    [Fact]
    public void LockedBudget_RejectsTransactionWritesAndPreservesBalance()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var account = Guid.NewGuid();
        var rent = budget.AddTransaction(category.Id, account, "Rent", TransactionType.Expense,
            250m, PaymentMethod.Cash, null, owner);
        budget.Lock(owner);

        Assert.Throws<BudgetLockedException>(() => budget.AddTransaction(category.Id, account, "Bonus",
            TransactionType.Income, 50m, PaymentMethod.Cash, null, owner));
        Assert.Throws<BudgetLockedException>(() => budget.RenameTransaction(rent.Id, "Other", owner));
        Assert.Throws<BudgetLockedException>(() => budget.ChangeTransactionAmount(rent.Id, 10m, owner));
        Assert.Throws<BudgetLockedException>(() => budget.ChangeTransactionMethod(rent.Id, PaymentMethod.CreditCard, null, owner));
        Assert.Throws<BudgetLockedException>(() => budget.RemoveTransaction(rent.Id, owner));

        Assert.Same(rent, Assert.Single(budget.Transactions));
        Assert.Equal("Rent", rent.Name);
        Assert.Equal(PaymentMethod.Cash, rent.Method);
        Assert.Equal(-250m, budget.Balance);
    }

    [Fact]
    public void AddTransaction_WhenRequiredValuesAreMissing_DoesNotChangeTotals()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var account = Guid.NewGuid();

        void Add(Guid categoryId, Guid accountId, decimal amount, Guid actor) =>
            budget.AddTransaction(categoryId, accountId, "Rent", TransactionType.Expense,
                amount, PaymentMethod.Cash, null, actor);

        GuardAssert.Empty("categoryId", () => Add(Guid.Empty, account, 10m, owner));
        Assert.Throws<ArgumentException>(() => Add(category.Id, Guid.Empty, 10m, owner));
        var error = Assert.Throws<ArgumentException>("amount", () => Add(category.Id, account, 0m, owner));
        Assert.Contains("greater than 0", error.Message);
        GuardAssert.Empty("currentUserId", () => Add(category.Id, account, 10m, Guid.Empty));

        Assert.Empty(budget.Transactions);
        Assert.Equal(0m, budget.Balance);
    }

    [Fact]
    public void ChangeTransaction_WhenActorOrTransactionIdIsMissing_LeavesOriginalTransactionIntact()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var transaction = budget.AddTransaction(category.Id, Guid.NewGuid(), "Rent",
            TransactionType.Expense, 250m, PaymentMethod.Cash, null, owner);

        GuardAssert.Empty("currentUserId", () => budget.RenameTransaction(transaction.Id, "Other", Guid.Empty));
        GuardAssert.Empty("currentUserId", () => budget.ChangeTransactionAmount(transaction.Id, 10m, Guid.Empty));
        GuardAssert.Empty("currentUserId", () =>
            budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.CreditCard, null, Guid.Empty));
        GuardAssert.Empty("currentUserId", () => budget.RemoveTransaction(transaction.Id, Guid.Empty));
        GuardAssert.Empty("transactionId", () => budget.RemoveTransaction(Guid.Empty, owner));

        Assert.Same(transaction, Assert.Single(budget.Transactions));
        Assert.Equal("Rent", transaction.Name);
        Assert.Equal(PaymentMethod.Cash, transaction.Method);
        Assert.Equal(-250m, budget.Balance);
    }

    [Fact]
    public void ChangeTransactionMethod_WhenTransferDestinationIsInvalid_KeepsPreviousDestination()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var source = Guid.NewGuid();
        var destination = Guid.NewGuid();
        var transaction = budget.AddTransaction(category.Id, source, "Savings", TransactionType.Expense,
            120m, PaymentMethod.BankTransfer, destination, owner);

        GuardAssert.Empty("transferAccountId", () =>
            budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.BankTransfer, Guid.Empty, owner));
        Assert.Throws<CannotTransferToSameAccountException>(() =>
            budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.BankTransfer, source, owner));

        Assert.Equal(destination, transaction.TransferAccountId);
        Assert.Equal(-120m, budget.Balance);
    }

    [Fact]
    public void InternalTransfer_RequiresDistinctInternalAccountsAndBankTransferMethod()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var source = Guid.NewGuid();
        var destination = Guid.NewGuid();

        Assert.Throws<ArgumentException>("transferAccountId", () => budget.AddTransaction(category.Id, source,
            "Savings", TransactionType.Transfer, 120m, PaymentMethod.BankTransfer, null, owner));
        Assert.Throws<CannotTransferToSameAccountException>(() => budget.AddTransaction(category.Id, source,
            "Savings", TransactionType.Transfer, 120m, PaymentMethod.BankTransfer, source, owner));
        Assert.Throws<ArgumentException>("method", () => budget.AddTransaction(category.Id, source,
            "Savings", TransactionType.Transfer, 120m, PaymentMethod.Cash, destination, owner));

        var transaction = budget.AddTransaction(category.Id, source, "Savings", TransactionType.Transfer,
            120m, PaymentMethod.BankTransfer, destination, owner);

        Assert.Throws<ArgumentException>("transferAccountId", () =>
            budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.BankTransfer, null, owner));
        Assert.Throws<ArgumentException>("method", () =>
            budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.Cash, destination, owner));
        Assert.Equal(destination, transaction.TransferAccountId);
        Assert.Equal(PaymentMethod.BankTransfer, transaction.Method);
        Assert.Equal(0m, budget.Balance);
    }

    [Theory]
    [InlineData(TransactionType.Expense, "-42.5")]
    [InlineData(TransactionType.Income, "42.5")]
    public void AddTransaction_ComputesSignedAmount(TransactionType type, string expectedValue)
    {
        var (budget, ownerId, category) = CreateEditableBudget();

        var transaction = budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Opération",
            type,
            42.5m,
            PaymentMethod.CreditCard,
            null,
            ownerId);

        Assert.Equal(
            decimal.Parse(
                expectedValue,
                System.Globalization.CultureInfo.InvariantCulture),
            transaction.SignedAmount);
        Assert.Single(budget.Transactions);
    }

    [Fact]
    public void BankTransfer_RequiresDifferentTransferAccount()
    {
        var (budget, ownerId, category) = CreateEditableBudget();
        var accountId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => budget.AddTransaction(
            category.Id, accountId, "Virement", TransactionType.Expense, 10m,
            PaymentMethod.BankTransfer, Guid.Empty, ownerId));

        Assert.Throws<CannotTransferToSameAccountException>(() => budget.AddTransaction(
            category.Id, accountId, "Virement", TransactionType.Expense, 10m,
            PaymentMethod.BankTransfer, accountId, ownerId));
    }

    [Fact]
    public void BankTransfer_WithoutSecondAccount_KeepsTheInternalAccount()
    {
        var (budget, owner, category) = CreateEditableBudget();
        var account = Guid.NewGuid();

        var transaction = budget.AddTransaction(category.Id, account, "External transfer",
            TransactionType.Income, 10m, PaymentMethod.BankTransfer, null, owner);

        Assert.Equal(account, transaction.AccountId);
        Assert.Null(transaction.TransferAccountId);
        Assert.Equal(10m, transaction.SignedAmount);
    }

    [Fact]
    public void NonTransferMethod_DiscardsTransferAccount()
    {
        var (budget, ownerId, category) = CreateEditableBudget();

        var transaction = budget.AddTransaction(
            category.Id, Guid.NewGuid(), "Carte", TransactionType.Expense, 10m,
            PaymentMethod.CreditCard, Guid.NewGuid(), ownerId);

        Assert.Null(transaction.TransferAccountId);
    }

    [Fact]
    public void Transaction_CanBeChangedThroughBudget()
    {
        var (budget, ownerId, category) = CreateEditableBudget();
        var accountId = Guid.NewGuid();
        var transferAccountId = Guid.NewGuid();
        var transaction = budget.AddTransaction(
            category.Id, accountId, "Initiale", TransactionType.Expense, 10m,
            PaymentMethod.Cash, null, ownerId);

        budget.RenameTransaction(transaction.Id, "Modifiée", ownerId);
        budget.ChangeTransactionAmount(transaction.Id, 25m, ownerId);
        budget.ChangeTransactionMethod(transaction.Id, PaymentMethod.BankTransfer, transferAccountId, ownerId);

        Assert.Equal("Modifiée", transaction.Name);
        Assert.Equal(25m, transaction.Amount.ToDecimal());
        Assert.Equal(PaymentMethod.BankTransfer, transaction.Method);
        Assert.Equal(transferAccountId, transaction.TransferAccountId);
    }

    [Fact]
    public void AddTransaction_RequiresAssociatedCategory()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        Assert.Throws<BudgetCategoryNotAssociatedException>(() => budget.AddTransaction(
            Guid.NewGuid(), Guid.NewGuid(), "Opération", TransactionType.Expense, 10m,
            PaymentMethod.Cash, null, ownerId));
    }

    private static (Budget Budget, Guid OwnerId, BudgetCategory Category) CreateEditableBudget()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Courses", null);
        budget.AssociateCategory(category.Id, ownerId);
        return (budget, ownerId, category);
    }

    [Fact]
    public void AddTransaction_WhenNameHasMaximumLength_AddsTransaction()
    {
        // Arrange

        var (budget, ownerId, category) =
            CreateEditableBudget();

        var name = new string(
            'T',
            StringPropertyLengths.NameLength);

        // Act

        var transaction =
            budget.AddTransaction(
                category.Id,
                Guid.NewGuid(),
                name,
                TransactionType.Expense,
                10m,
                PaymentMethod.Cash,
                null,
                ownerId);

        // Assert

        Assert.Equal(
            name,
            transaction.Name);
    }

    [Fact]
    public void AddTransaction_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var (budget, ownerId, category) =
            CreateEditableBudget();

        var name = new string(
            'T',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            budget.AddTransaction(
                category.Id,
                Guid.NewGuid(),
                name,
                TransactionType.Expense,
                10m,
                PaymentMethod.Cash,
                null,
                ownerId);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }

    [Fact]
    public void RenameTransaction_WhenNameHasMaximumLength_RenamesTransaction()
    {
        // Arrange

        var (budget, ownerId, category) =
            CreateEditableBudget();

        var transaction =
            budget.AddTransaction(
                category.Id,
                Guid.NewGuid(),
                "Initiale",
                TransactionType.Expense,
                10m,
                PaymentMethod.Cash,
                null,
                ownerId);

        var name = new string(
            'T',
            StringPropertyLengths.NameLength);

        // Act

        budget.RenameTransaction(
            transaction.Id,
            name,
            ownerId);

        // Assert

        Assert.Equal(
            name,
            transaction.Name);
    }

    [Fact]
    public void RenameTransaction_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var (budget, ownerId, category) =
            CreateEditableBudget();

        var transaction =
            budget.AddTransaction(
                category.Id,
                Guid.NewGuid(),
                "Initiale",
                TransactionType.Expense,
                10m,
                PaymentMethod.Cash,
                null,
                ownerId);

        var name = new string(
            'T',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            budget.RenameTransaction(
                transaction.Id,
                name,
                ownerId);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }
}
