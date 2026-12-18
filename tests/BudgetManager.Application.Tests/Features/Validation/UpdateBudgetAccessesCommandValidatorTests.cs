using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Features.Budget.UpdateAccesses;
using BudgetManager.Application.Features.User.GetById;
using BudgetManager.Domain.Enums;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class UpdateBudgetAccessesCommandValidatorTests
{
    [Theory]
    [InlineData(Permission.Edit)]
    [InlineData(Permission.Share)]
    [InlineData(Permission.Lock)]
    public async Task ValidateAsync_WhenAccessPermissionsDoNotIncludeView_ReturnsValidationError(Permission permissions)
    {
        var (validator, command) = CreateValidator(permissions, emailConfirmed: true);

        var result = await validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == "Accesses[0].Permissions"
            && error.ErrorCode == ErrorCodes.BudgetPermissionsInvalid);
    }

    [Fact]
    public async Task ValidateAsync_WhenRecipientEmailIsNotConfirmed_ReturnsValidationError()
    {
        var (validator, command) = CreateValidator(Permission.View, emailConfirmed: false);

        var result = await validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error => error.ErrorCode == ErrorCodes.UserEmailNotConfirmed);
    }

    [Fact]
    public async Task ValidateAsync_WhenRemovingAccessForUnconfirmedUser_Succeeds()
    {
        var (validator, command) = CreateValidator(Permission.None, emailConfirmed: false);

        var result = await validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ValidateAsync_WhenConfirmedRecipientHasViewPermission_Succeeds()
    {
        var (validator, command) = CreateValidator(Permission.View | Permission.Edit, emailConfirmed: true);

        var result = await validator.ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
    }

    private static (UpdateBudgetAccessesCommandValidator Validator, UpdateBudgetAccessesCommand Command)
        CreateValidator(Permission permissions, bool emailConfirmed)
    {
        var budgetContext = Substitute.For<IBudgetContext>();
        var userContext = Substitute.For<IUserContext>();
        var budgetId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var cancellationToken = TestContext.Current.CancellationToken;

        budgetContext.ExistsAsync(budgetId, cancellationToken).Returns(true);
        budgetContext.HasCurrentUserPermissionAsync(budgetId, Permission.Share, cancellationToken).Returns(true);
        userContext.ExistsAsync(userId, cancellationToken).Returns(true);
        userContext.GetAsync(userId, cancellationToken).Returns(new UserDto(
            userId,
            "recipient@example.test",
            "Recipient",
            "User",
            "recipient@example.test",
            emailConfirmed,
            "en-US",
            null,
            null,
            null));

        return (
            new UpdateBudgetAccessesCommandValidator(budgetContext, userContext),
            new UpdateBudgetAccessesCommand(budgetId, [new BudgetAccessUpdate(userId, permissions)]));
    }
}
