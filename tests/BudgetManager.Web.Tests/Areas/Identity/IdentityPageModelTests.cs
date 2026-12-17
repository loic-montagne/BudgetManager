using BudgetManager.Web.Areas.Identity.Pages.Account;
using BudgetManager.Web.Areas.Identity.Pages.Account.Manage;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Xunit;

namespace BudgetManager.Web.Tests.Areas.Identity;

public sealed class IdentityPageModelTests
{
    [Fact]
    public void ManageNavPages_WithoutExplicitActivePage_UsesPageFileName()
    {
        var context = new ViewContext
        {
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
            ActionDescriptor = new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor { DisplayName = "/Manage/Email.cshtml" }
        };

        Assert.Equal("active", ManageNavPages.EmailNavClass(context));
        Assert.Null(ManageNavPages.IndexNavClass(context));
    }

    [Fact]
    public void ConfirmationAndLockoutPages_OnGet_AreNoOpAndConstructible()
    {
        new ActivateAccountConfirmation().OnGet();
        new ForgotPasswordConfirmation().OnGet();
        new LockoutModel().OnGet();
        new ResetPasswordConfirmationModel().OnGet();
    }

    [Theory]
    [InlineData("index", 0)]
    [InlineData("Email", 1)]
    [InlineData("ChangePassword", 2)]
    [InlineData("TwoFactorAuthentication", 3)]
    public void ManageNavPages_ExplicitPageTakesPrecedenceAndHighlightsOnlyItsLink(string page, int activeIndex)
    {
        var viewContext = new ViewContext
        {
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
            ActionDescriptor = new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor { DisplayName = "/Manage/Email.cshtml" }
        };
        viewContext.ViewData["ActivePage"] = page;

        var classes = new[]
        {
            ManageNavPages.IndexNavClass(viewContext),
            ManageNavPages.EmailNavClass(viewContext),
            ManageNavPages.ChangePasswordNavClass(viewContext),
            ManageNavPages.TwoFactorAuthenticationNavClass(viewContext)
        };

        Assert.Equal(activeIndex, Array.IndexOf(classes, Assert.Single(classes.OfType<string>())));
        Assert.Equal("active", classes[activeIndex]);
    }

    [Fact]
    public void InputModels_ExposeExpectedValidationMetadata()
    {
        Assert.Contains(typeof(ActivateAccountModel.InputModel).GetProperty(nameof(ActivateAccountModel.InputModel.Email))!.GetCustomAttributes(true), x => x is System.ComponentModel.DataAnnotations.RequiredAttribute);
        Assert.Contains(typeof(LoginModel.InputModel).GetProperty(nameof(LoginModel.InputModel.Email))!.GetCustomAttributes(true), x => x is System.ComponentModel.DataAnnotations.EmailAddressAttribute);
        Assert.Contains(typeof(ResetPasswordModel.InputModel).GetProperty(nameof(ResetPasswordModel.InputModel.Password))!.GetCustomAttributes(true), x => x is System.ComponentModel.DataAnnotations.StringLengthAttribute);
        Assert.Contains(typeof(ChangePasswordModel.InputModel).GetProperty(nameof(ChangePasswordModel.InputModel.NewPassword))!.GetCustomAttributes(true), x => x is System.ComponentModel.DataAnnotations.StringLengthAttribute);
    }
}
