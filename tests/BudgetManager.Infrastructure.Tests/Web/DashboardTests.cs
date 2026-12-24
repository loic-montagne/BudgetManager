using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class DashboardTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Theory]
    [InlineData(2500, "neutral", "Income and expenses are equal.")]
    [InlineData(3000, "negative", "Expenses exceed income by 20.0%.")]
    public async Task Home_ShowsBalanceRelativeToIncome(int expense, string sign, string expected)
    {
        var (owner, budget, category, _, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        budget.AddTransaction(category.Id, account.Id, "Rent", TransactionType.Expense, expense,
            PaymentMethod.Cash, null, owner.Id);

        var html = await RenderFollowedBudgetAsync(owner.Id, budget.Id);

        Assert.Contains($"budget-balance-{sign}", html);
        Assert.Contains(expected, html);
        Assert.Contains("No savings account activity in this budget.", html);
    }

    [Fact]
    public async Task Home_LockedBudgetWithOnlySavingsExpense_ExcludesDepositFromBothSpendingWidgets()
    {
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var savings = TestData.Account(bank.Id, "Savings", 2);
        savings.SetSavingsAccount(true);
        Context.Add(savings);
        budget.RemoveTransaction(budget.Transactions.Single().Id, owner.Id);
        budget.AddTransaction(category.Id, account.Id, "Deposit", TransactionType.Expense, 100,
            PaymentMethod.BankTransfer, savings.Id, owner.Id);
        budget.Lock(owner.Id);

        var html = await RenderFollowedBudgetAsync(owner.Id, budget.Id);

        Assert.Contains("fa-lock", html);
        Assert.Contains("No income to display.", html);
        Assert.Contains("No income forecast.", html);
        Assert.Equal(2, html.Split("No expenses to display.").Length - 1);
        Assert.Equal(2, html.Split("Excludes deposits into savings accounts.").Length - 1);
    }

    [Fact]
    public async Task Home_OffsettingTransfers_RenderZeroWidthBalanceAndSavingsBars()
    {
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var savings = TestData.Account(bank.Id, "Reserve", 2);
        savings.SetSavingsAccount(true);
        Context.Add(savings);
        budget.RemoveTransaction(budget.Transactions.Single().Id, owner.Id);
        budget.AddTransaction(category.Id, account.Id, "Deposit", TransactionType.Transfer, 100,
            PaymentMethod.BankTransfer, savings.Id, owner.Id);
        budget.AddTransaction(category.Id, savings.Id, "Withdrawal", TransactionType.Transfer, 100,
            PaymentMethod.BankTransfer, account.Id, owner.Id);

        var html = await RenderFollowedBudgetAsync(owner.Id, budget.Id);

        Assert.Contains("Reserve", html);
        Assert.Equal(4, html.Split("class=\"dash-track\"><div style=\"width:0%\"").Length - 1);
    }

    private async Task<string> RenderFollowedBudgetAsync(Guid ownerId, Guid budgetId)
    {
        var ct = TestContext.Current.CancellationToken;
        await Context.SaveChangesAsync(ct);
        Assert.True(await new BudgetRepository(Context).SetFollowedAsync(budgetId, ownerId, true, ct));
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = factory.CreateClient();
        return System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/Home/Index?culture=en-US", ct));
    }

    public static bool BrowserTestsEnabled => AccountTableBrowserTests.BrowserTestsEnabled;

    [Fact]
    public async Task WithoutBudgets_HomeLinksToBudgetCreation()
    {
        var user = await TestData.AddUserAsync(Context, "newuser");
        user.FirstName = "Camille";
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/Home/Index", TestContext.Current.CancellationToken);

        Assert.Contains("dashboard-empty", html);
        Assert.Contains("dash-welcome", html);
        Assert.Contains("Camille", WelcomeHeading(html));
        Assert.Contains("href=\"/Budget/Create\"", html);
        Assert.DoesNotContain("data-scenario=", html);
    }

    [Fact]
    public async Task HomeWithoutFirstName_UsesGenericWelcome()
    {
        var user = await TestData.AddUserAsync(Context, "anonymousname");
        user.FirstName = "   ";
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/Home/Index", TestContext.Current.CancellationToken);

        Assert.DoesNotContain("anonymousname", WelcomeHeading(html));
    }

    private static string WelcomeHeading(string html) =>
        html.Split("id=\"welcome-heading\"", 2)[1].Split("</h1>", 2)[0];

    [Fact]
    public async Task ForecastQuery_DistinguishesExternalIncomeFromTransferToChecking()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, bank, checking) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var savings = TestData.Account(bank.Id, "Savings", 2);
        savings.SetSavingsAccount(true);
        Context.Add(savings);
        budget.AddTransaction(category.Id, savings.Id, "Gift", TransactionType.Income, 120,
            PaymentMethod.BankTransfer, null, owner.Id);
        budget.AddTransaction(category.Id, savings.Id, "Withdrawal", TransactionType.Income, 70,
            PaymentMethod.BankTransfer, checking.Id, owner.Id);
        await Context.SaveChangesAsync(ct);
        Assert.True(await new BudgetRepository(Context).SetFollowedAsync(budget.Id, owner.Id, true, ct));
        var queries = new BudgetQueries(Context, NullLogger<BudgetQueries>.Instance);

        var items = await queries.GetFollowedTransactionsAsync(owner.Id, ct);

        var gift = Assert.Single(items, item => item.Name == "Gift");
        var withdrawal = Assert.Single(items, item => item.Name == "Withdrawal");
        Assert.Equal(savings.Id, gift.Account?.Id);
        Assert.Equal(gift.Account, withdrawal.Account);
        Assert.Null(gift.TransferAccount);
        Assert.Null(withdrawal.TransferAccount);
        Assert.False(gift.HasDestination);
        Assert.True(withdrawal.HasDestination);
    }

    [Fact]
    public async Task ForecastQuery_OnlyReturnsFollowedAndVisibleTransactionsForCaller()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var reader = await TestData.AddUserAsync(Context, "reader");
        var savings = TestData.Account(bank.Id, "Savings", 2);
        savings.SetSavingsAccount(true);
        Context.Add(savings);
        var other = Budget.Create("Other", owner.Id);
        Context.Add(other);
        other.AssociateCategory(category.Id, owner.Id);
        other.AddTransaction(category.Id, account.Id, "Private", TransactionType.Expense, 42, PaymentMethod.Cash, null, owner.Id);
        budget.SetPermissions(reader.Id, Permission.View, owner.Id);
        budget.AddTransaction(category.Id, account.Id, "Deposit", TransactionType.Transfer, 300, PaymentMethod.BankTransfer, savings.Id, owner.Id);
        await Context.SaveChangesAsync(ct);
        var repository = new BudgetRepository(Context);
        var queries = new BudgetQueries(Context, NullLogger<BudgetQueries>.Instance);
        Assert.True(await repository.SetFollowedAsync(other.Id, owner.Id, true, ct));
        Assert.Empty(await queries.GetFollowedTransactionsAsync(reader.Id, ct));
        Assert.True(await repository.SetFollowedAsync(budget.Id, reader.Id, true, ct));
        var lines = await queries.GetFollowedTransactionsAsync(reader.Id, ct);
        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.Equal(budget.Id, line.BudgetId));
        Assert.Equal(savings.Id, lines.Single(x => x.Name == "Deposit").TransferAccount?.Id);
        Assert.Equal("Private", Assert.Single(await queries.GetFollowedTransactionsAsync(owner.Id, ct)).Name);
    }

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData(1440, "fr-FR")]
    [InlineData(390, "en-US")]
    public async Task Dashboard_FollowCustomizeReorderAndPersist(int width, string culture)
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        owner.PreferredCulture = culture;
        owner.FirstName = "Camille";
        var editor = await TestData.AddUserAsync(Context, "editor");
        editor.FirstName = "Lou";
        editor.LastName = "Martin";
        budget.SetPermissions(editor.Id, Permission.View | Permission.Edit, owner.Id);
        var savings = TestData.Account(bank.Id, "Livret", 2);
        savings.SetSavingsAccount(true);
        Context.Add(savings);
        var empty = Budget.Create("Zero", owner.Id);
        Context.Add(empty);
        budget.AddTransaction(category.Id, account.Id, "Rent", TransactionType.Expense, 800, PaymentMethod.Cash, null, owner.Id);
        budget.AddTransaction(category.Id, account.Id, "Deposit", TransactionType.Transfer, 300, PaymentMethod.BankTransfer, savings.Id, owner.Id);
        await Context.SaveChangesAsync(ct);
        CurrentUser.UserId = editor.Id;
        budget.Rename("Shared household", editor.Id);
        await new BudgetRepository(Context).UpdateAsync(budget, ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new()
        {
            Locale = culture,
            ColorScheme = width == 390 ? ColorScheme.Dark : ColorScheme.Light,
            ViewportSize = new() { Width = width, Height = 920 }
        });
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        page.SetDefaultTimeout(15000);
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        var response = await page.GotoAsync(new Uri(client.BaseAddress!, "/Home/Index").ToString());
        Assert.True(response?.Ok);
        await Expect(page.Locator(".dashboard-empty h1")).ToHaveTextAsync(
            culture == "fr-FR" ? "Retrouvez vos budgets ici" : "See your budgets here");
        var welcome = page.Locator(".dash-welcome");
        var welcomeHeading = welcome.Locator("h1");
        var welcomeText = welcomeHeading.Locator("span").First;
        await Expect(welcomeText).ToHaveTextAsync(culture == "fr-FR" ? "Bonjour Camille !" : "Welcome, Camille!");
        await Expect(welcomeHeading).ToHaveCSSAsync("font-weight", "400");
        await Expect(welcome).ToHaveCSSAsync("text-align", "center");
        var welcomeIcon = page.Locator(".dash-welcome-icon");
        await Expect(welcomeIcon).ToBeVisibleAsync();
        Assert.Equal("svg", await welcomeIcon.EvaluateAsync<string>("el => el.tagName.toLowerCase()"));
        Assert.True(await welcomeIcon.Locator("path").CountAsync() >= 2);
        var emptyIconSize = await page.Locator(".dashboard-empty > i")
            .EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).fontSize)");
        var welcomeIconSize = await welcomeIcon.EvaluateAsync<double>("el => parseFloat(getComputedStyle(el).width)");
        Assert.InRange(Math.Abs(emptyIconSize - welcomeIconSize), 0, .1);
        Assert.Equal(
            await welcomeHeading.EvaluateAsync<string>("el => getComputedStyle(el).color"),
            await welcomeIcon.EvaluateAsync<string>("el => getComputedStyle(el).color"));
        var wave = welcome.Locator(".dash-welcome-wave");
        await Expect(wave.Locator("path").First).ToHaveCSSAsync("fill", await welcomeHeading.EvaluateAsync<string>("el => getComputedStyle(el).color"));
        Assert.Equal(
            await welcomeHeading.EvaluateAsync<string>("el => getComputedStyle(el).fontSize"),
            await wave.EvaluateAsync<string>("el => getComputedStyle(el).fontSize"));
        Assert.True(await welcomeIcon.EvaluateAsync<bool>("el => el.getBoundingClientRect().bottom <= el.nextElementSibling.getBoundingClientRect().top"));
        Assert.True(await wave.EvaluateAsync<bool>("el => el.getBoundingClientRect().left >= el.previousElementSibling.getBoundingClientRect().right"));
        await page.Locator(".dashboard-empty [data-open=choose]").ClickAsync();
        foreach (var id in new[] { budget.Id, empty.Id })
        {
            var follow = page.Locator($"#choose [data-follow-budget='{id}']");
            await follow.ClickAsync();
            await Expect(follow).ToHaveAttributeAsync("aria-pressed", "true");
        }
        await page.Locator("#choose [data-dismiss]").ClickAsync();
        var cards = page.Locator(".scenario");
        await Expect(cards).ToHaveCountAsync(2);
        await Expect(welcomeText).ToHaveTextAsync(culture == "fr-FR" ? "Bonjour Camille !" : "Welcome, Camille!");
        var first = page.Locator($"[data-scenario='{budget.Id}']");
        await Expect(first.Locator(".dash-footer small")).ToContainTextAsync(culture == "fr-FR" ? "par Lou Martin" : "by Lou Martin");
        await Expect(first.Locator("[data-widget]:visible")).ToHaveCountAsync(2);
        var positiveColor = await first.Locator(".dash-totals dd.budget-balance-positive").Last
            .EvaluateAsync<string>("element => getComputedStyle(element).color");
        var expenseColor = await first.Locator(".dash-totals dd.budget-expense")
            .EvaluateAsync<string>("element => getComputedStyle(element).color");
        if (width == 1440)
        {
            Assert.Equal("rgb(25, 135, 84)", await first.Locator(".dash-totals dd.budget-income")
                .EvaluateAsync<string>("element => getComputedStyle(element).color"));
            Assert.Equal("rgb(220, 53, 69)", expenseColor);
        }
        var neutralColor = await cards.Last.Locator(".dash-totals dd.budget-balance-neutral").First
            .EvaluateAsync<string>("element => getComputedStyle(element).color");
        Assert.NotEqual(positiveColor, neutralColor);
        Assert.NotEqual(positiveColor, expenseColor);
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        await Expect(page.Locator(".budget-totals .budget-balance-positive").First)
            .ToHaveCSSAsync("color", positiveColor);
        if (width == 1440)
            await Expect(page.Locator(".budget-totals .budget-income").First)
                .ToHaveCSSAsync("color", "rgb(25, 135, 84)");
        await page.GoBackAsync();
        await Expect(first.Locator(".dash-legend").First).ToContainTextAsync("Living");
        await Expect(first.Locator(".dash-ring circle").First).ToBeVisibleAsync();
        await Expect(cards.Last.Locator("[data-widget]")).ToHaveCountAsync(0);
        await Expect(first.Locator("[data-widget=Spending] h3"))
            .ToHaveTextAsync(culture == "fr-FR" ? "Répartition des dépenses" : "Expense breakdown");
        await page.Locator("[data-open=customize]").ClickAsync();
        var settings = page.Locator($"[data-order='{budget.Id}']");
        var otherSettings = page.Locator($"[data-order='{empty.Id}']");
        await settings.Locator("summary").ClickAsync();
        foreach (var key in new[] { "Savings", "Sources", "Largest" })
            await settings.Locator($"input[value='{key}']").CheckAsync();
        await otherSettings.Locator("summary").ClickAsync();
        await otherSettings.Locator("[name=fold]").CheckAsync();
        await otherSettings.Locator("[value=Spending]").UncheckAsync();
        Assert.True(await page.Locator("#customize").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth + 1"));
        await page.Locator("[data-move='1']").First.ClickAsync();
        await page.Locator("#preferences [type=submit]").ClickAsync();
        await Expect(page.Locator("#customize")).ToBeHiddenAsync();
        await using var freshPage = await browser.NewPageAsync();
        await freshPage.GotoAsync(page.Url);
        await Expect(freshPage.Locator(".scenario").First).ToHaveAttributeAsync("data-scenario", empty.Id.ToString());
        await Expect(freshPage.Locator(".scenario").First.Locator(".scenario-body")).ToBeHiddenAsync();
        await Expect(freshPage.Locator(".scenario").Last.Locator("[data-widget]:visible")).ToHaveCountAsync(5);
        await page.ReloadAsync();
        await Expect(otherSettings.Locator("[value=Spending]")).Not.ToBeCheckedAsync();
        await Expect(cards.First.Locator(".scenario-toggle")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(cards.First).ToHaveAttributeAsync("data-scenario", empty.Id.ToString());
        await Expect(first.Locator("[data-widget]:visible")).ToHaveCountAsync(5);
        await Expect(first.Locator("[data-widget=Savings]")).ToContainTextAsync("Livret");
        await Expect(first.Locator("[data-widget=Savings]")).ToContainTextAsync("300");
        await Expect(first.Locator("[data-widget=Largest]")).ToContainTextAsync("Rent");
        Assert.True(await page.Locator(".content > .main-content").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth + 1"));
        Assert.True(await page.Locator(".content > .main-content").EvaluateAsync<bool>(
            "el => el.getBoundingClientRect().bottom <= document.querySelector('.footer').getBoundingClientRect().top + 1"));
        var scenarioChevron = first.Locator(".scenario-toggle .dash-chevron");
        await Expect(scenarioChevron).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("budget-card-chevron"));
        await Expect(scenarioChevron).ToHaveCSSAsync("transition-duration", "0.2s");
        var toggle = first.Locator(".scenario-toggle");
        await toggle.HoverAsync();
        await Expect(toggle).ToHaveCSSAsync("border-radius", "50%");
        Assert.NotEqual("rgba(0, 0, 0, 0)", await toggle.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        await toggle.ClickAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");
        Assert.True(await first.Locator(".scenario-body").EvaluateAsync<int>("el => el.getAnimations().length") > 0);
        await Expect(first.Locator(".scenario-head + .dash-totals")).ToBeVisibleAsync();
        await Expect(first.Locator(".scenario-body")).ToBeHiddenAsync();
        await toggle.ClickAsync();
        await Expect(toggle).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(first.Locator(".scenario-body")).ToBeVisibleAsync();
        await Expect(first.Locator(".scenario-body")).ToHaveCSSAsync("overflow", "hidden");
        // Reset in another session, then check that the stale editor cannot overwrite it.
        await freshPage.Locator("[data-open=customize]").ClickAsync();
        await freshPage.Locator("#preferences [type=reset]").ClickAsync();
        await freshPage.Locator("#preferences [type=submit]").ClickAsync();
        await Expect(freshPage.Locator("#customize")).ToBeHiddenAsync();
        await Expect(freshPage.Locator(".scenario").First).ToHaveAttributeAsync("data-scenario", budget.Id.ToString());
        await Expect(freshPage.Locator(".scenario").First.Locator("[data-widget]:visible")).ToHaveCountAsync(2);
        await page.Locator("[data-open=customize]").ClickAsync();
        await page.Locator("#preferences [type=submit]").ClickAsync();
        var conflict = page.Locator("#preferences [role=alert]");
        await Expect(conflict).ToBeVisibleAsync();
        await Expect(conflict).ToContainTextAsync(culture == "fr-FR" ? "Rechargez" : "Reload");
        await page.Keyboard.PressAsync("Escape");
        await page.ReloadAsync();
        await Expect(first.Locator("[data-widget]:visible")).ToHaveCountAsync(2);
        await Expect(cards.Last.Locator(".scenario-body")).ToBeVisibleAsync();
        await first.Locator(".budget-follow").ClickAsync();
        await Expect(cards).ToHaveCountAsync(1);
        Assert.Empty(errors);
    }
}
