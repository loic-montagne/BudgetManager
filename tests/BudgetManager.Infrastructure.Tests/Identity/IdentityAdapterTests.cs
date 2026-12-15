using System.Text;
using BudgetManager.Application.Abstractions.Api;
using BudgetManager.Application.Common;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using InfrastructureUserManager = BudgetManager.Infrastructure.Identity.UserManager;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class IdentityAdapterTests
{
    [Fact]
    public async Task GenerateActivationUrl_EncodesTokenAndPreservesRouteValues()
    {
        const string page = "/Account/ActivateAccount";
        const string expectedUrl = "https://budget.example.test/activate";
        const string token = "jeton-é+/=";
        using var users = IdentityManagerSubstitute.Create();
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        users.GenerateEmailConfirmationTokenAsync(user).Returns(token);
        var urls = Substitute.For<IApplicationUrlBuilder>();
        urls.GetPageUrl(page, Arg.Any<RouteValueDictionary>()).Returns(expectedUrl);
        var generator = new ActivationUrlGenerator(users, urls);

        var url = await generator.Generate(
            user.Id, page,
            new { area = "Identity", returnUrl = "/budget", activationCode = "stale" },
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedUrl, url);
        var call = Assert.Single(urls.ReceivedCalls());
        var values = Assert.IsType<RouteValueDictionary>(call.GetArguments()[1]);
        Assert.Equal("Identity", values["area"]);
        Assert.Equal("/budget", values["returnUrl"]);
        var encoded = Assert.IsType<string>(values["activationCode"]);
        Assert.Matches("^[A-Za-z0-9_-]+$", encoded);
        Assert.Equal(token, Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded)));
    }

    [Fact]
    public async Task GenerateActivationUrl_WhenUserIsMissing_RejectsRequestBeforeBuildingLink()
    {
        using var users = IdentityManagerSubstitute.Create();
        var userId = Guid.NewGuid();
        users.FindByIdAsync(userId.ToString()).Returns((ApplicationUser?)null);
        var urls = Substitute.For<IApplicationUrlBuilder>();
        var generator = new ActivationUrlGenerator(users, urls);

        var exception = await Assert.ThrowsAsync<NullReferenceException>(() =>
            generator.Generate(userId, "/Account/ActivateAccount", null, TestContext.Current.CancellationToken));

        Assert.Contains("User", exception.Message, StringComparison.OrdinalIgnoreCase);
        await users.DidNotReceive().GenerateEmailConfirmationTokenAsync(Arg.Any<ApplicationUser>());
        Assert.Empty(urls.ReceivedCalls());
    }

    [Fact]
    public async Task ChangeEmail_WhenUserExists_ReturnsTokenForRequestedAddress()
    {
        const string email = "new-address@example.test";
        const string token = "email-change-token";
        using var users = IdentityManagerSubstitute.Create();
        await using var context = CreateContext();
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "current@example.test" };
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        users.GenerateChangeEmailTokenAsync(user, email).Returns(token);
        var manager = new InfrastructureUserManager(context, users, null!);

        var result = await manager.ChangeEmailAsync(user.Id, email, TestContext.Current.CancellationToken);

        Assert.Equal(token, result);
        await users.Received(1).GenerateChangeEmailTokenAsync(user, email);
        Assert.Equal("current@example.test", user.Email);
    }

    [Fact]
    public async Task ChangeEmail_WhenUserIsMissing_DoesNotGenerateToken()
    {
        using var users = IdentityManagerSubstitute.Create();
        await using var context = CreateContext();
        var userId = Guid.NewGuid();
        users.FindByIdAsync(userId.ToString()).Returns((ApplicationUser?)null);
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.ChangeEmailAsync(userId, "new-address@example.test", TestContext.Current.CancellationToken));

        Assert.Contains(userId.ToString(), error.Message);
        await users.DidNotReceive().GenerateChangeEmailTokenAsync(
            Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task EmailExists_ExcludesOnlyTheSpecifiedUser(bool excludeCurrentUser, bool emailExists)
    {
        const string email = "current@example.test";
        Guid? excludedId = excludeCurrentUser ? Guid.NewGuid() : null;
        var commands = new InterceptedQueries();
        commands.AddScalar(emailExists);
        await using var context = commands.CreateContext();
        var manager = new InfrastructureUserManager(context, null!, null!);

        var exists = await manager.EmailExistsAsync(email, excludedId, TestContext.Current.CancellationToken);

        Assert.Equal(emailExists, exists);
        var query = Assert.Single(commands.Calls);
        Assert.Matches(@"\[Email\] = @\w+", query.Sql);
        Assert.Contains(email, query.Parameters.Values);
        if (excludedId.HasValue)
        {
            Assert.Matches(@"\[Email\] = @\w+ AND \[\w+\]\.\[Id\] <> @\w+", query.Sql);
            Assert.Contains(excludedId.Value, query.Parameters.Values);
        }
        else
        {
            Assert.DoesNotContain("[Id]", query.Sql);
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task IsLastActivatedAdministrator_RequiresTheRequestedUserAndNoOtherActivatedAdministrator(
        bool userIsActivatedAdministrator, bool anotherActivatedAdministrator, bool expected)
    {
        var userId = Guid.NewGuid();
        var administratorRoleId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(administratorRoleId);
        commands.AddScalar(userIsActivatedAdministrator);
        if (userIsActivatedAdministrator)
            commands.AddScalar(anotherActivatedAdministrator);
        await using var context = commands.CreateContext();
        var manager = new InfrastructureUserManager(context, null!, null!);

        var isLast = await manager.IsLastActivatedAdministratorAsync(userId, TestContext.Current.CancellationToken);

        Assert.Equal(expected, isLast);
        Assert.Equal(userIsActivatedAdministrator ? 3 : 2, commands.Calls.Count);
        Assert.Matches(@"\[Name\] = N'" + ApplicationRoles.Administrator + "'", commands.Calls[0].Sql);
        Assert.All(commands.Calls.Skip(1), command =>
        {
            Assert.Contains("INNER JOIN [AspNetUserRoles]", command.Sql);
            Assert.Matches(@"\[EmailConfirmed\] = CAST\(1 AS bit\) AND \[\w+\]\.\[RoleId\] = @\w+", command.Sql);
            Assert.Contains(administratorRoleId, command.Parameters.Values);
            Assert.Contains(userId, command.Parameters.Values);
        });
        Assert.Matches(@"\[Id\] = @\w+\)", commands.Calls[1].Sql);
        if (userIsActivatedAdministrator)
            Assert.Matches(@"\[Id\] <> @\w+\)", commands.Calls[2].Sql);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData(null)]
    public async Task UpdateUiPreferences_SavesCultureAndTheme(string? preferredTheme)
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        await using var context = saves.CreateContext();
        var user = new ApplicationUser { Id = Guid.NewGuid(), PreferredCulture = "en-US", PreferredTheme = "light" };
        context.Attach(user);
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        var manager = new InfrastructureUserManager(context, users, null!);
        var token = TestContext.Current.CancellationToken;

        await manager.UpdateUiPreferencesAsync(user.Id, "fr-FR", preferredTheme, token);

        Assert.Equal(("fr-FR", preferredTheme), (user.PreferredCulture, user.PreferredTheme));
        var save = Assert.Single(saves.Calls);
        Assert.Equal(token, save.CancellationToken);
        Assert.Equal((user, EntityState.Modified), Assert.Single(save.Entries));
    }

    [Fact]
    public async Task SaveActivationEmail_SavesBothTimestamps()
    {
        var sentOn = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);
        var expiresOn = sentOn.AddHours(1);
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        await using var context = saves.CreateContext();
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        context.Attach(user);
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        var manager = new InfrastructureUserManager(context, users, null!);
        var token = TestContext.Current.CancellationToken;

        await manager.SaveActivationEmailAsync(user.Id, sentOn, expiresOn, token);

        Assert.Equal((sentOn, expiresOn), (user.ActivationEmailSentOn, user.ActivationEmailExpiresOn));
        var save = Assert.Single(saves.Calls);
        Assert.Equal(token, save.CancellationToken);
        Assert.Equal((user, EntityState.Modified), Assert.Single(save.Entries));
    }

    [Theory]
    [InlineData(nameof(InfrastructureUserManager.ActivateAsync))]
    [InlineData(nameof(InfrastructureUserManager.SaveActivationEmailAsync))]
    [InlineData(nameof(InfrastructureUserManager.ConfirmEmailChangeAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateUiPreferencesAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateProfileAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateProfilePictureAsync))]
    [InlineData(nameof(InfrastructureUserManager.DeleteProfilePictureAsync))]
    public async Task IdentityWrite_WhenUserIsMissing_RejectsTheRequestedUserBeforeSaving(string operation)
    {
        using var users = IdentityManagerSubstitute.Create();
        await using var context = CreateContext();
        var id = Guid.NewGuid();
        users.FindByIdAsync(id.ToString()).Returns((ApplicationUser?)null);
        var manager = new InfrastructureUserManager(context, users, null!);
        var cancellation = TestContext.Current.CancellationToken;

        Func<Task> write = operation switch
        {
            nameof(InfrastructureUserManager.ActivateAsync) =>
                () => manager.ActivateAsync(id, "activation-token", "NewPassword!123", cancellation),
            nameof(InfrastructureUserManager.SaveActivationEmailAsync) =>
                () => manager.SaveActivationEmailAsync(id, null, null, cancellation),
            nameof(InfrastructureUserManager.ConfirmEmailChangeAsync) =>
                () => manager.ConfirmEmailChangeAsync(id, "new@example.test", "change-token", cancellation),
            nameof(InfrastructureUserManager.UpdateUiPreferencesAsync) =>
                () => manager.UpdateUiPreferencesAsync(id, "fr-FR", "dark", cancellation),
            nameof(InfrastructureUserManager.UpdateProfileAsync) =>
                () => manager.UpdateProfileAsync(id, new UserProfileData("Martin", "Alex", null, "fr-FR", null), cancellation),
            nameof(InfrastructureUserManager.UpdateProfilePictureAsync) =>
                () => manager.UpdateProfilePictureAsync(id, new UserProfilePicture([1], "image/png"), cancellation),
            nameof(InfrastructureUserManager.DeleteProfilePictureAsync) =>
                () => manager.DeleteProfilePictureAsync(id, cancellation),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(write);

        Assert.Contains(id.ToString(), error.Message);
        await users.Received(1).FindByIdAsync(id.ToString());
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
        return new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
    }
}
