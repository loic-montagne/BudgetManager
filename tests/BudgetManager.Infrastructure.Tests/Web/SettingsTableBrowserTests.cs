using BudgetManager.Application.Common;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class SettingsTableBrowserTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    public static bool BrowserTestsEnabled => AccountTableBrowserTests.BrowserTestsEnabled;

    [Theory(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium.", SkipUnless = nameof(BrowserTestsEnabled))]
    [InlineData("Bank")]
    [InlineData("BudgetCategory")]
    [InlineData("Account")]
    [InlineData("User")]
    public async Task Delete_StaysOnSecondPageUntilItsLastRowIsRemoved(string controller)
    {
        var admin = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = admin.Id;
        var bank = TestData.Bank();
        if (controller == "Account")
            Context.Add(bank);

        for (var index = 1; index <= 12; index++)
        {
            var name = $"Row {index:00}";
            switch (controller)
            {
                case "Bank":
                    Context.Add(TestData.Bank(name, $"BNPAFRPP{index:000}"));
                    break;
                case "BudgetCategory":
                    Context.Add(TestData.Category(name));
                    break;
                case "Account":
                    Context.Add(TestData.Account(bank.Id, name, index));
                    break;
                case "User":
                    var user = TestData.User();
                    user.LastName = name;
                    Context.Add(user);
                    break;
            }
        }
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, admin.Id, ApplicationRoles.Administrator);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1920, Height = 1080 } });
        page.SetDefaultTimeout(7000);
        await page.GotoAsync(new Uri(client.BaseAddress!, $"/{controller}/Index").ToString());
        var rows = page.Locator(".js-entity-table tbody tr");
        await Expect(rows).ToHaveCountAsync(10);
        await page.RunAndWaitForResponseAsync(
            () => page.Locator(".dt-search input").FillAsync("Row"),
            response => response.Url.Contains("/GetDatatable", StringComparison.OrdinalIgnoreCase)
                && response.Url.Contains("Row", StringComparison.Ordinal));
        await Expect(rows.First).ToContainTextAsync("Row 01");
        await page.Locator(".dt-paging .next").ClickAsync();
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.First).ToContainTextAsync("Row 11");

        async Task DeleteFirstRowAsync()
        {
            await rows.First.Locator(".js-entity-delete").ClickAsync();
            await page.Locator(".js-entity-confirm").ClickAsync();
        }

        await DeleteFirstRowAsync();
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows.First).ToContainTextAsync("Row 12");
        await DeleteFirstRowAsync();
        await Expect(rows).ToHaveCountAsync(10);
        await Expect(rows.First).ToContainTextAsync("Row 01");
        await Expect(page.Locator(".dt-search input")).ToHaveValueAsync("Row");
    }
}
