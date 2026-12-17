using BudgetManager.Application.Common;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.User.DeleteProfilePicture;
using BudgetManager.Application.Features.User.GetCurrent;
using BudgetManager.Application.Features.User.UpdateProfile;
using BudgetManager.Application.Features.User.UpdateProfilePicture;
using BudgetManager.Application.Features.User.UpdateUiPreferences;
using BudgetManager.Web.Areas.Identity.Pages.Account.Manage;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Areas.Identity;

public sealed class IdentityManageProfileTests
{
    [Fact]
    public async Task Upload_ForwardsOriginalFileAndContentTypeForCurrentUser()
    {
        var sender = Substitute.For<ISender>();
        var user = CurrentUser();
        var token = TestContext.Current.CancellationToken;
        sender.Send(Arg.Any<GetCurrentUserQuery>(), token).Returns(user);
        var model = IdentityTestFactory.Attach(Create(sender));
        byte[] bytes = [137, 80, 78, 71];
        using var stream = new MemoryStream(bytes);
        model.ProfilePicture = new FormFile(stream, 0, bytes.Length, "ProfilePicture", "avatar.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        Assert.IsType<RedirectToPageResult>(await model.OnPostUpdatePictureAsync());

        await sender.Received(1).Send(Arg.Is<UpdateUserProfilePictureCommand>(command =>
            command.UserId == user.Id && command.ProfilePicture.ContentType == "image/png" &&
            command.ProfilePicture.Content.SequenceEqual(bytes)), token);
        Assert.Equal("Message.ProfilePictureUpdated", model.StatusMessage);
    }

    [Theory]
    [InlineData("FirstName", "Input.FirstName")]
    [InlineData("LastName", "Input.LastName")]
    [InlineData("PhoneNumber", "Input.PhoneNumber")]
    [InlineData("PhoneNumberE164", "Input.PhoneNumber")]
    [InlineData("PreferredCulture", "Input.PreferredCulture")]
    [InlineData("PreferredTheme", "Input.PreferredTheme")]
    [InlineData("Id", "")]
    public async Task Save_WhenValidationFails_PreservesInputAndMapsErrorToRazorField(string property, string field)
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        var token = TestContext.Current.CancellationToken;
        sender.Send(Arg.Any<GetCurrentUserQuery>(), token).Returns(current);
        var error = new ValidationError(property, "Invalid profile", null);
        sender.Send(Arg.Any<UpdateUserProfileCommand>(), token)
            .Returns(Task.FromException(new BadRequestException("Invalid profile", [error])));
        var errors = Substitute.For<IBusinessErrorLocalizer>();
        errors.Localize(error).Returns("Localized error");
        var model = IdentityTestFactory.Attach(new IndexModel(sender, IdentityTestFactory.Localizer(), errors));
        model.Input = InputFrom(current);
        model.Input.LastName = "Changed";
        model.Input.PreferredTheme = "light";

        var result = await model.OnPostSaveAsync();

        Assert.IsType<PageResult>(result);
        Assert.True(model.ModelState.ContainsKey(field));
        Assert.Equal("Localized error", Assert.Single(model.ModelState[field]!.Errors).ErrorMessage);
        Assert.Equal("Changed", model.Input.LastName);
        Assert.NotEmpty(model.Input.Themes);
        Assert.False(model.SynchronizeUiPreferences);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upload_WhenPictureIsMissingOrEmpty_ReportsErrorAndKeepsPreview(bool emptyFile)
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));
        model.ModelState.AddModelError("Input.LastName", "The profile form was not submitted.");
        if (emptyFile)
            model.ProfilePicture = new FormFile(Stream.Null, 0, 0, "ProfilePicture", "empty.png");

        var result = await model.OnPostUpdatePictureAsync();

        Assert.IsType<PageResult>(result);
        Assert.Single(model.ModelState);
        var error = Assert.Single(model.ModelState[nameof(model.ProfilePicture)]!.Errors);
        Assert.Equal("Validation.ProfilePictureRequired", error.ErrorMessage);
        Assert.Equal(current.ProfilePictureContent, model.ProfilePictureContent);
        Assert.Equal(current.FirstName, model.Input.FirstName);
        Assert.Single(sender.ReceivedCalls());
    }

    [Fact]
    public async Task Upload_WhenRejected_RestoresSavedProfileAndShowsPictureErrors()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        var token = TestContext.Current.CancellationToken;
        sender.Send(new GetCurrentUserQuery(), token).Returns(current);
        var invalidFormat = new ValidationError("ProfilePicture", "Unsupported format", null);
        var tooLarge = new ValidationError("ProfilePicture", "Picture is too large", null);
        sender.Send(Arg.Any<UpdateUserProfilePictureCommand>(), token)
            .Returns(Task.FromException(new BadRequestException("Invalid picture", [invalidFormat, tooLarge])));
        var errors = Substitute.For<IBusinessErrorLocalizer>();
        errors.Localize(invalidFormat).Returns("Choose a supported file format");
        errors.Localize(tooLarge).Returns("Choose a smaller picture");
        var model = IdentityTestFactory.Attach(new IndexModel(sender, IdentityTestFactory.Localizer(), errors));
        model.ModelState.AddModelError("Input.LastName", "The profile form was not submitted.");
        using var stream = new MemoryStream([1, 2, 3]);
        model.ProfilePicture = new FormFile(stream, 0, stream.Length, nameof(model.ProfilePicture), "avatar.gif")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/gif"
        };

        var result = await model.OnPostUpdatePictureAsync();

        Assert.IsType<PageResult>(result);
        Assert.Single(model.ModelState);
        Assert.Equal(["Choose a supported file format", "Choose a smaller picture"],
            model.ModelState[nameof(model.ProfilePicture)]!.Errors.Select(error => error.ErrorMessage));
        Assert.Equal(current.FirstName, model.Input.FirstName);
        Assert.Equal(current.LastName, model.Input.LastName);
        Assert.Equal(current.ProfilePictureContent, model.ProfilePictureContent);
        Assert.Equal(current.ProfilePictureContentType, model.ProfilePictureContentType);
    }

    [Fact]
    public async Task DeletePicture_WhenSuccessful_RedirectsWithConfirmation()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        var token = TestContext.Current.CancellationToken;
        sender.Send(new GetCurrentUserQuery(), token).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));

        var result = await model.OnPostDeletePictureAsync();

        Assert.IsType<RedirectToPageResult>(result);
        await sender.Received(1).Send(new DeleteUserProfilePictureCommand(current.Id), token);
        Assert.Equal("Message.ProfilePictureDeleted", model.StatusMessage);
    }

    [Fact]
    public async Task DeletePicture_WhenRejected_ShowsLocalizedErrorAndKeepsPreview()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        var token = TestContext.Current.CancellationToken;
        sender.Send(Arg.Any<GetCurrentUserQuery>(), token).Returns(current);
        var error = new ValidationError("UserId", "Missing picture", null);
        sender.Send(Arg.Any<DeleteUserProfilePictureCommand>(), token)
            .Returns(Task.FromException(new BadRequestException("Invalid request", [error])));
        var errors = Substitute.For<IBusinessErrorLocalizer>();
        errors.Localize(error).Returns("Picture unavailable");
        var model = IdentityTestFactory.Attach(new IndexModel(sender, IdentityTestFactory.Localizer(), errors));
        model.ModelState.AddModelError("Input.LastName", "The profile form was not submitted.");

        var result = await model.OnPostDeletePictureAsync();

        Assert.IsType<PageResult>(result);
        Assert.Single(model.ModelState);
        Assert.Equal("Picture unavailable", Assert.Single(model.ModelState[nameof(model.ProfilePicture)]!.Errors).ErrorMessage);
        Assert.Equal(current.FirstName, model.Input.FirstName);
        Assert.Equal(current.ProfilePictureContent, model.ProfilePictureContent);
    }

    [Theory]
    [InlineData(null, SupportedThemes.System)]
    [InlineData(SupportedThemes.Dark, SupportedThemes.Dark)]
    public async Task OnGet_LoadsSavedProfileAndLocalizedOptions(string? preferredTheme, string expectedTheme)
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser(preferredTheme);
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));

        var result = await model.OnGetAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal(current.FirstName, model.Input.FirstName);
        Assert.Equal(current.LastName, model.Input.LastName);
        Assert.Equal(current.PhoneNumber, model.Input.PhoneNumber);
        Assert.Equal(current.PreferredCulture, model.Input.PreferredCulture);
        Assert.Equal(expectedTheme, model.Input.PreferredTheme);
        Assert.Collection(model.Input.Cultures,
            item => Assert.Equal(("fr-FR", "Culture.French"), (item.Value, item.Text)),
            item => Assert.Equal(("en-US", "Culture.English"), (item.Value, item.Text)));
        Assert.Collection(model.Input.Themes,
            item => Assert.Equal((SupportedThemes.System, "Theme.System"), (item.Value, item.Text)),
            item => Assert.Equal((SupportedThemes.Light, "Theme.Light"), (item.Value, item.Text)),
            item => Assert.Equal((SupportedThemes.Dark, "Theme.Dark"), (item.Value, item.Text)));
        Assert.Equal(current.ProfilePictureContent, model.ProfilePictureContent);
        Assert.Equal(current.ProfilePictureContentType, model.ProfilePictureContentType);
    }

    [Fact]
    public async Task OnPostSave_WhenNothingChanged_DoesNotSendUpdateCommand()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));
        model.Input = InputFrom(current);

        var result = await model.OnPostSaveAsync();

        Assert.IsType<RedirectToPageResult>(result);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<UpdateUserProfileCommand>(), TestContext.Current.CancellationToken);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<UpdateUiPreferencesCommand>(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OnPostSave_WhenOnlyPreferencesChanged_SendsPreferencesCommand()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser(preferredTheme: null);
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));
        model.Input = InputFrom(current);
        model.Input.PreferredCulture = "en-US";
        model.Input.PreferredTheme = SupportedThemes.System;

        var result = await model.OnPostSaveAsync();

        Assert.IsType<RedirectToPageResult>(result);
        await sender.Received(1).Send(
            Arg.Is<UpdateUiPreferencesCommand>(x =>
                x.Id == current.Id &&
                x.PreferredCulture == "en-US" &&
                x.PreferredTheme == null),
            TestContext.Current.CancellationToken);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<UpdateUserProfileCommand>(), TestContext.Current.CancellationToken);
        Assert.True(model.SynchronizeUiPreferences);
        var cookie = Assert.Single(model.Response.Headers.SetCookie);
        Assert.StartsWith($"{CookieRequestCultureProvider.DefaultCookieName}=", cookie);
        Assert.Contains("en-US", cookie);
        Assert.Equal("Message.ProfileUpdated", model.StatusMessage);
    }

    [Fact]
    public async Task OnPostSave_WhenProfileChanged_SendsProfileCommand()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));
        model.Input = InputFrom(current);
        model.Input.FirstName = "Janet";

        var result = await model.OnPostSaveAsync();

        Assert.IsType<RedirectToPageResult>(result);
        await sender.Received(1).Send(
            Arg.Is<UpdateUserProfileCommand>(x =>
                x.Id == current.Id &&
                x.FirstName == "Janet" &&
                x.LastName == current.LastName),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OnPostSave_WithInvalidModelState_KeepsEmptyNamesAndReloadsFormData()
    {
        var sender = Substitute.For<ISender>();
        var current = CurrentUser();
        sender.Send(Arg.Any<GetCurrentUserQuery>(), TestContext.Current.CancellationToken).Returns(current);
        var model = IdentityTestFactory.Attach(Create(sender));
        model.Input.PhoneNumber = "+33611111111";
        model.ModelState.AddModelError("Input.FirstName", "First name is required.");
        model.ModelState.AddModelError("Input.LastName", "Last name is required.");

        var result = await model.OnPostSaveAsync();

        Assert.IsType<PageResult>(result);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<UpdateUserProfileCommand>(), TestContext.Current.CancellationToken);
        await sender.DidNotReceiveWithAnyArgs().Send(
            Arg.Any<UpdateUiPreferencesCommand>(), TestContext.Current.CancellationToken);
        Assert.Empty(model.Input.FirstName);
        Assert.Empty(model.Input.LastName);
        Assert.Equal("+33611111111", model.Input.PhoneNumber);
        Assert.NotEmpty(model.Input.Cultures);
        Assert.NotEmpty(model.Input.Themes);
        Assert.Equal(current.ProfilePictureContent, model.ProfilePictureContent);
    }

    private static IndexModel Create(ISender sender)
        => new(sender, IdentityTestFactory.Localizer(), Substitute.For<IBusinessErrorLocalizer>());

    private static IndexModel.InputModel InputFrom(CurrentUserDto user)
        => new()
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            PhoneNumber = user.PhoneNumber,
            PreferredCulture = user.PreferredCulture,
            PreferredTheme = user.PreferredTheme ?? SupportedThemes.System
        };

    private static CurrentUserDto CurrentUser(string? preferredTheme = "dark")
        => new(
            Guid.NewGuid(),
            "Jane",
            "Doe",
            "user@example.test",
            "+33600000000",
            [ApplicationRoles.User],
            "fr-FR",
            preferredTheme,
            [1, 2, 3],
            "image/png");
}
