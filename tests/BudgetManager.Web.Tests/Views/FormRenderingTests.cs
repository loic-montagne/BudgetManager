using BudgetManager.Application.Abstractions.Localization;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.Account;
using BudgetManager.Web.Models.Budget;
using BudgetManager.Web.Models.Common;
using BudgetManager.Web.Models.User;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;
using CategoryForm = BudgetManager.Web.Models.BudgetCategory.BudgetCategoryFormModel;

namespace BudgetManager.Web.Tests.Views;

public sealed class FormRenderingTests
{
    [Fact]
    public async Task Budget_WithoutDetailsFlag_OffersEditableNameAndHidesAudit()
    {
        var html = await RenderAsync("Budget", new BudgetFormModel { Name = "Travel & food" });

        Assert.Contains("Travel &amp; food", html);
        Assert.DoesNotContain("readonly", html);
    }

    [Fact]
    public async Task Account_WithoutEditFlag_AllowsBankAndIbanEntry()
    {
        var html = await RenderAsync("Account", new AccountFormModel());

        Assert.Contains("name=\"BankId\"", html);
        Assert.Contains("name=\"Iban\"", html);
        Assert.DoesNotContain("disabled", html);
        Assert.DoesNotContain("readonly", html);
    }

    [Fact]
    public async Task Category_WithoutEditFlag_EncodesDescriptionAndHidesUsage()
    {
        var html = await RenderAsync("BudgetCategory", new CategoryForm { Description = "</textarea><script>alert(1)</script>" });

        Assert.Contains("&lt;/textarea&gt;&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("name=\"BudgetsCount\"", html);
    }

    [Fact]
    public async Task User_WithoutEditFlag_AllowsEmailEntryAndHidesActivationData()
    {
        var html = await RenderAsync("User", new UserFormModel { ActivationStatus = "private-status" });

        Assert.Contains("name=\"Email\"", html);
        Assert.DoesNotContain("readonly", html);
        Assert.DoesNotContain("private-status", html);
    }

    [Fact]
    public async Task Category_Edit_EncodesDescriptionAndDisplaysUsageWithoutAllowingChanges()
    {
        var model = new CategoryForm { Description = "</textarea><script>alert(1)</script>", BudgetsCount = 7 };

        var html = await RenderAsync("BudgetCategory", model, edit: true);

        Assert.Contains("&lt;/textarea&gt;&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        var usage = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*name=\"BudgetsCount\"[^>]*>").Value;
        Assert.Contains("readonly", usage);
        Assert.Contains("value=\"7\"", usage);
    }

    private static async Task<string> RenderAsync(string controller, AuditableFormModel model, bool edit = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(BudgetController).Assembly.GetName().Name
        });
        builder.Services.AddControllersWithViews().AddViewLocalization();
        builder.Services.AddSingleton(Substitute.For<IDateTimeLocalizer>());
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var http = new DefaultHttpContext { RequestServices = services, RequestAborted = TestContext.Current.CancellationToken };
        var route = new RouteData();
        route.Values["controller"] = controller;
        var action = new ActionContext(http, route, new ActionDescriptor());
        var engine = services.GetRequiredService<ICompositeViewEngine>();
        var path = $"/Views/{controller}/_{controller}Partial.cshtml";
        var view = engine.GetView(null, path, isMainPage: false).View;
        Assert.NotNull(view);
        model.CreatedBy = "private-actor";
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), action.ModelState) { Model = model };
        if (edit)
            data["Edit"] = true;
        var temp = services.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        using var writer = new StringWriter();
        var context = new ViewContext(action, view, data, temp, writer, new HtmlHelperOptions());

        await view.RenderAsync(context);

        var html = writer.ToString();
        Assert.Equal(edit, html.Contains("private-actor", StringComparison.Ordinal));
        return html;
    }
}
