using BudgetManager.Application.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class AccountTableBrowserTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    public static bool BrowserTestsEnabled =>
        Environment.GetEnvironmentVariable("BUDGETMANAGER_BROWSER_TESTS") == "1";

    private static async Task AssertSavingsLabelAlignmentAsync(ILocator checkbox)
    {
        await Expect(checkbox).ToBeVisibleAsync();
        var offsets = await checkbox.EvaluateAsync<double[]>("""
            input => {
                const box = input.getBoundingClientRect();
                const label = input.labels[0].getBoundingClientRect();
                return [label.left - box.right, label.y + label.height / 2 - (box.y + box.height / 2)];
            }
            """);

        Assert.True(offsets[0] > 0, "The label must be spaced away from the checkbox.");
        Assert.InRange(Math.Abs(offsets[1]), 0d, 1d);
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 after restoring LibMan and installing Chromium.",
        SkipUnless = nameof(BrowserTestsEnabled))]
    public async Task SavingsAccount_CanBeCreatedAndReclassifiedWithoutRenaming()
    {
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        Context.Add(TestData.Bank("Main bank"));
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(
            DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        await page.GotoAsync(new Uri(client.BaseAddress!, "/Account/Index").ToString());

        await page.Locator(".js-entity-add").ClickAsync();
        var form = page.Locator(".js-entity-edit-modal .js-entity-form");
        var savings = form.Locator("input[type=checkbox][name=IsSavingsAccount]");
        await Expect(savings).Not.ToBeCheckedAsync();
        await AssertSavingsLabelAlignmentAsync(savings);
        await form.Locator("input[name=Name]").FillAsync("Livret");
        await form.Locator("input[name=Iban]").FillAsync(TestData.Iban(1));
        await savings.CheckAsync();
        await page.Locator(".js-entity-save").ClickAsync();
        var icon = page.Locator(".js-entity-table .fa-piggy-bank");
        await Expect(icon).ToBeVisibleAsync();

        await page.Locator(".js-entity-table .js-entity-edit").ClickAsync();
        await Expect(savings).ToBeCheckedAsync();
        await AssertSavingsLabelAlignmentAsync(savings);
        await savings.UncheckAsync();
        await page.Locator(".js-entity-save").ClickAsync();
        await Expect(icon).ToHaveCountAsync(0);

        await using var verification = CreateContext();
        var account = await verification.Set<Account>().SingleAsync(TestContext.Current.CancellationToken);
        Assert.False(account.IsSavingsAccount);
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 after restoring LibMan and installing Chromium.",
        SkipUnless = nameof(BrowserTestsEnabled))]
    public async Task AdminModals_WhenCreatingBankAndClosingAccount_PersistBothChanges()
    {
        const string bankName = "New bank";
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var (_, account) = await TestData.AddBankAndAccountAsync(Context, accountName: "Account to close");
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

        var banksPage = await page.GotoAsync(new Uri(client.BaseAddress!, "/Bank/Index").ToString());
        Assert.True(banksPage?.Ok);
        await page.Locator(".js-entity-add").ClickAsync();
        var form = page.Locator(".js-entity-edit-modal .js-entity-form");
        await form.Locator("input[name='Name']").FillAsync(bankName);
        await form.Locator("input[name='Bic']").FillAsync("AGRIFRPP");
        await page.Locator(".js-entity-save").ClickAsync();
        await Expect(page.Locator(".js-entity-table tbody")).ToContainTextAsync(bankName);

        var accountsPage = await page.GotoAsync(new Uri(client.BaseAddress!, "/Account/Index").ToString());
        Assert.True(accountsPage?.Ok);
        var close = page.Locator($".js-entity-close[data-id='{account.Id}']");
        await close.ClickAsync();
        await page.Locator(".js-entity-confirm").ClickAsync();
        await Expect(close).ToHaveCountAsync(0);

        await using var verificationContext = CreateContext();
        Assert.True(await verificationContext.Set<Bank>().AnyAsync(x => x.Name == bankName, cancellationToken));
        var persisted = await verificationContext.Set<Account>().SingleAsync(x => x.Id == account.Id, cancellationToken);
        Assert.True(persisted.IsClosed);
    }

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
        accounts[^1].SetSavingsAccount(true);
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

        var bankFilter = page.Locator(".js-account-bank-filter + .btn-group button.multiselect");
        await bankFilter.ClickAsync();
        await page.Locator("button.multiselect-option").Filter(new LocatorFilterOptions { HasText = "Other Bank" }).ClickAsync();
        await bankFilter.ClickAsync();
        await Expect(names).ToHaveTextAsync(accounts.Take(10).Select(account => account.Name));

        await page.Locator(".js-entity-table thead th").Nth(5).ClickAsync();
        var sortedNames = accounts.OrderBy(account => account.Iban.Value, StringComparer.Ordinal)
            .Select(account => account.Name)
            .ToArray();
        await Expect(names).ToHaveTextAsync(sortedNames.Take(10));

        await page.Locator(".dt-paging .next").ClickAsync();
        await Expect(names).ToHaveTextAsync(sortedNames.Skip(10));

        var lastAccount = accounts.Single(account => account.Name == sortedNames.Last());
        await page.Locator(".js-entity-table .js-entity-edit").ClickAsync();
        var newName = lastAccount.Name + " updated";
        await page.Locator(".js-entity-edit-modal input[name=Name]").FillAsync(newName);
        await page.Locator(".js-entity-save").ClickAsync();
        await Expect(names).ToHaveTextAsync([newName]);

        var savingsName = accounts[^1] == lastAccount ? newName : accounts[^1].Name;
        var savings = page.Locator(".js-account-savings-filter");
        await savings.SelectOptionAsync("true");
        Assert.True(await savings.EvaluateAsync<bool>("""
            select => {
                const expected = select.cloneNode(true);
                expected.style.cssText = "width: auto; position: absolute; visibility: hidden";
                select.parentNode.append(expected);
                const fits = select.offsetWidth >= expected.offsetWidth;
                expected.remove();
                return fits;
            }
            """));
        await Expect(names).ToHaveTextAsync([savingsName]);
        await Expect(page.Locator(".js-entity-table tbody td:nth-child(4) .fa-piggy-bank")).ToBeVisibleAsync();
        var state = page.Locator(".js-account-state-filter");
        await state.SelectOptionAsync("true");
        await Expect(names).ToHaveCountAsync(0);
        await state.SelectOptionAsync("false");
        await Expect(names).ToHaveTextAsync([savingsName]);
        await savings.SelectOptionAsync("false");
        await Expect(names).ToHaveCountAsync(10);
        await Expect(page.Locator(".js-entity-table .fa-piggy-bank")).ToHaveCountAsync(0);
        await savings.SelectOptionAsync("");
        await Expect(page.Locator(".dt-paging .next")).ToBeEnabledAsync();

        var header = page.Locator(".js-entity-table thead th").Nth(3);
        await header.ClickAsync();
        await Expect(header).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(names).ToHaveCountAsync(10);
        await Expect(page.Locator(".js-entity-table .fa-piggy-bank")).ToHaveCountAsync(0);
        await header.ClickAsync();
        await Expect(names.First).ToHaveTextAsync(savingsName);
    }
}
