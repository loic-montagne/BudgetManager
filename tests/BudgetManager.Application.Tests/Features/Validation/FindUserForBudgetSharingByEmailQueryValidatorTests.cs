using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Features.User.FindForBudgetSharing;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class FindUserForBudgetSharingByEmailQueryValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_WhenEmailIsMissing_ReturnsRequiredError(string? email)
    {
        var validator = new FindUserForBudgetSharingByEmailQueryValidator();

        var result = await validator.ValidateAsync(
            new FindUserForBudgetSharingByEmailQuery(email!),
            TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error => error.ErrorCode == ErrorCodes.UserEmailRequired);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("person@")]
    public async Task ValidateAsync_WhenEmailIsInvalid_ReturnsInvalidError(string email)
    {
        var validator = new FindUserForBudgetSharingByEmailQueryValidator();

        var result = await validator.ValidateAsync(
            new FindUserForBudgetSharingByEmailQuery(email),
            TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error => error.ErrorCode == ErrorCodes.UserEmailInvalid);
    }

    [Fact]
    public async Task ValidateAsync_WhenEmailIsValid_Succeeds()
    {
        var validator = new FindUserForBudgetSharingByEmailQueryValidator();

        var result = await validator.ValidateAsync(
            new FindUserForBudgetSharingByEmailQuery("person@example.test"),
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
    }
}
