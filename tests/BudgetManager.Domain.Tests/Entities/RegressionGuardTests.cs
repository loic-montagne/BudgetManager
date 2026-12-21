using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Exceptions;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class RegressionGuardTests
{
    [Fact]
    public void GetPermissions_EmptyTargetIdCannotBeTreatedAsUnknownMember()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        GuardAssert.Empty("userId", () => budget.GetPermissions(Guid.Empty, owner));
    }

    [Fact]
    public void EnsureIsOwner_DeniesMemberEvenWithAllDelegatedPermissions()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.SetPermissions(member, Permission.All, owner);

        Assert.Throws<UserIsNotOwnerException>(() => budget.EnsureIsOwner(member));
        Assert.Throws<UserIsNotOwnerException>(() => budget.EnsureIsOwner(Guid.NewGuid()));
        budget.EnsureIsOwner(owner);
    }

    [Fact]
    public void HasPermission_RejectsCombinedFlagsEvenForOwner()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        Assert.Throws<ArgumentException>("permission", () =>
            budget.HasPermission(owner, Permission.View | Permission.Edit, owner));
    }

    [Fact]
    public void CreateBudget_RejectsMissingOwner()
        => GuardAssert.Empty("currentUserId", () => Budget.Create("Household", Guid.Empty));

    [Theory]
    [InlineData(true, "budgetId")]
    [InlineData(false, "userId")]
    public void CreateAccess_RequiresBothIdentifiers(bool missingBudget, string parameter)
    {
        GuardAssert.Empty(parameter, () => BudgetAccess.Create(
            missingBudget ? Guid.Empty : Guid.NewGuid(), missingBudget ? Guid.NewGuid() : Guid.Empty, false, Permission.View));
    }

    [Theory]
    [InlineData(true, "budgetId")]
    [InlineData(false, "categoryId")]
    public void CreateCategoryAssociation_RequiresBothIdentifiers(bool missingBudget, string parameter)
    {
        GuardAssert.Empty(parameter, () => BudgetCategoryAssociation.Create(
            missingBudget ? Guid.Empty : Guid.NewGuid(), missingBudget ? Guid.NewGuid() : Guid.Empty, 0));
    }

    [Fact]
    public void Owner_CannotLoseImplicitPermissionsThroughGrant()
    {
        var budget = Budget.Create("Home", Guid.NewGuid());
        var owner = Assert.Single(budget.Accesses);

        Assert.Throws<CannotGrantOwnerPermissionsException>(() => owner.Grant(Permission.View));

        Assert.False(owner.HasNoPermissions());
        Assert.True(owner.HasAnyPermission(Permission.View | Permission.Edit));
        Assert.True(owner.HasAllPermissions(Permission.All));
    }

    [Theory]
    [InlineData("budgetId")]
    [InlineData("categoryId")]
    [InlineData("accountId")]
    public void CreateTransaction_RequiresAllReferences(string missing)
    {
        GuardAssert.Empty(missing, () => Transaction.Create(
            missing == "budgetId" ? Guid.Empty : Guid.NewGuid(),
            missing == "categoryId" ? Guid.Empty : Guid.NewGuid(),
            missing == "accountId" ? Guid.Empty : Guid.NewGuid(),
            "Food", TransactionType.Expense, 10, PaymentMethod.Cash, null));
    }

    [Fact]
    public void RevokeAccess_WhenLastPermissionIsRemoved_AllPermissionChecksDenyAccess()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.SetPermissions(member, Permission.Edit | Permission.View, owner);
        Assert.False(budget.HasNoPermissions(member, owner));
        Assert.True(budget.HasAllPermissions(member, Permission.Edit | Permission.View, owner));

        budget.RevokeAccess(member, Permission.Edit, owner);
        Assert.True(budget.HasPermission(member, Permission.View, owner));
        Assert.False(budget.HasAllPermissions(member, Permission.Edit | Permission.View, owner));
        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.Rename("Changed", member));

        budget.RevokeAccess(member, Permission.View, owner);
        Assert.False(budget.HasPermission(member, Permission.View, owner));
        Assert.False(budget.HasAnyPermission(member, Permission.View | Permission.Edit, owner));
        Assert.False(budget.HasAllPermissions(member, Permission.View | Permission.Edit, owner));
        Assert.Throws<PermissionNotGrantedException>(() => budget.RevokeAccess(member, Permission.View, owner));
        Assert.Equal("Household", budget.Name);
        Assert.Equal(owner, Assert.Single(budget.Accesses).UserId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeAccess_WhenParticipantIdIsEmpty_PreservesOwnerAndMember(bool missingActor)
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.GrantAccess(member, Permission.View, owner);
        var actor = missingActor ? Guid.Empty : owner;
        var target = missingActor ? member : Guid.Empty;

        var parameter = missingActor ? "currentUserId" : "userId";
        GuardAssert.Empty(parameter, () => budget.GrantAccess(target, Permission.Edit, actor));
        GuardAssert.Empty(parameter, () => budget.RevokeAccess(target, Permission.View, actor));
        GuardAssert.Empty(parameter, () => budget.TransferOwnership(target, actor));

        Assert.Equal(owner, Assert.Single(budget.Accesses, access => access.IsOwner).UserId);
        Assert.Equal([Permission.View], budget.GetPermissions(member, owner));
    }

    [Fact]
    public void ChangeAccess_WithMissingTargetAndReadOnlyActor_RejectsTheMissingIdentifier()
    {
        var owner = Guid.NewGuid();
        var viewer = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.GrantAccess(viewer, Permission.View, owner);

        GuardAssert.Empty("userId", () => budget.SetPermissions(Guid.Empty, Permission.View, viewer));
        GuardAssert.Empty("userId", () => budget.GrantAccess(Guid.Empty, Permission.View, viewer));
        GuardAssert.Empty("userId", () => budget.RevokeAccess(Guid.Empty, Permission.View, viewer));
        GuardAssert.Empty("userId", () => budget.TransferOwnership(Guid.Empty, viewer));

        Assert.Equal(owner, Assert.Single(budget.Accesses, access => access.IsOwner).UserId);
        Assert.Equal([Permission.View], budget.GetPermissions(viewer, owner));
        Assert.Equal(2, budget.Accesses.Count);
    }

    [Fact]
    public void TransferOwnership_WhenActorIsNotAMember_DoesNotGrantAccess()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        Assert.Throws<UnauthorizedBudgetAccessException>(() =>
            budget.TransferOwnership(Guid.NewGuid(), Guid.NewGuid()));

        Assert.Equal(owner, Assert.Single(budget.Accesses).UserId);
    }

    [Fact]
    public void ChangeCategories_WhenInputIsIncomplete_PreservesExistingOrder()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        budget.AssociateCategory(first, owner);
        budget.AssociateCategory(second, owner);

        GuardAssert.Empty("categoryId", () => budget.AssociateCategory(Guid.Empty, owner));
        GuardAssert.Empty("categoryId", () => budget.DissociateCategory(Guid.Empty, owner));
        GuardAssert.Empty("currentUserId", () => budget.DissociateCategory(first, Guid.Empty));
        Assert.Throws<ArgumentException>(() => budget.ReorderCategories([], owner));
        GuardAssert.Empty("currentUserId", () => budget.ReorderCategories([second, first], Guid.Empty));

        Assert.Equal([first, second], budget.AssociatedCategories.OrderBy(x => x.Order).Select(x => x.CategoryId));
    }

    [Fact]
    public void AssociateCategory_WithMissingCategoryOnLockedBudget_RejectsTheMissingIdentifier()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.Lock(owner);

        GuardAssert.Empty("categoryId", () => budget.AssociateCategory(Guid.Empty, owner));

        Assert.Empty(budget.AssociatedCategories);
        Assert.True(budget.IsLocked);
    }

    [Fact]
    public void GetPermissions_WhenUserHasPermissions_ReturnsExpectedPermissions()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);
        budget.GrantAccess(userId, Permission.Edit, ownerId);

        // Act

        var permissions = budget.GetPermissions(
            userId,
            ownerId);

        // Assert

        Assert.Contains(Permission.View, permissions);
        Assert.Contains(Permission.Edit, permissions);
        Assert.DoesNotContain(Permission.Lock, permissions);
    }

    [Fact]
    public void GetPermissions_WhenUserHasNoAccess_ReturnsEmpty()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        // Act

        var permissions = budget.GetPermissions(
            Guid.NewGuid(),
            ownerId);

        // Assert

        Assert.Empty(permissions);
    }

    [Fact]
    public void GetPermissions_WhenCurrentUserCannotShare_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var currentUserId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(
            currentUserId,
            Permission.View,
            ownerId);

        // Act

        var action = () => budget.GetPermissions(
            Guid.NewGuid(),
            currentUserId);

        // Assert

        Assert.Throws<UnauthorizedBudgetAccessException>(action);
    }

    [Fact]
    public void HasNoPermissions_WhenUserHasNoAccess_ReturnsTrue()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        // Act

        var result = budget.HasNoPermissions(
            Guid.NewGuid(),
            ownerId);

        // Assert

        Assert.True(result);
    }

    [Fact]
    public void HasAnyPermission_WhenAtLeastOnePermissionMatches_ReturnsTrue()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        // Act

        var result = budget.HasAnyPermission(
            userId,
            Permission.View | Permission.Edit,
            ownerId);

        // Assert

        Assert.True(result);
    }

    [Fact]
    public void HasAnyPermission_WhenNoPermissionMatches_ReturnsFalse()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        // Act

        var result = budget.HasAnyPermission(
            userId,
            Permission.Edit | Permission.Lock,
            ownerId);

        // Assert

        Assert.False(result);
    }

    [Fact]
    public void RevokeAccess_WhenTargetIsOwner_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        // Act

        var action = () => budget.RevokeAccess(
            ownerId,
            Permission.View,
            ownerId);

        // Assert

        Assert.Throws<CannotRevokeOwnerPermissionsException>(action);
    }

    [Fact]
    public void Totals_WhenBudgetContainsIncomeAndExpenses_ReturnExpectedValues()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Income",
            TransactionType.Income,
            100m,
            PaymentMethod.Cash,
            null,
            ownerId);

        budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Expense",
            TransactionType.Expense,
            35m,
            PaymentMethod.Cash,
            null,
            ownerId);

        // Act

        var expenses = budget.Expenses;
        var incomes = budget.Incomes;
        var balance = budget.Balance;

        // Assert

        Assert.Equal(-35m, expenses);
        Assert.Equal(100m, incomes);
        Assert.Equal(65m, balance);
    }

    [Fact]
    public void Totals_WhenBudgetHasNoTransaction_ReturnZero()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        // Act

        var expenses = budget.Expenses;
        var incomes = budget.Incomes;
        var balance = budget.Balance;

        // Assert

        Assert.Equal(0m, expenses);
        Assert.Equal(0m, incomes);
        Assert.Equal(0m, balance);
    }

    [Fact]
    public void ChangeTransactionMethod_FromBankTransferToNonTransfer_ClearsTransferAccount()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var transferAccountId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            accountId,
            "Transfer",
            TransactionType.Expense,
            25m,
            PaymentMethod.BankTransfer,
            transferAccountId,
            ownerId);

        // Act

        budget.ChangeTransactionMethod(
            transaction.Id,
            PaymentMethod.Cash,
            transferAccountId,
            ownerId);

        // Assert

        Assert.Equal(PaymentMethod.Cash, transaction.Method);
        Assert.Null(transaction.TransferAccountId);
    }

    [Fact]
    public void ChangeTransactionMethod_ToBankTransferWithoutTransferAccount_KeepsTheExternalDestination()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            TransactionType.Expense,
            25m,
            PaymentMethod.Cash,
            null,
            ownerId);

        // Act

        budget.ChangeTransactionMethod(
            transaction.Id,
            PaymentMethod.BankTransfer,
            null,
            ownerId);

        // Assert

        Assert.Equal(PaymentMethod.BankTransfer, transaction.Method);
        Assert.Null(transaction.TransferAccountId);
    }

    [Fact]
    public void ChangeTransactionAmount_WhenAmountIsZero_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);

        budget.AssociateCategory(category.Id, ownerId);

        var transaction = budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            TransactionType.Expense,
            25m,
            PaymentMethod.Cash,
            null,
            ownerId);

        // Act

        var action = () => budget.ChangeTransactionAmount(
            transaction.Id,
            0m,
            ownerId);

        // Assert

        Assert.Throws<ArgumentException>(action);
    }

    [Fact]
    public void AddTransaction_WhenTransactionTypeIsInvalid_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);
        var invalidType = (TransactionType)42;

        budget.AssociateCategory(category.Id, ownerId);

        // Act

        var action = () => budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            invalidType,
            25m,
            PaymentMethod.Cash,
            null,
            ownerId);

        // Assert

        Assert.Throws<ArgumentException>(action);
    }

    [Fact]
    public void AddTransaction_WhenPaymentMethodIsInvalid_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Category", null);
        var invalidMethod = (PaymentMethod)42;

        budget.AssociateCategory(category.Id, ownerId);

        // Act

        var action = () => budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Operation",
            TransactionType.Expense,
            25m,
            invalidMethod,
            null,
            ownerId);

        // Assert

        Assert.Throws<ArgumentException>(action);
    }
}
