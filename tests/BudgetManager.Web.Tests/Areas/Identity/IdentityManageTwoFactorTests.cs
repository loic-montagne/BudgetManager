using BudgetManager.Infrastructure.Identity;
using BudgetManager.Web.Areas.Identity.Pages.Account.Manage;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Areas.Identity;

public sealed class IdentityManageTwoFactorTests
{
    [Fact]
    public async Task ResetAuthenticator_OpeningConfirmation_DoesNotInvalidateCurrentKey()
    {
        var manager = IdentityTestFactory.UserManager();
        var signIn = IdentityTestFactory.SignInManager(manager);
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(IdentityTestFactory.User());
        var model = IdentityTestFactory.Attach(new ResetAuthenticatorModel(
            manager, signIn, Substitute.For<ILogger<ResetAuthenticatorModel>>(), IdentityTestFactory.Localizer()));

        Assert.IsType<PageResult>(await model.OnGet());

        await manager.DidNotReceiveWithAnyArgs().SetTwoFactorEnabledAsync(default!, false);
        await manager.DidNotReceiveWithAnyArgs().ResetAuthenticatorKeyAsync(default!);
        await signIn.DidNotReceiveWithAnyArgs().RefreshSignInAsync(default!);
    }

    [Fact]
    public async Task Disable2fa_WhenUserDisappears_ReturnsNotFoundWithoutChanges()
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, Substitute.For<ILogger<Disable2faModel>>(), IdentityTestFactory.Localizer()));

        var result = await model.OnPostAsync();

        Assert.Equal("Error.UserNotFound", Assert.IsType<NotFoundObjectResult>(result).Value);
        await manager.DidNotReceiveWithAnyArgs().SetTwoFactorEnabledAsync(default!, false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResetAuthenticator_WhenUserDisappears_ReturnsNotFoundWithoutChanges(bool post)
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var signIn = IdentityTestFactory.SignInManager(manager);
        var model = IdentityTestFactory.Attach(new ResetAuthenticatorModel(
            manager, signIn, Substitute.For<ILogger<ResetAuthenticatorModel>>(), IdentityTestFactory.Localizer()));

        var result = post ? await model.OnPostAsync() : await model.OnGet();

        Assert.Equal("Error.UserNotFound", Assert.IsType<NotFoundObjectResult>(result).Value);
        await manager.DidNotReceiveWithAnyArgs().ResetAuthenticatorKeyAsync(default!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GenerateRecoveryCodes_WhenUserDisappears_ReturnsNotFoundWithoutChanges(bool post)
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new GenerateRecoveryCodesModel(
            manager, Substitute.For<ILogger<GenerateRecoveryCodesModel>>(), IdentityTestFactory.Localizer()));

        var result = post ? await model.OnPostAsync() : await model.OnGetAsync();

        Assert.Equal("Error.UserNotFound", Assert.IsType<NotFoundObjectResult>(result).Value);
        await manager.DidNotReceiveWithAnyArgs().GenerateNewTwoFactorRecoveryCodesAsync(default!, 10);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwoFactorAuthentication_WhenUserDisappears_ReturnsNotFoundWithoutChanges(bool post)
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var signIn = IdentityTestFactory.SignInManager(manager);
        var model = IdentityTestFactory.Attach(new TwoFactorAuthenticationModel(
            manager, signIn, Substitute.For<ILogger<TwoFactorAuthenticationModel>>(), IdentityTestFactory.Localizer()));

        var result = post ? await model.OnPostAsync() : await model.OnGetAsync();

        Assert.Equal("Error.UserNotFound", Assert.IsType<NotFoundObjectResult>(result).Value);
        await signIn.DidNotReceive().ForgetTwoFactorClientAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnableAuthenticator_WhenUserDisappears_ReturnsNotFoundWithoutChanges(bool post)
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new EnableAuthenticatorModel(
            manager, Substitute.For<ILogger<EnableAuthenticatorModel>>(), System.Text.Encodings.Web.UrlEncoder.Default, IdentityTestFactory.Localizer()));

        var result = post ? await model.OnPostAsync() : await model.OnGetAsync();

        Assert.Equal("Error.UserNotFound", Assert.IsType<NotFoundObjectResult>(result).Value);
        await manager.DidNotReceiveWithAnyArgs().VerifyTwoFactorTokenAsync(default!, default!, default!);
    }

    [Fact]
    public async Task Disable2fa_FailedUpdate_DoesNotReportSuccess()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.SetTwoFactorEnabledAsync(user, false).Returns(IdentityResult.Failed(new IdentityError()));
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, Substitute.For<ILogger<Disable2faModel>>(), IdentityTestFactory.Localizer()));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => model.OnPostAsync());

        Assert.Equal("Unexpected error occurred disabling 2FA.", error.Message);
        Assert.Null(model.StatusMessage);
    }

    [Fact]
    public async Task GenerateRecoveryCodes_WhenDisabledAfterLoadingForm_RejectsPost()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetTwoFactorEnabledAsync(user).Returns(true, false);
        var model = IdentityTestFactory.Attach(new GenerateRecoveryCodesModel(
            manager, Substitute.For<ILogger<GenerateRecoveryCodesModel>>(), IdentityTestFactory.Localizer()));
        Assert.IsType<PageResult>(await model.OnGetAsync());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => model.OnPostAsync());

        Assert.Equal("Cannot generate recovery codes for user as they do not have 2FA enabled.", error.Message);
        await manager.DidNotReceiveWithAnyArgs().GenerateNewTwoFactorRecoveryCodesAsync(default!, 10);
        Assert.Null(model.RecoveryCodes);
    }

    [Fact]
    public async Task Disable2fa_ConfirmationPage_DoesNotDisableUntilPosted()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetTwoFactorEnabledAsync(user).Returns(true);
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, Substitute.For<ILogger<Disable2faModel>>(), IdentityTestFactory.Localizer()));

        Assert.IsType<PageResult>(await model.OnGet());

        await manager.DidNotReceiveWithAnyArgs().SetTwoFactorEnabledAsync(default!, false);
    }

    [Fact]
    public void ShowRecoveryCodes_WithoutCodes_Redirects()
    {
        var model = new ShowRecoveryCodesModel();

        var result = Assert.IsType<RedirectToPageResult>(model.OnGet());

        Assert.Equal("./TwoFactorAuthentication", result.PageName);
    }

    [Fact]
    public void ShowRecoveryCodes_WithCodes_ReturnsPage()
    {
        var model = new ShowRecoveryCodesModel { RecoveryCodes = ["one"] };

        Assert.IsType<PageResult>(model.OnGet());
    }

    [Fact]
    public async Task Disable2fa_OnGetWithoutUser_ReturnsNotFound()
    {
        var manager = IdentityTestFactory.UserManager();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, Substitute.For<ILogger<Disable2faModel>>(), IdentityTestFactory.Localizer()));

        var result = Assert.IsType<NotFoundObjectResult>(await model.OnGet());

        Assert.Equal("Error.UserNotFound", result.Value);
    }

    [Fact]
    public async Task Disable2fa_OnGetWhenAlreadyDisabled_Throws()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetTwoFactorEnabledAsync(user).Returns(false);
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, Substitute.For<ILogger<Disable2faModel>>(), IdentityTestFactory.Localizer()));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => model.OnGet());

        Assert.Equal("Cannot disable 2FA for user as it's not currently enabled.", error.Message);
    }

    [Fact]
    public async Task Disable2fa_OnPostWhenSuccessful_Redirects()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetUserId(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user.Id.ToString());
        manager.SetTwoFactorEnabledAsync(user, false).Returns(IdentityResult.Success);
        var localizer = IdentityTestFactory.Localizer();
        localizer["Message.TwoFactorDisabled"].Returns(new LocalizedString("Message.TwoFactorDisabled", "Disabled"));
        var logger = Substitute.For<ILogger<Disable2faModel>>();
        var model = IdentityTestFactory.Attach(new Disable2faModel(
            manager, logger, localizer));

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./TwoFactorAuthentication", result.PageName);
        Assert.Equal("Disabled", model.StatusMessage);
        IdentityTestFactory.AssertLog(logger, LogLevel.Information, $"User with ID '{user.Id}' has disabled 2fa.");
    }

    [Fact]
    public async Task GenerateRecoveryCodes_OnGetWhen2faDisabled_Throws()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetTwoFactorEnabledAsync(user).Returns(false);
        var model = IdentityTestFactory.Attach(new GenerateRecoveryCodesModel(
            manager, Substitute.For<ILogger<GenerateRecoveryCodesModel>>(), IdentityTestFactory.Localizer()));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => model.OnGetAsync());

        Assert.Equal("Cannot generate recovery codes for user because they do not have 2FA enabled.", error.Message);
    }

    [Fact]
    public async Task GenerateRecoveryCodes_OnPostGeneratesTenCodes()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetTwoFactorEnabledAsync(user).Returns(true);
        manager.GetUserIdAsync(user).Returns(user.Id.ToString());
        manager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10)
            .Returns(new[] { "one", "two" });
        var localizer = IdentityTestFactory.Localizer();
        localizer["Message.RecoveryCodesGenerated"].Returns(new LocalizedString("Message.RecoveryCodesGenerated", "Generated"));
        var logger = Substitute.For<ILogger<GenerateRecoveryCodesModel>>();
        var model = IdentityTestFactory.Attach(new GenerateRecoveryCodesModel(
            manager, logger, localizer));

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ShowRecoveryCodes", result.PageName);
        Assert.Equal(new[] { "one", "two" }, model.RecoveryCodes);
        Assert.Equal("Generated", model.StatusMessage);
        await manager.Received(1).GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        IdentityTestFactory.AssertLog(logger, LogLevel.Information, $"User with ID '{user.Id}' has generated new 2FA recovery codes.");
    }

    [Fact]
    public async Task ResetAuthenticator_OnPostResets2faAndRefreshesSignIn()
    {
        var manager = IdentityTestFactory.UserManager();
        var signIn = IdentityTestFactory.SignInManager(manager);
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetUserIdAsync(user).Returns(user.Id.ToString());
        var localizer = IdentityTestFactory.Localizer();
        localizer["Message.AuthenticatorReset"].Returns(new LocalizedString("Message.AuthenticatorReset", "Reset"));
        var logger = Substitute.For<ILogger<ResetAuthenticatorModel>>();
        var model = IdentityTestFactory.Attach(new ResetAuthenticatorModel(
            manager, signIn, logger, localizer));

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./EnableAuthenticator", result.PageName);
        Assert.Equal("Reset", model.StatusMessage);
        await manager.Received(1).SetTwoFactorEnabledAsync(user, false);
        await manager.Received(1).ResetAuthenticatorKeyAsync(user);
        await signIn.Received(1).RefreshSignInAsync(user);
        IdentityTestFactory.AssertLog(logger, LogLevel.Information, $"User with ID '{user.Id}' has reset their authentication app key.");
    }

    [Fact]
    public async Task TwoFactorAuthentication_OnGetLoadsState()
    {
        var manager = IdentityTestFactory.UserManager();
        var signIn = IdentityTestFactory.SignInManager(manager);
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        manager.GetAuthenticatorKeyAsync(user).Returns("key");
        manager.GetTwoFactorEnabledAsync(user).Returns(true);
        manager.CountRecoveryCodesAsync(user).Returns(4);
        signIn.IsTwoFactorClientRememberedAsync(user).Returns(true);
        var model = IdentityTestFactory.Attach(new TwoFactorAuthenticationModel(
            manager, signIn, Substitute.For<ILogger<TwoFactorAuthenticationModel>>(), IdentityTestFactory.Localizer()));

        Assert.IsType<PageResult>(await model.OnGetAsync());
        Assert.True(model.HasAuthenticator);
        Assert.True(model.Is2faEnabled);
        Assert.True(model.IsMachineRemembered);
        Assert.Equal(4, model.RecoveryCodesLeft);
    }

    [Fact]
    public async Task TwoFactorAuthentication_OnPostForgetsBrowser()
    {
        var manager = IdentityTestFactory.UserManager();
        var signIn = IdentityTestFactory.SignInManager(manager);
        var user = IdentityTestFactory.User();
        manager.GetUserAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal>()).Returns(user);
        var localizer = IdentityTestFactory.Localizer();
        localizer["Message.BrowserForgotten"].Returns(new LocalizedString("Message.BrowserForgotten", "Forgotten"));
        var model = IdentityTestFactory.Attach(new TwoFactorAuthenticationModel(
            manager, signIn, Substitute.For<ILogger<TwoFactorAuthenticationModel>>(), localizer));

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Null(result.PageName);
        Assert.Equal("Forgotten", model.StatusMessage);
        await signIn.Received(1).ForgetTwoFactorClientAsync();
    }
}
