using BudgetManager.Application.Abstractions.Identity;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Extensions;
using BudgetManager.Application.Features.User.ConfirmEmailChange;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class ValidationMessageTests
{
    [Fact]
    public void EditDeniedForCurrentUser_DistinguishesPermissionFailureFromLockedBudget()
    {
        var denied = BudgetEditableStatus.NotAuthorized.GetBudgetEditableStatusError();
        var locked = BudgetEditableStatus.Locked.GetBudgetEditableStatusError();

        Assert.Equal(ErrorCodes.BudgetPermissionInvalid, denied.code);
        Assert.StartsWith("Current user", denied.message);
        Assert.Equal(ErrorCodes.BudgetIsLocked, locked.code);
    }

    [Fact]
    public void PermissionDenials_ForAnotherUser_IdentifyTheAffectedUserAndRequiredPermission()
    {
        var edit = BudgetEditableStatus.NotAuthorized.GetBudgetEditableStatusError(currentUser: false);
        var lockError = BudgetLockableStatus.NotAuthorized.GetBudgetLockableStatusError(currentUser: false);
        var unlock = BudgetUnlockableStatus.NotAuthorized.GetBudgetUnlockableStatusError(currentUser: false);

        Assert.Equal(ErrorCodes.BudgetPermissionInvalid, edit.code);
        Assert.Equal("User does not have permission 'Edit' on budget.", edit.message);
        Assert.Equal(ErrorCodes.BudgetPermissionInvalid, lockError.code);
        Assert.Equal("User does not have permission 'Lock' on budget.", lockError.message);
        Assert.Equal(lockError, unlock);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task ConfirmEmailChange_MissingAddress_ReturnsRequiredErrorWithoutCheckingUniqueness(string? email)
    {
        var manager = Substitute.For<IUserManager>();
        var token = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        manager.ExistsAsync(id, token).Returns(true);
        var validator = new ConfirmEmailChangeUserCommandValidator(manager);

        var result = await validator.ValidateAsync(new ConfirmEmailChangeUserCommand(id, email!, "token"), token);

        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorCodes.UserEmailRequired, error.ErrorCode);
        Assert.Contains("required", error.ErrorMessage);
        Assert.Equal(nameof(ConfirmEmailChangeUserCommand.NormalizedEmail), error.PropertyName);
        await manager.DidNotReceiveWithAnyArgs().EmailExistsAsync(default!, default, token);
    }

    [Fact]
    public async Task ConfirmEmailChange_RejectsSingleUnsupportedCharacterBeforeUniquenessCheck()
    {
        var manager = Substitute.For<IUserManager>();
        var token = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        manager.ExistsAsync(id, token).Returns(true);
        var validator = new ConfirmEmailChangeUserCommandValidator(manager);

        var result = await validator.ValidateAsync(new ConfirmEmailChangeUserCommand(id, "a!b@example.test", "token"), token);

        Assert.Equal(ErrorCodes.UserEmailInvalidCharacters, Assert.Single(result.Errors).ErrorCode);
        await manager.DidNotReceiveWithAnyArgs().EmailExistsAsync(default!, default, token);
    }
}
