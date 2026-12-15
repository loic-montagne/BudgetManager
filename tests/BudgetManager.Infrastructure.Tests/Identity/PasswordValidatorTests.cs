using BudgetManager.Application.Features.User.Common;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class PasswordValidatorTests
{
    [Fact]
    public async Task ValidateAsync_PassesTheProposedUserToIdentityAndPreservesTheRejection()
    {
        using var users = IdentityManagerSubstitute.Create();
        var identityValidator = Substitute.For<IPasswordValidator<ApplicationUser>>();
        var profile = new UserProfileData("Martin", "Alex", "+33612345678", "fr-FR", "dark");
        const string email = "alex@example.test";
        const string password = "sample";
        ApplicationUser? proposedUser = null;
        identityValidator.ValidateAsync(users, Arg.Do<ApplicationUser>(user => proposedUser = user), password)
            .Returns(IdentityResult.Failed(new IdentityError { Code = "PasswordTooShort", Description = "The password is too short." }));
        var validator = new PasswordValidator(users, identityValidator);

        var result = await validator.ValidateAsync(email, profile, password, TestContext.Current.CancellationToken);

        Assert.NotNull(proposedUser);
        Assert.NotEqual(Guid.Empty, proposedUser.Id);
        Assert.Equal((email, email, profile.LastName, profile.FirstName, profile.PhoneNumberE164, profile.PreferredCulture, profile.PreferredTheme),
            (proposedUser.Email, proposedUser.UserName, proposedUser.LastName, proposedUser.FirstName, proposedUser.PhoneNumber,
                proposedUser.PreferredCulture, proposedUser.PreferredTheme));
        Assert.Equal(("PasswordTooShort", "The password is too short."), Assert.Single(result.Errors));
    }
}
