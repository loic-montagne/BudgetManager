using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Exceptions;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class BudgetTests
{
    [Fact]
    public void ReorderTransactions_WhenCategoryIsNotAssociated_RejectsRequest()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);

        Assert.Throws<BudgetCategoryNotAssociatedException>(
            () => budget.ReorderTransactions(Guid.NewGuid(), [], owner));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReorderTransactions_WhenOrderIsIncomplete_PreservesPositions(int count)
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        var category = Guid.NewGuid();
        budget.AssociateCategory(category, owner);
        var account = Guid.NewGuid();
        var first = budget.AddTransaction(category, account, "First", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);
        var second = budget.AddTransaction(category, account, "Second", TransactionType.Expense, 20, PaymentMethod.Cash, null, owner);

        Assert.Throws<ArgumentException>("transactionIds",
            () => budget.ReorderTransactions(category, count == 0 ? [] : [second.Id], owner));

        Assert.Equal(0, first.Order);
        Assert.Equal(1, second.Order);
    }

    [Fact]
    public void DelegatedManager_CanGrantAndRevokeEditWhilePreservingView()
    {
        var owner = Guid.NewGuid();
        var manager = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        budget.SetPermissions(manager, Permission.View | Permission.Share | Permission.Edit, owner);
        budget.SetPermissions(member, Permission.View, manager);

        budget.GrantAccess(member, Permission.Edit, manager);

        Assert.True(budget.HasAllPermissions(member, Permission.View | Permission.Edit, owner));

        budget.RevokeAccess(member, Permission.Edit, manager);

        Assert.Equal([Permission.View], budget.GetPermissions(member, owner));
    }

    [Fact]
    public void RevokeAccess_WhenEditWouldRemainWithoutView_RejectsChange()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        budget.SetPermissions(member, Permission.View | Permission.Edit, owner);

        Assert.Throws<ArgumentException>(() => budget.RevokeAccess(member, Permission.View, owner));

        Assert.True(budget.HasAllPermissions(member, Permission.View | Permission.Edit, owner));
    }

    [Fact]
    public void GrantAccess_DelegatedManagerCannotAddShareToExistingMember()
    {
        var owner = Guid.NewGuid();
        var manager = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        budget.SetPermissions(manager, Permission.View | Permission.Share, owner);
        budget.SetPermissions(member, Permission.View, owner);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.GrantAccess(member, Permission.Share, manager));

        Assert.Equal([Permission.View], budget.GetPermissions(member, owner));
    }

    private const Permission UnknownPermission = (Permission)(1 << 8);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_RejectsBlankName(string name)
        => Assert.Throws<ArgumentException>("name", () => Budget.Create(name, Guid.NewGuid()));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rename_RejectsBlankNameWithoutLosingOriginal(string name)
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        Assert.Throws<ArgumentException>("name", () => budget.Rename(name, owner));

        Assert.Equal("Household", budget.Name);
    }

    [Fact]
    public void Rename_AcceptsMaximumLengthAfterTrimming()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        var name = new string('B', StringPropertyLengths.NameLength);

        budget.Rename($"  {name}  ", owner);

        Assert.Equal(name, budget.Name);
    }

    [Fact]
    public void MemberWithoutShare_CannotInspectAnotherMembersPermissions()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.SetPermissions(member, Permission.View | Permission.Edit, owner);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.HasNoPermissions(owner, member));
        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.HasPermission(owner, Permission.View, member));
        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.HasAnyPermission(owner, Permission.View | Permission.Lock, member));
        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.HasAllPermissions(owner, Permission.View | Permission.Lock, member));
    }

    [Fact]
    public void RevokeAccess_WithoutShare_CannotRemoveAnotherMembersLastPermission()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var target = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.GrantAccess(member, Permission.View, owner);
        budget.GrantAccess(member, Permission.Edit, owner);
        budget.GrantAccess(target, Permission.View, owner);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.RevokeAccess(target, Permission.View, member));

        Assert.Equal([Permission.View], budget.GetPermissions(target, owner));
    }

    [Theory]
    [InlineData(Permission.None, "None")]
    [InlineData(Permission.Edit | Permission.View, "single")]
    [InlineData(UnknownPermission, "Invalid")]
    public void GrantAccess_InvalidSinglePermission_DoesNotCreateMember(Permission permission, string diagnostic)
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        var error = Assert.Throws<ArgumentException>(() => budget.GrantAccess(Guid.NewGuid(), permission, owner));
        Assert.Contains(diagnostic, error.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(owner, Assert.Single(budget.Accesses).UserId);
    }

    [Theory]
    [InlineData(Permission.None, "None")]
    [InlineData(Permission.Edit | Permission.View, "single")]
    [InlineData(UnknownPermission, "Invalid")]
    public void RevokeAccess_InvalidSinglePermission_PreservesMemberRights(Permission permission, string diagnostic)
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.SetPermissions(member, Permission.View | Permission.Edit, owner);

        var error = Assert.Throws<ArgumentException>(() => budget.RevokeAccess(member, permission, owner));
        Assert.Contains(diagnostic, error.Message, StringComparison.OrdinalIgnoreCase);

        Assert.True(budget.HasAllPermissions(member, Permission.View | Permission.Edit, owner));
    }

    [Fact]
    public void GrantAccess_UnknownFlagCannotBeAddedToExistingMember()
    {
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        budget.GrantAccess(member, Permission.View, owner);

        Assert.Throws<ArgumentException>(() => budget.GrantAccess(member, UnknownPermission, owner));

        Assert.Equal([Permission.View], budget.GetPermissions(member, owner));
    }

    [Fact]
    public void RevokeAccess_CombinedFlagsAreInvalidEvenWhenTargetIsNotAMember()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        Assert.Throws<ArgumentException>(() =>
            budget.RevokeAccess(Guid.NewGuid(), Permission.View | Permission.Edit, owner));

        Assert.Equal(owner, Assert.Single(budget.Accesses).UserId);
    }

    [Fact]
    public void EnsurePermission_RejectsCombinedFlagsBeforeCheckingMembership()
    {
        var budget = Budget.Create("Household", Guid.NewGuid());

        Assert.Throws<ArgumentException>("permission", () =>
            budget.EnsurePermission(Guid.NewGuid(), Permission.View | Permission.Edit));
    }

    [Fact]
    public void DissociateCategory_LockedBudget_PreservesUnusedCategory()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);
        var category = Guid.NewGuid();
        budget.AssociateCategory(category, owner);
        budget.Lock(owner);

        Assert.Throws<BudgetLockedException>(() => budget.DissociateCategory(category, owner));

        Assert.Equal(category, Assert.Single(budget.AssociatedCategories).CategoryId);
    }

    [Fact]
    public void ReorderCategories_RejectsNullSelection()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        Assert.Throws<ArgumentNullException>("categoriesIds", () => budget.ReorderCategories(null!, owner));
    }

    [Fact]
    public void ReorderCategories_RejectsEmptySelectionEvenWhenNoCategoriesAreAssociated()
    {
        var owner = Guid.NewGuid();
        var budget = Budget.Create("Household", owner);

        GuardAssert.Empty("categoriesIds", () => budget.ReorderCategories([], owner));
    }

    [Fact]
    public void Create_MakesCurrentUserOwnerWithAllPermissions()
    {
        var ownerId = Guid.NewGuid();

        var budget = Budget.Create("  Personnel  ", ownerId);

        Assert.Equal("Personnel", budget.Name);
        Assert.Single(budget.Accesses);
        Assert.True(budget.Accesses.Single().IsOwner);
        Assert.True(budget.Accesses.Single().HasAllPermissions(Permission.All));
    }

    [Fact]
    public void GrantAndRevokeAccess_UpdatesAccessCollection()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);
        budget.GrantAccess(userId, Permission.Edit, ownerId);

        Assert.True(budget.HasAllPermissions(userId, Permission.View | Permission.Edit, ownerId));

        budget.RevokeAccess(userId, Permission.Edit, ownerId);
        Assert.False(budget.HasPermission(userId, Permission.Edit, ownerId));

        budget.RevokeAccess(userId, Permission.View, ownerId);
        Assert.DoesNotContain(budget.Accesses, access => access.UserId == userId);
    }

    [Fact]
    public void UserWithoutSharePermission_CannotGrantAccess()
    {
        var ownerId = Guid.NewGuid();
        var editorId = Guid.NewGuid();
        var thirdUserId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.GrantAccess(editorId, Permission.View, ownerId);
        budget.GrantAccess(editorId, Permission.Edit, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() =>
            budget.GrantAccess(thirdUserId, Permission.View, editorId));
    }

    [Fact]
    public void TransferOwnership_PromotesNewOwnerAndDemotesOldOwner()
    {
        var oldOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", oldOwnerId);
        budget.GrantAccess(newOwnerId, Permission.View, oldOwnerId);

        budget.TransferOwnership(newOwnerId, oldOwnerId);

        var oldOwner = budget.Accesses.Single(x => x.UserId == oldOwnerId);
        var newOwner = budget.Accesses.Single(x => x.UserId == newOwnerId);
        Assert.False(oldOwner.IsOwner);
        Assert.True(oldOwner.HasAllPermissions(Permission.All));
        Assert.True(newOwner.IsOwner);
    }

    [Fact]
    public void LockedBudget_CannotBeEdited()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.Lock(ownerId);

        Assert.Throws<BudgetLockedException>(() => budget.Rename("Nouveau", ownerId));
        Assert.Throws<BudgetLockedException>(
            () => budget.AssociateCategory(
                BudgetCategory.Create(
                    "Courses",
                    null).Id,
                ownerId));
    }

    [Fact]
    public void Category_CannotBeAddedTwice()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Courses", null);
        budget.AssociateCategory(category.Id, ownerId);

        Assert.Throws<BudgetCategoryAlreadyAssociatedException>(() => budget.AssociateCategory(category.Id, ownerId));
    }
    
    [Fact]
    public void Unlock_WhenBudgetIsLocked_UnlocksBudget()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.Lock(ownerId);

        budget.Unlock(ownerId);

        Assert.False(budget.IsLocked);
    }

    [Fact]
    public void Lock_WhenUserHasNoLockPermission_ThrowsUnauthorizedBudgetAccessException()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() =>
            budget.Lock(userId));
    }

    [Fact]
    public void Unlock_WhenUserHasNoLockPermission_ThrowsUnauthorizedBudgetAccessException()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() =>
            budget.Unlock(userId));
    }

    [Fact]
    public void Lock_WhenBudgetIsAlreadyLocked_ThrowsBudgetAlreadyLockedException()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.Lock(ownerId);

        Assert.Throws<BudgetAlreadyLockedException>(() =>
            budget.Lock(ownerId));
    }

    [Fact]
    public void Unlock_WhenBudgetIsAlreadyUnlocked_ThrowsBudgetAlreadyUnlockedException()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        Assert.Throws<BudgetAlreadyUnlockedException>(() =>
            budget.Unlock(ownerId));
    }

    [Fact]
    public void LockAndUnlock_UpdatesBudgetLockState()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.Lock(ownerId);
        Assert.True(budget.IsLocked);

        budget.Unlock(ownerId);
        Assert.False(budget.IsLocked);
    }

    [Fact]
    public void RemoveCategory_WhenUsedByTransaction_ThrowsBudgetCategoryInUseException()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var category = BudgetCategory.Create("Courses", null);

        budget.AssociateCategory(category.Id, ownerId);
        budget.AddTransaction(
            category.Id,
            Guid.NewGuid(),
            "Courses",
            TransactionType.Expense,
            20m,
            PaymentMethod.CreditCard,
            null,
            ownerId);

        Assert.Throws<BudgetCategoryInUseException>(() =>
            budget.DissociateCategory(category.Id, ownerId));
    }

    [Fact]
    public void EnsureIsNotOwner_WhenUserIsOwner_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        Assert.Throws<UserIsOwnerException>(() =>
            budget.EnsureIsNotOwner(ownerId));
    }

    [Fact]
    public void EnsureIsNotOwner_WhenUserHasNoAccess_DoesNotThrow()
    {
        var budget = Budget.Create("Budget", Guid.NewGuid());

        budget.EnsureIsNotOwner(Guid.NewGuid());
    }

    [Fact]
    public void EnsureIsNotOwner_WhenUserHasAccessButIsNotOwner_DoesNotThrow()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        budget.EnsureIsNotOwner(userId);
    }

    [Fact]
    public void SetPermissions_WhenAccessDoesNotExist_CreatesAccess()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.SetPermissions(
            userId,
            Permission.View | Permission.Edit,
            ownerId);

        var access = Assert.Single(
            budget.Accesses,
            access => access.UserId == userId);

        Assert.True(access.HasAllPermissions(
            Permission.View | Permission.Edit));
    }

    [Fact]
    public void SetPermissions_WhenAccessExists_ReplacesPermissions()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);
        budget.GrantAccess(userId, Permission.Edit, ownerId);

        budget.SetPermissions(userId, Permission.View | Permission.Share, ownerId);

        Assert.True(
            budget.HasPermission(userId, Permission.View, ownerId));

        Assert.False(
            budget.HasPermission(userId, Permission.Edit, ownerId));

        Assert.True(
            budget.HasPermission(userId, Permission.Share, ownerId));
    }

    [Fact]
    public void SetPermissions_WithNone_RemovesExistingAccess()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(userId, Permission.View, ownerId);

        budget.SetPermissions(
            userId,
            Permission.None,
            ownerId);

        Assert.DoesNotContain(
            budget.Accesses,
            access => access.UserId == userId);
    }

    [Fact]
    public void SetPermissions_WithNoneAndNoExistingAccess_DoesNothing()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.SetPermissions(
            userId,
            Permission.None,
            ownerId);

        Assert.DoesNotContain(
            budget.Accesses,
            access => access.UserId == userId);
    }

    [Fact]
    public void SetPermissions_WhenTargetIsOwner_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        Assert.Throws<CannotGrantOwnerPermissionsException>(() =>
            budget.SetPermissions(
                ownerId,
                Permission.View,
                ownerId));
    }

    [Fact]
    public void SetPermissions_WhenCurrentUserCannotShare_Throws()
    {
        var ownerId = Guid.NewGuid();
        var editorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        budget.GrantAccess(editorId, Permission.View, ownerId);
        budget.GrantAccess(editorId, Permission.Edit, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() =>
            budget.SetPermissions(
                targetUserId,
                Permission.View,
                editorId));
    }

    [Theory]
    [InlineData(Permission.Edit)]
    [InlineData(Permission.Share)]
    [InlineData(Permission.Lock)]
    public void SetPermissions_RequiresViewForEveryAccess(Permission permissions)
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        Assert.Throws<ArgumentException>(() => budget.SetPermissions(Guid.NewGuid(), permissions, ownerId));
        Assert.Single(budget.Accesses);
    }

    [Fact]
    public void SetPermissions_NonOwnerCannotChangeOwnPermissions()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.SetPermissions(memberId, Permission.View | Permission.Share, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.SetPermissions(memberId, Permission.None, memberId));
        Assert.True(budget.HasPermission(memberId, Permission.Share, ownerId));
    }

    [Fact]
    public void SetPermissions_NonOwnerCannotGrantSharePermission()
    {
        var ownerId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.SetPermissions(managerId, Permission.View | Permission.Share, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.SetPermissions(targetId, Permission.View | Permission.Share, managerId));
        Assert.Empty(budget.GetPermissions(targetId, ownerId));
    }

    [Fact]
    public void SetPermissions_NonOwnerCannotGrantPermissionTheyDoNotHave()
    {
        var ownerId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.SetPermissions(managerId, Permission.View | Permission.Share, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.SetPermissions(targetId, Permission.View | Permission.Lock, managerId));
        Assert.Empty(budget.GetPermissions(targetId, ownerId));
    }

    [Fact]
    public void SetPermissions_NonOwnerCannotManageAccessWithPermissionsTheyDoNotHave()
    {
        var ownerId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.SetPermissions(managerId, Permission.View | Permission.Share, ownerId);
        budget.SetPermissions(targetId, Permission.View | Permission.Lock, ownerId);

        Assert.Throws<UnauthorizedBudgetAccessException>(() => budget.SetPermissions(targetId, Permission.View, managerId));
        Assert.True(budget.HasPermission(targetId, Permission.Lock, ownerId));
    }

    [Fact]
    public void SetPermissions_WithUnknownPermission_Throws()
    {
        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        Assert.Throws<ArgumentException>(() =>
            budget.SetPermissions(userId, UnknownPermission, ownerId));
    }

    [Fact]
    public void SetPermissions_WithEmptyUserId_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);

        GuardAssert.Empty("userId", () =>
            budget.SetPermissions(
                Guid.Empty,
                Permission.View,
                ownerId));
    }

    [Fact]
    public void SetPermissions_WithEmptyCurrentUserId_Throws()
    {
        var budget = Budget.Create("Budget", Guid.NewGuid());

        GuardAssert.Empty("currentUserId", () =>
            budget.SetPermissions(
                Guid.NewGuid(),
                Permission.View,
                Guid.Empty));
    }

    [Fact]
    public void TransferOwnership_WhenTargetHasNoAccess_CreatesOwnerAccess()
    {
        // Arrange

        var oldOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            oldOwnerId);

        // Act

        budget.TransferOwnership(
            newOwnerId,
            oldOwnerId);

        // Assert

        var newOwnerAccess = Assert.Single(
            budget.Accesses,
            access => access.UserId == newOwnerId);

        Assert.True(newOwnerAccess.IsOwner);

        var oldOwnerAccess = Assert.Single(
            budget.Accesses,
            access => access.UserId == oldOwnerId);

        Assert.False(oldOwnerAccess.IsOwner);

        Assert.True(
            oldOwnerAccess.HasAllPermissions(
                Permission.All));
    }

    [Fact]
    public void TransferOwnership_WhenTargetIsCurrentOwner_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        // Act

        var action = () => budget.TransferOwnership(
            ownerId,
            ownerId);

        // Assert

        Assert.Throws<CannotTransferOwnershipToYourselfException>(
            action);
    }

    [Fact]
    public void TransferOwnership_WhenCurrentUserIsNotOwner_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        budget.GrantAccess(memberId, Permission.View, ownerId);
        budget.GrantAccess(memberId, Permission.Share, ownerId);

        // Act

        var action = () => budget.TransferOwnership(
            targetUserId,
            memberId);

        // Assert

        Assert.Throws<UnauthorizedBudgetAccessException>(
            action);
    }

    [Fact]
    public void GrantAccess_WhenPermissionIsAlreadyGranted_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        // Act

        var action = () => budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        // Assert

        Assert.Throws<PermissionAlreadyGrantedException>(
            action);
    }

    [Fact]
    public void RevokeAccess_WhenPermissionIsNotGranted_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        budget.GrantAccess(
            userId,
            Permission.View,
            ownerId);

        // Act

        var action = () => budget.RevokeAccess(
            userId,
            Permission.Edit,
            ownerId);

        // Assert

        Assert.Throws<PermissionNotGrantedException>(
            action);
    }

    [Fact]
    public void DissociateCategory_WhenCategoryIsUnused_RemovesCategory()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        var category = BudgetCategory.Create(
            "Courses",
            null);

        budget.AssociateCategory(
            category.Id,
            ownerId);

        // Act

        budget.DissociateCategory(
            category.Id,
            ownerId);

        // Assert

        Assert.DoesNotContain(
            budget.AssociatedCategories,
            item => item.CategoryId == category.Id);
    }

    [Fact]
    public void DissociateCategory_WhenCategoryIsNotAssociated_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        var category = BudgetCategory.Create(
            "Courses",
            null);

        // Act

        var action = () => budget.DissociateCategory(
            category.Id,
            ownerId);

        // Assert

        Assert.Throws<BudgetCategoryNotAssociatedException>(
            action);
    }

    [Fact]
    public void AddTransaction_WhenCategoryHasAnOrderGap_AppendsAfterItsLastTransaction()
    {
        var ownerId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var otherCategoryId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        budget.AssociateCategory(categoryId, ownerId);
        budget.AssociateCategory(otherCategoryId, ownerId);

        var first = budget.AddTransaction(categoryId, accountId, "First", TransactionType.Expense, 10, PaymentMethod.Cash, null, ownerId);
        var last = budget.AddTransaction(categoryId, accountId, "Last", TransactionType.Expense, 10, PaymentMethod.Cash, null, ownerId);
        var other = budget.AddTransaction(otherCategoryId, accountId, "Other", TransactionType.Expense, 10, PaymentMethod.Cash, null, ownerId);
        budget.RemoveTransaction(first.Id, ownerId);

        var appended = budget.AddTransaction(categoryId, accountId, "Appended", TransactionType.Expense, 10, PaymentMethod.Cash, null, ownerId);

        Assert.Equal(0, first.Order);
        Assert.Equal(1, last.Order);
        Assert.Equal(0, other.Order);
        Assert.Equal(2, appended.Order);
    }

    [Fact]
    public void ReorderTransactions_WhenOrderIsValid_UpdatesOnlyTheSelectedCategory()
    {
        var owner = Guid.NewGuid();
        var category = Guid.NewGuid();
        var otherCategory = Guid.NewGuid();
        var account = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        budget.AssociateCategory(category, owner);
        budget.AssociateCategory(otherCategory, owner);
        var first = budget.AddTransaction(category, account, "First", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);
        var second = budget.AddTransaction(category, account, "Second", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);
        var other = budget.AddTransaction(otherCategory, account, "Other", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);

        budget.ReorderTransactions(category, [second.Id, first.Id], owner);

        Assert.Equal(0, second.Order);
        Assert.Equal(1, first.Order);
        Assert.Equal(0, other.Order);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReorderTransactions_WhenOrderContainsAnInvalidIdOrDuplicate_PreservesPositions(bool duplicate)
    {
        var owner = Guid.NewGuid();
        var category = Guid.NewGuid();
        var otherCategory = Guid.NewGuid();
        var account = Guid.NewGuid();
        var budget = Budget.Create("Budget", owner);
        budget.AssociateCategory(category, owner);
        budget.AssociateCategory(otherCategory, owner);
        var first = budget.AddTransaction(category, account, "First", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);
        var second = budget.AddTransaction(category, account, "Second", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);
        var other = budget.AddTransaction(otherCategory, account, "Other", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner);

        Assert.Throws<ArgumentException>("transactionIds",
            () => budget.ReorderTransactions(category, [second.Id, duplicate ? second.Id : other.Id], owner));

        Assert.Equal(0, first.Order);
        Assert.Equal(1, second.Order);
        Assert.Equal(0, other.Order);
    }

    [Fact]
    public void RemoveTransaction_WhenTransactionIsNotAssociated_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        // Act

        var action = () => budget.RemoveTransaction(
            Guid.NewGuid(),
            ownerId);

        // Assert

        Assert.Throws<BudgetTransactionNotAssociatedException>(
            action);
    }

    [Fact]
    public void Create_WhenNameHasMaximumLength_CreatesBudget()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var name = new string(
            'B',
            StringPropertyLengths.NameLength);

        // Act

        var budget = Budget.Create(
            name,
            ownerId);

        // Assert

        Assert.Equal(
            name,
            budget.Name);
    }

    [Fact]
    public void Create_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var name = new string(
            'B',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            Budget.Create(
                name,
                ownerId);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }

    [Fact]
    public void Rename_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var ownerId = Guid.NewGuid();

        var budget = Budget.Create(
            "Budget",
            ownerId);

        var name = new string(
            'B',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            budget.Rename(
                name,
                ownerId);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }


    [Fact]
    public void AssociateCategory_WhenCategoriesAreAdded_AssignsSequentialOrder()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();

        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);

        Assert.Collection(
            budget.AssociatedCategories,
            first =>
            {
                Assert.Equal(firstCategoryId, first.CategoryId);
                Assert.Equal(0, first.Order);
            },
            second =>
            {
                Assert.Equal(secondCategoryId, second.CategoryId);
                Assert.Equal(1, second.Order);
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DissociateCategory_WhenCategoryIsRemoved_CompactsFollowingOrders(bool reordered)
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        var thirdCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);
        budget.AssociateCategory(thirdCategoryId, ownerId);
        if (reordered)
            budget.ReorderCategories([secondCategoryId, firstCategoryId, thirdCategoryId], ownerId);

        budget.DissociateCategory(secondCategoryId, ownerId);

        Assert.Collection(
            budget.AssociatedCategories,
            first =>
            {
                Assert.Equal(firstCategoryId, first.CategoryId);
                Assert.Equal(0, first.Order);
            },
            second =>
            {
                Assert.Equal(thirdCategoryId, second.CategoryId);
                Assert.Equal(1, second.Order);
            });
    }

    [Fact]
    public void ReorderCategories_WhenOrderIsValid_UpdatesAllOrders()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        var thirdCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);
        budget.AssociateCategory(thirdCategoryId, ownerId);

        budget.ReorderCategories([thirdCategoryId, firstCategoryId, secondCategoryId], ownerId);

        Assert.Equal(2, budget.AssociatedCategories.Single(x => x.CategoryId == secondCategoryId).Order);
        Assert.Equal(1, budget.AssociatedCategories.Single(x => x.CategoryId == firstCategoryId).Order);
        Assert.Equal(0, budget.AssociatedCategories.Single(x => x.CategoryId == thirdCategoryId).Order);
    }

    [Fact]
    public void ReorderCategories_WhenIdsContainDuplicate_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);

        var error = Assert.Throws<ArgumentException>("categoriesIds",
            () => budget.ReorderCategories([firstCategoryId, firstCategoryId], ownerId));
        Assert.Contains("unique", error.Message);
    }

    [Fact]
    public void ReorderCategories_WhenIdsCountDoesNotMatch_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);

        var error = Assert.Throws<ArgumentException>("categoriesIds",
            () => budget.ReorderCategories([firstCategoryId], ownerId));
        Assert.Contains("same number", error.Message);
    }

    [Fact]
    public void ReorderCategories_WhenCategoryIsNotAssociated_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);

        Assert.Throws<BudgetCategoryNotAssociatedException>(
            () => budget.ReorderCategories([firstCategoryId, Guid.NewGuid()], ownerId));
    }



    [Fact]
    public void ReorderCategories_WhenBudgetIsLocked_Throws()
    {
        var ownerId = Guid.NewGuid();
        var budget = Budget.Create("Budget", ownerId);
        var firstCategoryId = Guid.NewGuid();
        var secondCategoryId = Guid.NewGuid();
        budget.AssociateCategory(firstCategoryId, ownerId);
        budget.AssociateCategory(secondCategoryId, ownerId);
        budget.Lock(ownerId);

        Assert.Throws<BudgetLockedException>(
            () => budget.ReorderCategories([secondCategoryId, firstCategoryId], ownerId));
    }

}
