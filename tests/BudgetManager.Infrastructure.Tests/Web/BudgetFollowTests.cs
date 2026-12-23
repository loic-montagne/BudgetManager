using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetFollowTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    public static bool BrowserTestsEnabled => AccountTableBrowserTests.BrowserTestsEnabled;

    [Fact]
    public async Task SetFollowed_IsPersonalAndDoesNotChangeBudgetVersionOrAudit()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        budget.Lock(owner.Id);
        await Context.SaveChangesAsync(ct);
        var repository = new BudgetRepository(Context);
        var queries = new BudgetQueries(Context, NullLogger<BudgetQueries>.Instance);

        Assert.True(await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct));
        Assert.True(await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct));
        Assert.True(Assert.Single(await queries.GetAllAsync(reader.Id, Permission.View, ct)).IsFollowed);
        Assert.False(Assert.Single(await queries.GetAllAsync(owner.Id, Permission.View, ct)).IsFollowed);
        var detail = await queries.GetByIdAsync(budget.Id, reader.Id, Permission.View, ct);
        Assert.NotNull(detail);
        Assert.True(detail.IsFollowed);
        Assert.Equal(budget.RowVersion, detail.RowVersion);
        Assert.Equal(budget.UpdatedOn, detail.UpdatedOn);
        Assert.True(await repository.SetFollowedAsync(budget.Id, owner.Id, true, ct));
        Assert.True(await repository.SetFollowedAsync(budget.Id, reader.Id, false, ct));
        Assert.True(Assert.Single(await queries.GetAllAsync(owner.Id, Permission.View, ct)).IsFollowed);
        Assert.False(Assert.Single(await queries.GetAllAsync(reader.Id, Permission.View, ct)).IsFollowed);
    }

    [Fact]
    public async Task RevokingAccess_RemovesFollowAndRejectsStaleRequests()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        var repository = new BudgetRepository(Context);
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        await Context.SaveChangesAsync(ct);
        Assert.True(await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct));

        budget.SetPermissions(reader.Id, Permission.None, owner.Id);
        await Context.SaveChangesAsync(ct);
        Assert.False(await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct));
        Assert.False(await repository.SetFollowedAsync(Guid.NewGuid(), owner.Id, true, ct));
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        await Context.SaveChangesAsync(ct);
        var access = await Context.Set<BudgetAccess>().AsNoTracking()
            .SingleAsync(a => a.UserId == reader.Id && a.BudgetId == budget.Id, ct);
        Assert.False(access.IsFollowed);
    }

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData("open")]
    [InlineData("closed")]
    public async Task BudgetMenu_StarAlignsWithChevronOrAddAndHighlightsBothButtonAndRow(string state)
    {
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        page.SetDefaultTimeout(6000);
        await page.AddInitScriptAsync($"localStorage.setItem('sidebar-state','{state}'); localStorage.setItem('sidebar-menu','budgets');");
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        await page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });
        var budgets = page.Locator("[data-menu-id=budgets]");
        await budgets.Locator(".icon-link").HoverAsync();
        var row = budgets.Locator(".budget-menu-item");
        var star = row.Locator(".budget-follow");
        var alignmentTarget = budgets.Locator(state == "open" ? ".icon-link .arrow" : ".budget-add-link-closed i");
        const string center = "el => el.getBoundingClientRect().x + el.getBoundingClientRect().width / 2";
        const string background = "el => getComputedStyle(el).backgroundColor";
        var initial = await row.EvaluateAsync<string>(background);
        await row.Locator("a").HoverAsync();
        var highlight = await row.EvaluateAsync<string>(background);
        Assert.NotEqual(initial, highlight);
        var idle = await star.EvaluateAsync<string>(background);
        await star.HoverAsync();
        Assert.Equal(highlight, await row.EvaluateAsync<string>(background));
        var circle = await star.EvaluateAsync<string>(background);
        Assert.NotEqual(idle, circle);
        await Expect(star).ToHaveCSSAsync("border-radius", "50%");
        Assert.InRange(Math.Abs(await alignmentTarget.EvaluateAsync<double>(center)
            - await star.Locator("i").EvaluateAsync<double>(center)), 0d, 1d);
        var title = page.Locator("header .budget-follow");
        await title.HoverAsync();
        Assert.Equal(circle, await title.EvaluateAsync<string>(background));
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    public async Task LockedBudget_ReaderCanFollowFromMenuAndUnfollowFromTitle()
    {
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        budget.Lock(owner.Id);
        for (var index = 0; index < 12; index++)
            Context.Add(Budget.Create($"Budget {index:00}", reader.Id));
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, reader.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        page.SetDefaultTimeout(8000);
        await page.AddInitScriptAsync("localStorage.setItem('sidebar-state','open'); localStorage.setItem('sidebar-menu','budgets');");
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        var menu = page.Locator($".sidebar [data-follow-budget='{budget.Id}']");
        var title = page.Locator("header .budget-follow");
        await Expect(menu).ToHaveAttributeAsync("aria-pressed", "false");
        await menu.ScrollIntoViewIfNeededAsync();
        await page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });
        var row = page.Locator($".budget-menu-item:has([data-follow-budget='{budget.Id}'])");
        await row.Locator("a").HoverAsync();
        const string background = "element => getComputedStyle(element).backgroundColor";
        var highlight = await row.EvaluateAsync<string>(background);
        Assert.NotEqual("rgba(0, 0, 0, 0)", highlight);
        await menu.HoverAsync();
        Assert.Equal(highlight, await row.EvaluateAsync<string>(background));
        await menu.ClickAsync();
        await Expect(title).ToHaveAttributeAsync("aria-pressed", "true");
        await page.ReloadAsync();
        await Expect(menu).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(title).ToHaveAttributeAsync("aria-pressed", "true");
        await title.HoverAsync();
        Assert.True(await title.EvaluateAsync<bool>("""
            button => {
                const box = button.getBoundingClientRect();
                const icon = button.querySelector('i').getBoundingClientRect();
                return Math.abs(icon.x + icon.width / 2 - box.x - box.width / 2) < 1
                    && Math.abs(icon.y + icon.height / 2 - box.y - box.height / 2) < 1;
            }
            """));
        await title.ClickAsync();
        await Expect(menu).ToHaveAttributeAsync("aria-pressed", "false");
        await page.ReloadAsync();
        await Expect(title).ToHaveAttributeAsync("aria-pressed", "false");
    }
}
