using BudgetManager.Application.Abstractions.Localization;
using BudgetManager.Application.Features.Account.GetAll;
using BudgetManager.Application.Features.User.GetCurrent;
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
using MediatR;
using NSubstitute;
using System.Security.Claims;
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

    [Fact]
    public async Task AccountIndex_RendersItsFiltersAndTable()
    {
        var html = await RenderAccountIndexAsync();

        Assert.Contains("js-account-state-filter", html);
        Assert.Contains("js-account-bank-filter", html);
        Assert.Contains("js-entity-table", html);
        Assert.Contains("js-entity-confirm-modal", html);
    }

    [Fact]
    public async Task BudgetSharingPartial_RendersManageableAndReadOnlyMembers()
    {
        var ownerId = Guid.NewGuid();
        var manageableId = Guid.NewGuid();
        var readOnlyId = Guid.NewGuid();
        var model = new BudgetAccessesFormModel
        {
            Id = Guid.NewGuid(),
            RowVersion = [1, 2, 3],
            CurrentUserId = ownerId,
            CurrentUserPermissions = BudgetManager.Domain.Enums.Permission.View
                | BudgetManager.Domain.Enums.Permission.Edit
                | BudgetManager.Domain.Enums.Permission.Share
                | BudgetManager.Domain.Enums.Permission.Lock,
            CurrentUserIsOwner = true,
            Accesses =
            [
                new() { UserId = ownerId, Email = "owner@example.test", DisplayName = "Owner", IsOwner = true },
                new() { UserId = manageableId, Email = "member@example.test", DisplayName = "Member", CanManage = true, View = true, Edit = true },
                new() { UserId = readOnlyId, Email = "readonly@example.test", DisplayName = "Read only", View = true }
            ]
        };

        var html = await RenderBudgetPartialAsync("_AccessesPartial", model);

        Assert.Contains("data-share-user-id=\"" + manageableId, html);
        Assert.Contains("js-share-remove", html);
        Assert.Contains("Read only", html);
        Assert.Contains("js-share-pending", html);
    }

    [Fact]
    public async Task TransactionPartial_RendersExternalTransferAndAccountChoices()
    {
        var accountId = Guid.NewGuid();
        var model = new BudgetTransactionFormModel
        {
            BudgetId = Guid.NewGuid(),
            CategoryId = Guid.NewGuid(),
            CategoryName = "Income",
            Type = BudgetManager.Domain.Enums.TransactionType.Income,
            Method = BudgetManager.Domain.Enums.PaymentMethod.BankTransfer,
            Accounts = [new AccountDto(accountId, "Main", false, "FR001", "Bank", "BANKFRPP")]
        };

        var html = await RenderBudgetPartialAsync("_TransactionPartial", model);

        Assert.Contains("data-transaction-form", html);
        Assert.Contains("data-external-account-label", html);
        Assert.Contains("value=\"" + accountId, html);
        Assert.Contains("data-transaction-transfer-account", html);
    }

    [Fact]
    public async Task TransferOwnershipPartial_RendersMembersAndTwoStepConfirmation()
    {
        var memberId = Guid.NewGuid();
        var html = await RenderBudgetPartialAsync("_TransferOwnershipPartial", new BudgetTransferOwnershipFormModel
        {
            Id = Guid.NewGuid(),
            Name = "Household",
            RowVersion = [4, 5],
            Members = [new BudgetTransferOwnershipMemberModel { Id = memberId, Email = "member@example.test", DisplayName = "Member" }]
        });

        Assert.Contains("data-find-user-url", html);
        Assert.Contains("js-transfer-member", html);
        Assert.Contains(memberId.ToString(), html);
        Assert.Contains("js-transfer-confirmation", html);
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

    private static async Task<string> RenderBudgetPartialAsync<TModel>(string fileName, TModel model)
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
        route.Values["controller"] = "Budget";
        var routeBuilder = new RouteBuilder(app)
        {
            DefaultHandler = new RouteHandler(_ => Task.CompletedTask)
        };
        routeBuilder.MapRoute("default", "{controller=Home}/{action=Index}/{id?}");
        route.Routers.Add(routeBuilder.Build());
        var action = new ActionContext(http, route, new ActionDescriptor());
        var engine = services.GetRequiredService<ICompositeViewEngine>();
        var view = engine.GetView(null, $"/Views/Budget/{fileName}.cshtml", isMainPage: false).View;
        Assert.NotNull(view);
        var data = new ViewDataDictionary<TModel>(services.GetRequiredService<IModelMetadataProvider>(), action.ModelState)
        {
            Model = model
        };
        var temp = services.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        using var writer = new StringWriter();
        var context = new ViewContext(action, view, data, temp, writer, new HtmlHelperOptions());

        await view.RenderAsync(context);

        return writer.ToString();
    }

    private static async Task<string> RenderAccountIndexAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(BudgetController).Assembly.GetName().Name
        });
        builder.Services.AddControllersWithViews().AddViewLocalization();
        builder.Services.AddSingleton(Substitute.For<IDateTimeLocalizer>());
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetCurrentUserQuery>(), Arg.Any<CancellationToken>())
            .Returns(new CurrentUserDto(Guid.NewGuid(), "Jane", "Doe", "jane@example.test", null, [], "en-US", null, null, null));
        builder.Services.AddSingleton(sender);
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var http = new DefaultHttpContext { RequestServices = services, RequestAborted = TestContext.Current.CancellationToken };
        http.Request.Scheme = "https";
        http.Request.Path = "/Account/Index";
        http.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "Jane Doe")
        ], "test"));
        var route = new RouteData();
        route.Values["controller"] = "Account";
        route.Values["action"] = "Index";
        var routeBuilder = new RouteBuilder(app)
        {
            DefaultHandler = new RouteHandler(_ => Task.CompletedTask)
        };
        routeBuilder.MapRoute("default", "{controller=Home}/{action=Index}/{id?}");
        route.Routers.Add(routeBuilder.Build());
        var action = new ActionContext(http, route, new ActionDescriptor());
        var engine = services.GetRequiredService<ICompositeViewEngine>();
        var view = engine.GetView(null, "/Views/Account/Index.cshtml", isMainPage: true).View;
        Assert.NotNull(view);
        var data = new ViewDataDictionary(services.GetRequiredService<IModelMetadataProvider>(), action.ModelState)
        {
            ["Layout"] = "/Views/Shared/_Layout.cshtml",
            ["StatesList"] = Array.Empty<SelectListItem>(),
            ["BanksList"] = Array.Empty<SelectListItem>()
        };
        var temp = services.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        using var writer = new StringWriter();
        var context = new ViewContext(action, view, data, temp, writer, new HtmlHelperOptions());

        await view.RenderAsync(context);

        return writer.ToString();
    }
}
