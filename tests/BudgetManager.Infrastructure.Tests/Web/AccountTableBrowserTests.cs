using BudgetManager.Application.Common;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class AccountTableBrowserTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    public static bool BrowserTestsEnabled =>
        Environment.GetEnvironmentVariable("BUDGETMANAGER_BROWSER_TESTS") == "1";

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 after restoring LibMan and installing Chromium.",
        SkipUnless = nameof(BrowserTestsEnabled))]
    public async Task Index_WhenFilteringSortingAndPaging_DisplaysTheExpectedAccounts()
    {
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var selectedBank = TestData.Bank("Selected Bank");
        var otherBank = TestData.Bank("Other Bank", "AGRIFRPP");
        var accounts = Enumerable.Range(1, 11)
            .Select(number => TestData.Account(selectedBank.Id, $"Selected account {number:00}", number))
            .ToArray();
        Context.AddRange(selectedBank, otherBank);
        Context.AddRange(accounts);
        Context.Add(TestData.Account(otherBank.Id, "Other account", 12));
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var factory = new BudgetManagerWebFactory(
            DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });

        var response = await page.GotoAsync(new Uri(client.BaseAddress!, "/Account/Index").ToString());
        Assert.True(response?.Ok);
        var names = page.Locator(".js-entity-table tbody tr td:nth-child(3)");
        await Expect(names.First).ToHaveTextAsync("Other account");

        await page.Locator(".js-account-bank-filter + .btn-group button.multiselect").ClickAsync();
        await page.Locator("button.multiselect-option").Filter(new LocatorFilterOptions { HasText = "Other Bank" }).ClickAsync();
        await Expect(names).ToHaveTextAsync(accounts.Take(10).Select(account => account.Name));

        await page.Locator(".js-entity-table thead th").Nth(4).ClickAsync();
        var sortedNames = accounts.OrderBy(account => account.Iban.Value, StringComparer.Ordinal)
            .Select(account => account.Name)
            .ToArray();
        await Expect(names).ToHaveTextAsync(sortedNames.Take(10));

        await page.Locator(".dt-paging .next").ClickAsync();
        await Expect(names).ToHaveTextAsync(sortedNames.Skip(10));
    }
}
