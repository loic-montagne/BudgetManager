using System.Globalization;
using BudgetManager.Application.Abstractions.Localization;
using BudgetManager.Application.Common;
using BudgetManager.Application.Features.User.GetById;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.User;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Controllers;

public sealed class UserControllerTests
{
    [Fact]
    public void Index_OffersAllActiveAndInactiveFilters()
    {
        var controller = CreateController(Substitute.For<ISender>(), Substitute.For<IDateTimeLocalizer>());

        var result = Assert.IsType<ViewResult>(controller.Index());

        Assert.Collection(Assert.IsAssignableFrom<IEnumerable<SelectListItem>>(result.ViewData["StatesList"]),
            state => Assert.Equal(("", "Value.All.Masculine"), (state.Value, state.Text)),
            state => Assert.Equal(("true", "Value.Active.Masculine.Plurial"), (state.Value, state.Text)),
            state => Assert.Equal(("false", "Value.NonActive.Masculine.Plurial"), (state.Value, state.Text)));
    }

    [Fact]
    public void AddPartial_DefaultsToRegularUserAndOffersLocalizedFormOptions()
    {
        var controller = CreateController(Substitute.For<ISender>(), Substitute.For<IDateTimeLocalizer>());

        var result = Assert.IsType<PartialViewResult>(controller.GetAddPartial());

        Assert.Equal("_UserPartial", result.ViewName);
        Assert.False(Assert.IsType<bool>(result.ViewData["Edit"]));
        var model = Assert.IsType<UserFormModel>(result.Model);
        Assert.Equal(ApplicationRoles.User, model.Role);
        Assert.Contains(model.Roles, item => item.Value == ApplicationRoles.Administrator && item.Text == "Role.Administrator");
        Assert.Contains(model.Cultures, item => item.Value == SupportedCultures.English && item.Text == "Culture.English");
        Assert.Contains(model.Themes, item => item.Value == SupportedThemes.Dark && item.Text == "Theme.Dark");
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task EditPartial_ShowsActivationDatesOnlyWhenPendingAndAvailable(bool confirmed, bool wasSent, bool hasExpiration)
    {
        var sender = Substitute.For<ISender>();
        var dates = Substitute.For<IDateTimeLocalizer>();
        var sent = new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.Zero);
        var expires = sent.AddDays(7);
        var localSent = sent.ToOffset(TimeSpan.FromHours(2));
        var localExpires = expires.ToOffset(TimeSpan.FromHours(2));
        dates.ToLocalTime(sent).Returns(localSent);
        dates.ToLocalTime(expires).Returns(localExpires);
        var id = Guid.NewGuid();
        var user = new CompleteUserDto(id, "jane", "Doe", "Jane", "jane@example.test", "+33600000000",
            SupportedCultures.English, SupportedThemes.Dark, confirmed, wasSent ? sent : null, hasExpiration ? expires : null,
            [ApplicationRoles.Administrator], null, Guid.NewGuid(), "Alice", sent, Guid.NewGuid(), "Bob", sent);
        sender.Send(new GetUserByIdQuery(id), TestContext.Current.CancellationToken).Returns(user);
        var controller = CreateController(sender, dates);

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(id));

        Assert.Equal("_UserPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(result.ViewData["Edit"]));
        var model = Assert.IsType<UserFormModel>(result.Model);
        Assert.Equal(ApplicationRoles.Administrator, model.Role);
        Assert.Equal(SupportedThemes.Dark, model.PreferredTheme);
        Assert.Equal(confirmed ? "Message.UserAccountActivated" : "Message.UserAccountNotActivated", model.ActivationStatus);
        Assert.Equal(!confirmed && wasSent ? $"Sent {localSent.ToString("g", CultureInfo.CurrentUICulture)}" : null, model.ActivationEmailSentOnLabel);
        Assert.Equal(!confirmed && hasExpiration ? $"Expires {localExpires.ToString("g", CultureInfo.CurrentUICulture)}" : null, model.ActivationEmailExpiresOnLabel);
    }

    private static UserController CreateController(ISender sender, IDateTimeLocalizer dates)
    {
        var localizer = Substitute.For<IStringLocalizer<SharedResource>>();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        localizer["Message.EmailActivationSentOn"].Returns(new LocalizedString("Message.EmailActivationSentOn", "Sent {0}"));
        localizer["Message.EmailActivationExpiresOn"].Returns(new LocalizedString("Message.EmailActivationExpiresOn", "Expires {0}"));

        var options = Options.Create(new IdentityTokenOptions
        {
            AccountActivationLifetime = TimeSpan.FromDays(7),
            EmailChangeLifetime = TimeSpan.FromDays(1),
            PasswordResetLifetime = TimeSpan.FromHours(1)
        });
        return new UserController(options, dates, sender, localizer, Substitute.For<IBusinessErrorLocalizer>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestAborted = TestContext.Current.CancellationToken }
            }
        };
    }
}
