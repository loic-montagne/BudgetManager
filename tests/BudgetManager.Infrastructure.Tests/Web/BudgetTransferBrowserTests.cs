using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetTransferBrowserTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    public static bool BrowserTestsEnabled => AccountTableBrowserTests.BrowserTestsEnabled;

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData(390)]
    public async Task Sidebar_OnMobile_OpensAndClosesAndPersistsState(int width)
    {
        var ct = TestContext.Current.CancellationToken;
        var (user, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = 844 } });
        page.SetDefaultTimeout(6000);
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());

        var sidebar = page.Locator(".sidebar");
        var openButton = page.Locator(".sidebar-open-btn");
        var closeButton = page.Locator(".sidebar-close-btn");
        await Expect(sidebar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(".*\\bclose\\b.*"));
        await Expect(openButton).ToBeVisibleAsync();
        await Expect(closeButton).ToBeHiddenAsync();
        Assert.Null(await page.EvaluateAsync<string?>("localStorage.getItem('sidebar-state')"));

        await openButton.ClickAsync();
        await Expect(sidebar).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex(".*\\bclose\\b.*"));
        await Expect(openButton).ToBeHiddenAsync();
        await Expect(closeButton).ToBeVisibleAsync();
        Assert.Equal("open", await page.EvaluateAsync<string>("localStorage.getItem('sidebar-state')"));

        await closeButton.ClickAsync();
        await Expect(sidebar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(".*\\bclose\\b.*"));
        await Expect(openButton).ToBeVisibleAsync();
        await Expect(closeButton).ToBeHiddenAsync();
        Assert.Equal("closed", await page.EvaluateAsync<string>("localStorage.getItem('sidebar-state')"));

        await page.ReloadAsync();
        await Expect(sidebar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(".*\\bclose\\b.*"));
        Assert.Equal("closed", await page.EvaluateAsync<string>("localStorage.getItem('sidebar-state')"));
    }

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData("fr-FR", "Ajouter une personne", "Nouveau propriétaire")]
    [InlineData("en-US", "Add a person", "New owner")]
    public async Task ShareBudget_WhenReopeningTransfer_ShowsPersistedMember(string culture, string addTitle, string ownerTitle)
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        owner.PreferredCulture = culture;
        var member = await TestData.AddUserAsync(Context, "member");
        var target = await TestData.AddUserAsync(Context, "target");
        budget.SetPermissions(member.Id, Permission.View, owner.Id);
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new()
        {
            Locale = culture,
            ColorScheme = culture == "fr-FR" ? ColorScheme.Dark : ColorScheme.Light,
            ViewportSize = new() { Width = 1920, Height = 1080 }
        });
        page.SetDefaultTimeout(8000);
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        var transfer = page.Locator("[data-budget-action='transfer-ownership']");
        var modal = page.Locator(".js-budget-action-form-modal");
        var transferModalShown = WaitForModalShownAsync(modal);
        await transfer.ClickAsync();
        await transferModalShown;
        await Expect(modal).ToContainTextAsync(ownerTitle);
        await modal.Locator(".js-budget-action-form-cancel").ClickAsync();
        await Expect(modal).ToBeHiddenAsync();
        var sharingModalShown = WaitForModalShownAsync(modal);
        await page.Locator("[data-budget-action='share']").ClickAsync();
        await sharingModalShown;
        await Expect(modal.Locator("#sharing-add-title")).ToHaveTextAsync(addTitle);
        await modal.Locator(".js-share-remove").ClickAsync();
        var email = modal.Locator(".js-share-email");
        await email.FillAsync(target.Email!);
        await email.PressAsync("Enter");
        await modal.Locator($"[data-share-user-id='{target.Id}'] input[type=checkbox][name$='.Edit']").CheckAsync();
        await Expect(modal.Locator(".js-share-count")).ToHaveTextAsync("2");
        await modal.Locator(".js-budget-action-form-submit").ClickAsync();
        await Expect(modal).ToBeHiddenAsync();
        await page.WaitForLoadStateAsync();
        transferModalShown = WaitForModalShownAsync(modal);
        await transfer.ClickAsync();
        await transferModalShown;
        await Expect(modal.Locator(".js-transfer-member")).ToHaveCountAsync(1);
        await Expect(modal.Locator(".js-transfer-member")).ToHaveValueAsync(target.Id.ToString());
        await using var verification = CreateContext();
        var accesses = await verification.Set<BudgetAccess>().Where(x => x.BudgetId == budget.Id).ToListAsync(ct);
        Assert.DoesNotContain(accesses, x => x.UserId == member.Id);
        Assert.Contains(Permission.Edit, Assert.Single(accesses, x => x.UserId == target.Id).GetPermissions());
    }

    private static Task<bool> WaitForModalShownAsync(ILocator modal)
        => modal.EvaluateAsync<bool>("element => new Promise(resolve => element.addEventListener('shown.bs.modal', () => resolve(true), { once: true }))");

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData(1600)]
    [InlineData(1920)]
    public async Task BudgetActions_WhenSwitchingFromOwnedToSharedBudget_KeepLabelsAtDesktopWidth(int width)
    {
        var ct = TestContext.Current.CancellationToken;
        var (user, owned, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var other = await TestData.AddUserAsync(Context, "owner");
        var shared = Budget.Create("Shared budget", other.Id);
        shared.SetPermissions(user.Id, Permission.View | Permission.Edit, other.Id);
        Context.Add(shared);
        await Context.SaveChangesAsync(ct);

        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = 900 } });
        foreach (var budget in new[] { owned, shared })
        {
            await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
            await page.EvaluateAsync("document.fonts.ready.then(() => true)");
            await Expect(page.Locator("[data-budget-action='delete']")).ToHaveCountAsync(budget == owned ? 1 : 0);
            foreach (var action in new[] { "details", "rename", "add-category" })
                await Expect(page.Locator($".budget-actions > .budget-action [data-budget-action='{action}'] .budget-action-label")).ToBeVisibleAsync();

            if (budget == owned)
            {
                var buttons = page.Locator(".budget-actions > .budget-action button");
                var original = await buttons.AllTextContentsAsync();
                await page.SetViewportSizeAsync(320, 800);
                await Expect(page.Locator("[data-budget-actions-overflow] > .dropdown-toggle")).ToBeVisibleAsync();
                await Expect(page.Locator("[data-budget-actions-menu] [data-budget-action='delete']")).ToHaveCountAsync(1);
                await page.SetViewportSizeAsync(width, 900);
                await Expect(buttons).ToHaveTextAsync(original);
                await Expect(page.Locator("[data-budget-actions-overflow]")).ToBeHiddenAsync();
            }
        }
    }

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TransferOwnership_AfterConfirmation_ChangesOwnerAndRefreshesActions(bool existingMember)
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var target = await TestData.AddUserAsync(Context, "recipient");
        if (existingMember)
        {
            budget.SetPermissions(target.Id, Permission.View, owner.Id);
            budget.Lock(owner.Id);
        }
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1920, Height = 1080 } });
        page.SetDefaultTimeout(6000);
        await page.EmulateMediaAsync(new() { ColorScheme = existingMember ? ColorScheme.Dark : ColorScheme.Light });
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        var action = page.Locator("[data-budget-action='transfer-ownership']:visible").First;
        await action.ClickAsync();
        var modal = page.Locator(".js-budget-action-form-modal");
        var next = modal.Locator(".js-budget-action-form-submit");
        var email = modal.Locator(".js-transfer-email");
        var error = modal.Locator(".js-transfer-error");
        await Expect(next).ToBeDisabledAsync();
        await email.FillAsync(owner.Email!);
        await email.PressAsync("Enter");
        await Expect(error).ToHaveTextAsync((await modal.Locator(".budget-transfer").GetAttributeAsync("data-current-owner-error"))!);
        await Expect(next).ToBeDisabledAsync();
        await email.FillAsync(target.Email!);
        await email.PressAsync("Enter");
        await Expect(modal.Locator(".js-transfer-member:checked")).ToHaveValueAsync(target.Id.ToString());
        await Expect(modal.Locator(".js-transfer-search-results input")).ToHaveCountAsync(existingMember ? 0 : 1);
        await Expect(error).ToBeHiddenAsync();
        Assert.Equal(existingMember, await page.Locator("body").EvaluateAsync<bool>("body => body.classList.contains('dark')"));
        var recipientColor = await modal.Locator(".budget-transfer-member:has(input:checked) .text-muted")
            .EvaluateAsync<string>("element => getComputedStyle(element).color");
        await next.ClickAsync();
        var confirmationEmail = modal.Locator(".budget-transfer .js-transfer-confirm-email");
        await Expect(confirmationEmail).ToHaveTextAsync(target.Email!);
        await Expect(confirmationEmail).ToHaveCSSAsync("color", recipientColor);
        await modal.Locator(".js-budget-action-form-cancel").ClickAsync();
        await Expect(modal.Locator(".js-transfer-member:checked")).ToHaveValueAsync(target.Id.ToString());
        await next.ClickAsync();
        await next.ClickAsync();
        await Expect(action).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-budget-action='delete']")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-budget-action='share']")).Not.ToHaveCountAsync(0);

        await using var verification = CreateContext();
        var accesses = await verification.Set<BudgetAccess>().Where(x => x.BudgetId == budget.Id).ToListAsync(ct);
        Assert.Equal(target.Id, Assert.Single(accesses, x => x.IsOwner).UserId);
        Assert.Contains(Permission.Share, Assert.Single(accesses, x => x.UserId == owner.Id).GetPermissions());
    }
}
