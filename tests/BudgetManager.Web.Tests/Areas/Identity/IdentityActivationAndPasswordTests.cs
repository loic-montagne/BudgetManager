using BudgetManager.Application.Abstractions.Api;
using BudgetManager.Application.Abstractions.Email;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Email;
using BudgetManager.Application.Email.Templates;
using BudgetManager.Application.Features.User.Activate;
using BudgetManager.Application.Features.User.SendActivationEmail;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Web.Areas.Identity.Pages.Account;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Areas.Identity;

public sealed class IdentityActivationAndPasswordTests
{
    [Fact]
    public async Task ConfirmEmail_MalformedTokenForKnownUser_DoesNotConfirm()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByIdAsync(user.Id.ToString()).Returns(user);
        var model = IdentityTestFactory.Attach(new ConfirmEmailModel(manager, IdentityTestFactory.Localizer()));

        Assert.IsType<PageResult>(await model.OnGetAsync(user.Id.ToString(), "%%%"));

        Assert.Equal("Message.EmailConfirmationError", model.StatusMessage);
        await manager.DidNotReceiveWithAnyArgs().ConfirmEmailAsync(default!, default!);
    }

    [Theory]
    [InlineData(true, "Message.EmailConfirmed")]
    [InlineData(false, "Message.EmailConfirmationError")]
    public async Task ConfirmEmail_ReportsTheResultOfConfirmingTheDecodedToken(bool accepted, string expectedMessage)
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByIdAsync(user.Id.ToString()).Returns(user);
        manager.ConfirmEmailAsync(user, "test-token").Returns(accepted ? IdentityResult.Success : IdentityResult.Failed(new IdentityError()));
        var model = IdentityTestFactory.Attach(new ConfirmEmailModel(manager, IdentityTestFactory.Localizer()));

        var result = await model.OnGetAsync(user.Id.ToString(), "dGVzdC10b2tlbg");

        Assert.IsType<PageResult>(result);
        Assert.Equal(expectedMessage, model.StatusMessage);
        await manager.Received(1).ConfirmEmailAsync(user, "test-token");
    }

    [Fact]
    public async Task ForgotPassword_ConfirmedUser_ReceivesEncodedTokenThroughPublicLink()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(true);
        manager.GeneratePasswordResetTokenAsync(user).Returns("a+/b=");
        var urls = Substitute.For<IApplicationUrlBuilder>();
        const string url = "https://example.test/Identity/Account/ResetPassword?code=YSsvYj0";
        urls.GetPageUrl("/Account/ResetPassword", Arg.Any<object>()).Returns(url);
        var sender = Substitute.For<ITemplatedEmailSender>();
        var model = IdentityTestFactory.Attach(new ForgotPasswordModel(manager, sender, IdentityTestFactory.Localizer(), urls));
        model.Input = new ForgotPasswordModel.InputModel { Email = user.Email! };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ForgotPasswordConfirmation", result.PageName);
        var values = new Microsoft.AspNetCore.Routing.RouteValueDictionary(Assert.Single(urls.ReceivedCalls()).GetArguments()[1]);
        Assert.Equal("Identity", values["area"]);
        Assert.Equal("YSsvYj0", values["code"]);
        await sender.Received(1).SendAsync(
            Arg.Is<TemplatedEmailMessage>(message => message.To.Single().Address == user.Email),
            new PasswordResetEmailModel(user.FirstName, url), Arg.Any<System.Globalization.CultureInfo>(),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResetPassword_RejectedToken_ShowsIdentityErrorAndKeepsForm()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.ResetPasswordAsync(user, "expired", "NewPassword!234")
            .Returns(IdentityResult.Failed(new IdentityError { Description = "Expired link" }));
        var model = IdentityTestFactory.Attach(new ResetPasswordModel(manager, IdentityTestFactory.Localizer()));
        model.Input = new ResetPasswordModel.InputModel { Email = user.Email!, Code = "expired", Password = "NewPassword!234" };

        Assert.IsType<PageResult>(await model.OnPostAsync());

        Assert.Equal("Expired link", Assert.Single(model.ModelState[string.Empty]!.Errors).ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("***")]
    public void ResetPassword_WithMissingOrMalformedCode_ReturnsLocalizedError(string? code)
    {
        var model = new ResetPasswordModel(IdentityTestFactory.UserManager(), IdentityTestFactory.Localizer());

        var result = Assert.IsType<BadRequestObjectResult>(model.OnGet(code!));

        Assert.Equal("Error.PasswordResetCodeRequired", result.Value);
    }

    [Fact]
    public async Task ResetPassword_WhenAccepted_RedirectsToConfirmation()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.ResetPasswordAsync(user, "test-token", "TestPassword!234").Returns(IdentityResult.Success);
        var model = IdentityTestFactory.Attach(new ResetPasswordModel(manager, IdentityTestFactory.Localizer()));
        model.Input = new ResetPasswordModel.InputModel
        {
            Email = user.Email!, Code = "test-token", Password = "TestPassword!234", ConfirmPassword = "TestPassword!234"
        };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ResetPasswordConfirmation", result.PageName);
    }

    [Fact]
    public async Task ResendConfirmation_ConfirmedUser_ReturnsPublicMessageWithoutSending()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(true);
        var sender = Substitute.For<ISender>();
        var model = IdentityTestFactory.Attach(new ResendEmailConfirmationModel(
            sender, manager, IdentityTestFactory.Localizer(),
            Substitute.For<Microsoft.Extensions.Options.IOptions<BudgetManager.Infrastructure.Configuration.IdentityTokenOptions>>()));
        model.Input = new ResendEmailConfirmationModel.InputModel { Email = user.Email! };

        Assert.IsType<PageResult>(await model.OnPostAsync());

        Assert.Equal("Message.AccountActivationEmailSent", model.StatusMessage);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Fact]
    public async Task ResendConfirmation_PendingUser_RequestsAConfirmationLinkAndShowsPublicMessage()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(false);
        var sender = Substitute.For<ISender>();
        var localizer = IdentityTestFactory.Localizer();
        localizer["Email.ActivateAccount.Subject"].Returns(new LocalizedString("Email.ActivateAccount.Subject", "Activate your account"));
        var options = Options.Create(new IdentityTokenOptions
        {
            AccountActivationLifetime = TimeSpan.FromDays(7),
            EmailChangeLifetime = TimeSpan.FromDays(1),
            PasswordResetLifetime = TimeSpan.FromHours(1)
        });
        var model = IdentityTestFactory.Attach(new ResendEmailConfirmationModel(sender, manager, localizer, options));
        model.Input = new ResendEmailConfirmationModel.InputModel { Email = user.Email! };

        var result = await model.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal("Message.AccountActivationEmailSent", model.StatusMessage);
        var arguments = Assert.Single(sender.ReceivedCalls()).GetArguments();
        var command = Assert.IsType<SendUserActivationEmailCommand>(arguments[0]);
        Assert.Equal(user.Id, command.Id);
        Assert.Equal("/Account/ActivateAccount", command.ActivationPageName);
        Assert.Equal("Identity", new RouteValueDictionary(command.RouteValues)["area"]);
        Assert.Equal(TimeSpan.FromDays(7), command.TokenLifetime);
        Assert.Equal("Activate your account", command.Subject);
        Assert.Equal(TestContext.Current.CancellationToken, arguments[1]);
    }

    [Fact]
    public void ActivateAccount_WithoutActivationCode_ReturnsLocalizedError()
    {
        var model = new ActivateAccountModel(IdentityTestFactory.UserManager(), Substitute.For<ISender>(),
            IdentityTestFactory.Localizer(), Substitute.For<IBusinessErrorLocalizer>());

        var result = Assert.IsType<BadRequestObjectResult>(model.OnGet());

        Assert.Equal("Error.ActivationCodeRequired", result.Value);
    }

    [Fact]
    public async Task ActivateAccount_WhenAccepted_RedirectsToConfirmation()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        var sender = Substitute.For<ISender>();
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(manager, sender, IdentityTestFactory.Localizer(),
            Substitute.For<IBusinessErrorLocalizer>()));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = user.Email!, ActivationCode = "test-token", Password = "TestPassword!234", ConfirmPassword = "TestPassword!234"
        };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ActivateAccountConfirmation", result.PageName);
        await sender.Received(1).Send(new ActivateUserCommand(user.Id, "test-token", "TestPassword!234", "TestPassword!234"),
            TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("The activation request expired", true)]
    [InlineData(" ", false)]
    public async Task ActivateAccount_DisplaysOnlyMeaningfulGeneralErrors(string localizedMessage, bool showsError)
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        var sender = Substitute.For<ISender>();
        var errors = Substitute.For<IBusinessErrorLocalizer>();
        var error = new ValidationError(string.Empty, "Activation failed", "User.Invalid");
        errors.Localize(error).Returns(localizedMessage);
        sender.Send(Arg.Any<ActivateUserCommand>(), TestContext.Current.CancellationToken)
            .Returns(Task.FromException(new BadRequestException("Invalid activation", [error])));
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(manager, sender, IdentityTestFactory.Localizer(), errors));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = user.Email!, ActivationCode = "test-token", Password = "TestPassword!234", ConfirmPassword = "TestPassword!234"
        };

        var result = await model.OnPostAsync();

        Assert.IsType<PageResult>(result);
        if (showsError)
            Assert.Equal(localizedMessage, Assert.Single(model.ModelState[string.Empty]!.Errors).ErrorMessage);
        else
            Assert.True(model.ModelState.IsValid);
    }

    [Fact]
    public async Task ResetPassword_InvalidForm_DoesNotLookUpAccount()
    {
        var manager = IdentityTestFactory.UserManager();
        var model = IdentityTestFactory.Attach(new ResetPasswordModel(manager, IdentityTestFactory.Localizer()));
        model.ModelState.AddModelError("Input.Password", "required");

        Assert.IsType<PageResult>(await model.OnPostAsync());

        await manager.DidNotReceiveWithAnyArgs().FindByEmailAsync(default!);
    }

    [Fact]
    public async Task ResetPassword_UnknownAddress_ShowsNeutralConfirmation()
    {
        var manager = IdentityTestFactory.UserManager();
        manager.FindByEmailAsync("missing@example.test").Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new ResetPasswordModel(manager, IdentityTestFactory.Localizer()));
        model.Input = new ResetPasswordModel.InputModel { Email = "missing@example.test" };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ResetPasswordConfirmation", result.PageName);
        await manager.DidNotReceiveWithAnyArgs().ResetPasswordAsync(default!, default!, default!);
    }

    [Fact]
    public async Task ResendConfirmation_InvalidForm_DoesNotLookUpAccountOrSendMail()
    {
        var manager = IdentityTestFactory.UserManager();
        var sender = Substitute.For<ISender>();
        var model = IdentityTestFactory.Attach(new ResendEmailConfirmationModel(
            sender, manager, IdentityTestFactory.Localizer(),
            Substitute.For<Microsoft.Extensions.Options.IOptions<BudgetManager.Infrastructure.Configuration.IdentityTokenOptions>>()));
        model.ModelState.AddModelError("Input.Email", "invalid");

        Assert.IsType<PageResult>(await model.OnPostAsync());

        await manager.DidNotReceiveWithAnyArgs().FindByEmailAsync(default!);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Theory]
    [InlineData("Password", "Input.Password")]
    [InlineData("ActivationToken", "")]
    [InlineData("Id", "")]
    public async Task ActivateAccount_ValidationFailure_IsVisibleOnForm(string property, string field)
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(false);
        var sender = Substitute.For<ISender>();
        var errors = Substitute.For<IBusinessErrorLocalizer>();
        var error = new ValidationError(property, "invalid", "User.Invalid");
        errors.Localize(error).Returns("Localized error");
        sender.Send(Arg.Any<ActivateUserCommand>(), TestContext.Current.CancellationToken)
            .Returns(_ => throw new BadRequestException("invalid", [error]));
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(
            manager, sender, IdentityTestFactory.Localizer(), errors));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = user.Email!, ActivationCode = "token", Password = "weak", ConfirmPassword = "weak"
        };

        Assert.IsType<PageResult>(await model.OnPostAsync());

        Assert.Equal("Localized error", Assert.Single(model.ModelState[field]!.Errors).ErrorMessage);
        Assert.Equal(1, model.ModelState.ErrorCount);
    }

    [Theory]
    [InlineData(null, "token")]
    [InlineData("id", null)]
    public async Task ConfirmEmail_IncompleteLink_SkipsLookup(string? id, string? code)
    {
        var manager = IdentityTestFactory.UserManager();
        var model = IdentityTestFactory.Attach(new ConfirmEmailModel(manager, IdentityTestFactory.Localizer()));

        var result = Assert.IsType<RedirectToPageResult>(await model.OnGetAsync(id, code));

        Assert.Equal("/Index", result.PageName);
        await manager.DidNotReceiveWithAnyArgs().FindByIdAsync(default!);
    }

    [Fact]
    public async Task ConfirmEmail_DeletedUser_DoesNotTryToken()
    {
        var manager = IdentityTestFactory.UserManager();
        manager.FindByIdAsync("deleted").Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new ConfirmEmailModel(manager, IdentityTestFactory.Localizer()));

        Assert.IsType<PageResult>(await model.OnGetAsync("deleted", "YQ"));

        Assert.Equal("Message.EmailConfirmationError", model.StatusMessage);
        await manager.DidNotReceiveWithAnyArgs().ConfirmEmailAsync(default!, default!);
    }

    [Fact]
    public async Task ForgotPassword_OnPostWithInvalidModelState_DoesNothing()
    {
        var manager = IdentityTestFactory.UserManager();
        var sender = Substitute.For<ITemplatedEmailSender>();
        var model = IdentityTestFactory.Attach(new ForgotPasswordModel(
            manager, sender, IdentityTestFactory.Localizer(), Substitute.For<IApplicationUrlBuilder>()));
        model.Input = new ForgotPasswordModel.InputModel { Email = "bad" };
        model.ModelState.AddModelError("Email", "invalid");

        var result = await model.OnPostAsync();

        Assert.IsType<PageResult>(result);
        await manager.DidNotReceiveWithAnyArgs().FindByEmailAsync(default!);
    }

    [Fact]
    public async Task ForgotPassword_OnPostWithUnknownUser_RedirectsWithoutSendingEmail()
    {
        var manager = IdentityTestFactory.UserManager();
        var sender = Substitute.For<ITemplatedEmailSender>();
        manager.FindByEmailAsync("unknown@example.test").Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new ForgotPasswordModel(
            manager, sender, IdentityTestFactory.Localizer(), Substitute.For<IApplicationUrlBuilder>()));
        model.Input = new ForgotPasswordModel.InputModel { Email = "unknown@example.test" };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ForgotPasswordConfirmation", result.PageName);
        await sender.DidNotReceiveWithAnyArgs().SendAsync(
            default!, default(PasswordResetEmailModel)!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ForgotPassword_OnPostWithUnconfirmedUser_RedirectsWithoutGeneratingToken()
    {
        var manager = IdentityTestFactory.UserManager();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(false);
        var model = IdentityTestFactory.Attach(new ForgotPasswordModel(
            manager, Substitute.For<ITemplatedEmailSender>(), IdentityTestFactory.Localizer(), Substitute.For<IApplicationUrlBuilder>()));
        model.Input = new ForgotPasswordModel.InputModel { Email = user.Email! };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ForgotPasswordConfirmation", result.PageName);
        await manager.DidNotReceiveWithAnyArgs().GeneratePasswordResetTokenAsync(default!);
    }

    [Fact]
    public async Task ActivateAccount_OnPostWithInvalidModelState_DoesNotQueryUser()
    {
        var manager = IdentityTestFactory.UserManager();
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(
            manager, Substitute.For<ISender>(), IdentityTestFactory.Localizer(), Substitute.For<IBusinessErrorLocalizer>()));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = "user@example.test",
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            ActivationCode = "token"
        };
        model.ModelState.AddModelError("Email", "invalid");

        var result = await model.OnPostAsync();

        Assert.IsType<PageResult>(result);
        await manager.DidNotReceiveWithAnyArgs().FindByEmailAsync(default!);
    }

    [Fact]
    public async Task ActivateAccount_OnPostWithUnknownUser_RedirectsWithoutCommand()
    {
        var manager = IdentityTestFactory.UserManager();
        var sender = Substitute.For<ISender>();
        manager.FindByEmailAsync("unknown@example.test").Returns((ApplicationUser?)null);
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(
            manager, sender, IdentityTestFactory.Localizer(), Substitute.For<IBusinessErrorLocalizer>()));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = "unknown@example.test",
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            ActivationCode = "token"
        };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ActivateAccountConfirmation", result.PageName);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<ActivateUserCommand>(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ActivateAccount_OnPostWithAlreadyConfirmedUser_RedirectsWithoutCommand()
    {
        var manager = IdentityTestFactory.UserManager();
        var sender = Substitute.For<ISender>();
        var user = IdentityTestFactory.User();
        manager.FindByEmailAsync(user.Email!).Returns(user);
        manager.IsEmailConfirmedAsync(user).Returns(true);
        var model = IdentityTestFactory.Attach(new ActivateAccountModel(
            manager, sender, IdentityTestFactory.Localizer(), Substitute.For<IBusinessErrorLocalizer>()));
        model.Input = new ActivateAccountModel.InputModel
        {
            Email = user.Email!,
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            ActivationCode = "token"
        };

        var result = Assert.IsType<RedirectToPageResult>(await model.OnPostAsync());

        Assert.Equal("./ActivateAccountConfirmation", result.PageName);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<ActivateUserCommand>(), TestContext.Current.CancellationToken);
    }
}
