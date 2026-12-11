using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Identity;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Features.Account.Update;
using BudgetManager.Application.Features.Bank.Update;
using BudgetManager.Application.Features.Budget.Update;
using BudgetManager.Application.Features.Budget.UpdateAccess;
using BudgetManager.Application.Features.BudgetCategory.Update;
using BudgetManager.Application.Features.User.UpdateProfile;
using BudgetManager.Domain.Enums;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class UpdateInputTests
{
    private readonly CancellationToken token = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("+01234")]
    [InlineData("+1")]
    [InlineData("123456")]
    public async Task Profile_RejectsMalformedInternationalNumbers(string phone)
    {
        var user = new TestCurrentUser();
        var manager = Substitute.For<IUserManager>();
        manager.ExistsAsync(user.RequiredUserId, token).Returns(true);
        var validator = new UpdateUserProfileCommandValidator(manager, user);
        var command = new UpdateUserProfileCommand(user.RequiredUserId, "Doe", "Jane", phone, "fr-FR", null);

        var result = await validator.ValidateAsync(command, token);

        var error = Assert.Single(result.Errors);
        Assert.Equal("PhoneNumberE164", error.PropertyName);
        Assert.Equal(ErrorCodes.UserPhoneNumberInvalid, error.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("06 12 34 56 78")]
    [InlineData("+123456789012345")]
    public async Task Profile_AcceptsOptionalOrNormalizedPhoneAndRequiresBothNames(string? phone)
    {
        var user = new TestCurrentUser();
        var manager = Substitute.For<IUserManager>();
        manager.ExistsAsync(user.RequiredUserId, token).Returns(true);
        var validator = new UpdateUserProfileCommandValidator(manager, user);
        var command = new UpdateUserProfileCommand(user.RequiredUserId, " ", "", phone, "fr-FR", null);

        var result = await validator.ValidateAsync(command, token);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.UserFirstNameRequired && e.ErrorMessage.Contains("required"));
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.UserLastNameRequired && e.ErrorMessage.Contains("required"));
    }

    [Fact]
    public async Task Access_RequiresSharePermissionAndProtectsOwner()
    {
        var budgets = Substitute.For<IBudgetContext>();
        var users = Substitute.For<IUserContext>();
        var command = new UpdateBudgetAccessCommand(Guid.NewGuid(), Guid.NewGuid(), Permission.View);
        budgets.ExistsAsync(command.BudgetId, token).Returns(true);
        users.ExistsAsync(command.UserId, token).Returns(true);
        var validator = new UpdateBudgetAccessCommandValidator(budgets, users, new TestCurrentUser());

        var result = await validator.ValidateAsync(command, token);

        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.BudgetPermissionInvalid && e.PropertyName == "BudgetId");
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.BudgetUserIsOwner && e.PropertyName == "UserId");
        await budgets.Received().HasCurrentUserPermissionAsync(command.BudgetId, Permission.Share, token);
    }

    [Theory]
    [InlineData("", ErrorCodes.BudgetCategoryNameRequired, "required")]
    [InlineData("Food", ErrorCodes.BudgetCategoryNameAlreadyUsed, "already used")]
    public async Task Category_RequiresUniqueNonBlankName(string name, string code, string diagnostic)
    {
        var context = Substitute.For<IBudgetCategoryContext>();
        var id = Guid.NewGuid();
        context.ExistsAsync(id, token).Returns(true);
        var validator = new UpdateBudgetCategoryValidator(context, Substitute.For<IBudgetCategoryRepository>());

        var result = await validator.ValidateAsync(new UpdateBudgetCategoryCommand(id, name, null), token);

        var error = Assert.Single(result.Errors);
        Assert.Equal(code, error.ErrorCode);
        Assert.Contains(diagnostic, error.ErrorMessage);
    }

    [Fact]
    public async Task Account_RequiresIdentifier()
    {
        var context = Substitute.For<IAccountContext>();
        var repository = Substitute.For<IAccountRepository>();
        var validator = new UpdateAccountCommandValidator(context, repository);

        var result = await validator.ValidateAsync(new UpdateAccountCommand(Guid.Empty, "Name"), token);

        Assert.Contains(result.Errors, e => e.PropertyName == "Id" && e.ErrorCode == ErrorCodes.AccountIdRequired);
        await context.DidNotReceive().ExistsAsync(Guid.Empty, token);
    }

    [Fact]
    public async Task Bank_RequiresIdentifierAndBic()
    {
        var context = Substitute.For<IBankContext>();
        var repository = Substitute.For<IBankRepository>();
        var validator = new UpdateBankCommandValidator(context, repository);

        var result = await validator.ValidateAsync(new UpdateBankCommand(Guid.Empty, "Name", ""), token);

        Assert.Contains(result.Errors, e => e.PropertyName == "Id" && e.ErrorCode == ErrorCodes.BankIdRequired);
        Assert.Contains(result.Errors, e => e.PropertyName == "Bic" && e.ErrorCode == ErrorCodes.BankBicRequired);
        await context.DidNotReceive().ExistsAsync(Guid.Empty, token);
    }

    [Fact]
    public async Task Budget_RequiresIdentifier()
    {
        var context = Substitute.For<IBudgetContext>();
        var repository = Substitute.For<IBudgetRepository>();
        var validator = new UpdateBudgetCommandValidator(repository, context);

        var result = await validator.ValidateAsync(new UpdateBudgetCommand(Guid.Empty, "Name"), token);

        Assert.Contains(result.Errors, e => e.PropertyName == "Id" && e.ErrorCode == ErrorCodes.BudgetIdRequired);
        await context.DidNotReceive().ExistsAsync(Guid.Empty, token);
    }

    [Fact]
    public async Task BudgetCategory_RequiresIdentifier()
    {
        var context = Substitute.For<IBudgetCategoryContext>();
        var repository = Substitute.For<IBudgetCategoryRepository>();
        var validator = new UpdateBudgetCategoryValidator(context, repository);

        var result = await validator.ValidateAsync(new UpdateBudgetCategoryCommand(Guid.Empty, "Name", null), token);

        Assert.Contains(result.Errors, e => e.PropertyName == "Id" && e.ErrorCode == ErrorCodes.BudgetCategoryIdRequired);
        await context.DidNotReceive().ExistsAsync(Guid.Empty, token);
    }
}
