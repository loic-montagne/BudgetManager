using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BudgetManager.Application.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using BudgetManager.Web.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class BudgetCategoryWorkflowTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Fact]
    public async Task CreateTransaction_WithoutOpenAccounts_ShowsMessageInsteadOfFields()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, _, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        account.Close();
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(
            $"/Budget/GetCreateTransactionPartial/{budget.Id}?categoryId={category.Id}&culture=en-US", ct);

        Assert.Contains("data-transaction-no-accounts>No open accounts are available for this transaction.", html);
        Assert.DoesNotContain("name=\"Amount\"", html);
    }

    [Fact]
    public async Task EditTransaction_InternalTransfer_KeepsClosedDestinationAvailable()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var destination = TestData.Account(bank.Id, "Reserve", 2);
        Context.Add(destination);
        var transfer = budget.AddTransaction(category.Id, account.Id, "Transfer", TransactionType.Transfer,
            50, PaymentMethod.BankTransfer, destination.Id, owner.Id);
        destination.Close();
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(
            $"/Budget/GetEditTransactionPartial/{budget.Id}?transactionId={transfer.Id}&culture=en-US", ct);

        var option = Assert.Single(html.Split('\n'), line => line.Contains($"value=\"{destination.Id}\""));
        Assert.Contains("selected", option);
        Assert.Contains(">Reserve (Main Bank, closed)</option>", option);
        Assert.Contains("data-transaction-method-field hidden", html);
        Assert.Contains("<option value=\"\">Select an account</option>", html);
    }

    [Theory]
    [InlineData(true, "Origin account", "External account")]
    [InlineData(false, "Destination account", "Reserve (Main Bank)")]
    public async Task TransactionDetails_LockedBudget_ShowsTransferCounterparty(
        bool externalIncome, string label, string counterparty)
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var destination = TestData.Account(bank.Id, "Reserve", 2);
        Context.Add(destination);
        var transfer = budget.AddTransaction(category.Id, account.Id, "Payment",
            externalIncome ? TransactionType.Income : TransactionType.Transfer,
            50, PaymentMethod.BankTransfer, externalIncome ? null : destination.Id, owner.Id);
        budget.Lock(owner.Id);
        await Context.SaveChangesAsync(ct);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(
            $"/Budget/GetTransactionDetailsPartial/{budget.Id}?transactionId={transfer.Id}&culture=en-US", ct);

        Assert.Matches($"<label [^>]*for=\"TransferAccountId\"[^>]*>{label}</label>", html);
        Assert.Contains($"id=\"TransferAccountId\" value=\"{counterparty}\"", html);
        Assert.DoesNotContain("<select", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BudgetDetails_WhenOpened_ShowsReadOnlyFieldsAndAuditActor(bool userAudited)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await TestData.AddUserAsync(Context, "owner");
        CurrentUser.UserId = userAudited ? owner.Id : null;
        var budget = Budget.Create("Audited budget", owner.Id);
        Context.Add(budget);
        await Context.SaveChangesAsync(cancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);

        var html = await client.GetStringAsync($"/Budget/GetDetailsPartial/{budget.Id}", cancellationToken);

        var nameInput = Regex.Match(html, "<input\\b[^>]*\\bname=\"Name\"[^>]*>").Value;
        Assert.Contains("readonly", nameInput);
        Assert.Contains("value=\"Audited budget\"", nameInput);
        Assert.Contains("Created by", html);
        Assert.Contains("Updated by", html);
        if (userAudited)
        {
            Assert.Contains(owner.FirstName, html);
            Assert.Contains(owner.LastName, html);
        }
        else
        {
            Assert.Equal(2, Regex.Matches(html, "value=\"System\"").Count);
        }
    }

    [Fact]
    public async Task CreateBudget_WhenNameIsAlreadyUsed_ShowsFieldErrorWithoutCreatingAnything()
    {
        var (budget, ownerId, _, _, _) = await SeedBudgetAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);
        var form = await client.GetStringAsync("/Budget/Create", cancellationToken);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = budget.Name,
            ["__RequestVerificationToken"] = ExtractToken(form)
        });

        using var response = await client.PostAsync("/Budget/Create", content, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.Matches("data-valmsg-for=\"Name\"[^>]*>This budget name is already in use\\.<", html);
        await using var verification = CreateContext();
        Assert.Equal(budget.Id, Assert.Single(await verification.Set<Budget>().Select(x => x.Id).ToListAsync(cancellationToken)));
    }

    [Theory]
    [InlineData(nameof(BudgetController.Index))]
    [InlineData(nameof(BudgetController.GetEditPartial))]
    [InlineData(nameof(BudgetController.GetDetailsPartial))]
    [InlineData(nameof(BudgetController.GetCategoriesPartial))]
    public async Task BudgetRead_WhenUserHasNoAccess_ReturnsNotFound(string action)
    {
        var (budget, _, _, _, _) = await SeedBudgetAsync();
        var otherUser = await TestData.AddUserAsync(Context, "other");
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, otherUser.Id);
        using var client = CreateClient(factory);
        var cancellationToken = TestContext.Current.CancellationToken;

        using var response = await client.GetAsync($"/Budget/{action}/{budget.Id}", cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.DoesNotContain(budget.Name, body);
        Assert.DoesNotContain("Existing category", body);
    }

    [Fact]
    public async Task Create_WhenFormIsValid_RedirectsToBudgetOwnedByCurrentUser()
    {
        const string name = "New household budget";
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await TestData.AddUserAsync(Context, "owner");
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        var page = await client.GetStringAsync("/Budget/Create", cancellationToken);
        var form = Regex.Match(page, "<form\\b[^>]*class=\"manage-form\"[^>]*>(.*?)</form>", RegexOptions.Singleline);
        Assert.True(form.Success, "The budget creation page should render its form.");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name,
            ["__RequestVerificationToken"] = ExtractToken(form.Groups[1].Value)
        });

        using var response = await client.PostAsync("/Budget/Create", content, cancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var verificationContext = CreateContext();
        var budget = await verificationContext.Set<Budget>()
            .Include(x => x.Accesses)
            .SingleAsync(x => x.Name == name, cancellationToken);
        Assert.Equal(owner.Id, Assert.Single(budget.Accesses, access => access.IsOwner).UserId);
        var location = response.Headers.Location;
        Assert.NotNull(location);
        Assert.Contains(budget.Id.ToString(), location.OriginalString);
        var budgetPage = await client.GetStringAsync(location, cancellationToken);
        Assert.Contains(name, budgetPage);
        Assert.Contains("class=\"budget-empty-overview\"", budgetPage);
        Assert.Contains("class=\"budget-balance budget-balance-neutral\"", budgetPage);
        Assert.DoesNotContain("id=\"budget-bank-operations-title\"", budgetPage);
    }

    [Fact]
    public async Task TransferOwnership_RejectsInvalidRequestsWithoutChangingOwner()
    {
        var ct = TestContext.Current.CancellationToken;
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var member = await TestData.AddUserAsync(Context, "delegate");
        var pending = await TestData.AddUserAsync(Context, "pending");
        pending.EmailConfirmed = false;
        budget.SetPermissions(member.Id, Permission.View | Permission.Share, owner.Id);
        await Context.SaveChangesAsync(ct);

        await using var memberFactory = new BudgetManagerWebFactory(DatabaseConnectionString, member.Id);
        using var memberClient = CreateClient(memberFactory);
        using var form = await memberClient.GetAsync($"/Budget/GetTransferOwnershipPartial/{budget.Id}", ct);
        Assert.Equal(HttpStatusCode.Forbidden, form.StatusCode);
        using var lookup = await memberClient.GetAsync($"/Budget/FindTransferOwnershipUser?budgetId={budget.Id}&email={owner.Email}", ct);
        Assert.Equal(HttpStatusCode.Forbidden, lookup.StatusCode);

        var version = Convert.ToBase64String(budget.RowVersion);
        async Task<HttpResponseMessage> TransferAsync(HttpClient client, Guid target, string token)
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = budget.Id.ToString(),
                ["userId"] = target.ToString(),
                ["RowVersion"] = version,
                ["__RequestVerificationToken"] = token
            });
            return await client.PostAsync("/Budget/TransferOwnership", content, ct);
        }

        var other = await TestData.AddUserAsync(Context, "other");
        using var forged = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Id"] = budget.Id.ToString(),
            ["RowVersion"] = version,
            ["Accesses[0].UserId"] = other.Id.ToString(),
            ["Accesses[0].Share"] = "true",
            ["Accesses[0].CanManage"] = "true",
            ["__RequestVerificationToken"] = await GetTokenAsync(memberClient, budget.Id)
        });
        using var forbidden = await memberClient.PostAsync("/Budget/UpdateAccesses", forged, ct);
        Assert.False(await ReadSuccessAsync(forbidden));
        using var denied = await TransferAsync(memberClient, other.Id, await GetTokenAsync(memberClient, budget.Id));
        Assert.False(await ReadSuccessAsync(denied));
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);
        using var invalid = await TransferAsync(client, member.Id, string.Empty);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var missing = await client.GetAsync($"/Budget/FindTransferOwnershipUser?budgetId={budget.Id}&email={pending.Email}", ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        foreach (var target in new[] { owner.Id, pending.Id, Guid.NewGuid(), Guid.Empty })
        {
            using var response = await TransferAsync(client, target, token);
            Assert.False(await ReadSuccessAsync(response));
        }

        budget.Rename("Renamed before confirmation", owner.Id);
        await Context.SaveChangesAsync(ct);
        using var stale = await TransferAsync(client, other.Id, token);
        using var body = JsonDocument.Parse(await stale.Content.ReadAsStringAsync(ct));
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Contains("budget", body.RootElement.GetProperty("error").GetString(), StringComparison.OrdinalIgnoreCase);

        await using var verification = CreateContext();
        var accesses = await verification.Set<BudgetAccess>().Where(x => x.BudgetId == budget.Id).ToListAsync(ct);
        Assert.Equal(owner.Id, Assert.Single(accesses, x => x.IsOwner).UserId);
        Assert.DoesNotContain(accesses, x => x.UserId == pending.Id || x.UserId == other.Id);
    }

    [Fact]
    public async Task Delete_WhenBudgetIsShared_OnlyOwnerCanDeleteIt()
    {
        var (owner, budget, category, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var editor = await TestData.AddUserAsync(Context, "editor");
        budget.SetPermissions(editor.Id, Permission.Edit | Permission.View, owner.Id);
        var cancellationToken = TestContext.Current.CancellationToken;
        await Context.SaveChangesAsync(cancellationToken);

        await using var editorFactory = new BudgetManagerWebFactory(DatabaseConnectionString, editor.Id);
        using var editorClient = CreateClient(editorFactory);
        using var denied = await PostActionAsync(editorClient, "Delete", budget.Id, await GetTokenAsync(editorClient, budget.Id));

        Assert.False(await ReadSuccessAsync(denied));
        Assert.Equal([category.Id], await ReadCategoryIdsAsync(budget.Id));
        await using (var verificationContext = CreateContext())
        {
            Assert.True(await verificationContext.Set<Budget>().AnyAsync(x => x.Id == budget.Id, cancellationToken));
            Assert.True(await verificationContext.Set<Transaction>().AnyAsync(x => x.BudgetId == budget.Id, cancellationToken));
        }

        await using var ownerFactory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var ownerClient = CreateClient(ownerFactory);
        using var accepted = await PostActionAsync(ownerClient, "Delete", budget.Id, await GetTokenAsync(ownerClient, budget.Id));

        Assert.True(await ReadSuccessAsync(accepted));
        await using var deletedContext = CreateContext();
        Assert.False(await deletedContext.Set<Budget>().AnyAsync(x => x.Id == budget.Id, cancellationToken));
    }

    [Fact]
    public async Task LockAndUnlock_WhenOwnerConfirms_UpdatesAvailableActions()
    {
        var (budget, ownerId, _, _, _) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        var cancellationToken = TestContext.Current.CancellationToken;
        var url = $"/Budget/Index/{budget.Id}";
        var token = await GetTokenAsync(client, budget.Id);

        using var locked = await PostActionAsync(client, "Lock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(locked));
        var lockedPage = await client.GetStringAsync(url, cancellationToken);
        Assert.Contains("data-budget-action=\"unlock\"", lockedPage);
        Assert.DoesNotContain("data-budget-action=\"rename\"", lockedPage);
        Assert.DoesNotContain("data-budget-action=\"add-category\"", lockedPage);

        using var unlocked = await PostActionAsync(client, "Unlock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(unlocked));
        var unlockedPage = await client.GetStringAsync(url, cancellationToken);
        Assert.Contains("data-budget-action=\"lock\"", unlockedPage);
        Assert.Contains("data-budget-action=\"rename\"", unlockedPage);
        Assert.Contains("data-budget-action=\"add-category\"", unlockedPage);
    }

    [Fact]
    public async Task Login_WhenCredentialsAreValid_CookieGrantsAccessToBudget()
    {
        const string password = "Budget-Test-124!";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        var owner = TestData.User("owner");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(owner, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(owner, ApplicationRoles.User)).Succeeded);
        }

        CurrentUser.UserId = owner.Id;
        var budget = Budget.Create("Cookie test budget", owner.Id);
        Context.Add(budget);
        await Context.SaveChangesAsync(cancellationToken);
        var budgetUrl = $"/Budget/Index/{budget.Id}";

        using var challenged = await client.GetAsync(budgetUrl, cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, challenged.StatusCode);
        var loginUrl = challenged.Headers.Location;
        Assert.NotNull(loginUrl);
        Assert.Contains("/Identity/Account/Login", loginUrl.OriginalString);

        var loginPage = await client.GetStringAsync(loginUrl, cancellationToken);
        using var credentials = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = owner.Email!,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = ExtractToken(loginPage)
        });
        using var signedIn = await client.PostAsync(loginUrl, credentials, cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal(budgetUrl, signedIn.Headers.Location?.OriginalString);
        Assert.Contains("Cookie test budget", await client.GetStringAsync(budgetUrl, cancellationToken));
    }

    [Fact]
    public async Task ResetPassword_WhenLinkHasExpired_KeepsPasswordHashUnchanged()
    {
        const string originalPassword = "Budget-Test-124!";
        const string newPassword = "Budget-Test-567!";
        const string resetPath = "/Identity/Account/ResetPassword";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        // A positive lifetime that elapses during the HTTP round trip.
        await using var shortLivedTokens = factory.WithWebHostBuilder(builder => builder.ConfigureServices(
            services => services.PostConfigure<PasswordResetTokenProviderOptions>(
                options => options.TokenLifespan = TimeSpan.FromTicks(1))));
        using var client = CreateClient(shortLivedTokens);
        var account = TestData.User();
        string token;
        string invalidTokenMessage;
        await using (var scope = shortLivedTokens.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(account, originalPassword)).Succeeded);
            token = await users.GeneratePasswordResetTokenAsync(account);
            invalidTokenMessage = users.ErrorDescriber.InvalidToken().Description;
        }
        var originalHash = account.PasswordHash;
        Assert.NotNull(originalHash);
        var link = QueryHelpers.AddQueryString(resetPath, "code", WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)));
        var form = await client.GetStringAsync(link, cancellationToken);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = account.Email!,
            ["Input.Code"] = ExtractFormValue(form, "Input.Code"),
            ["Input.Password"] = newPassword,
            ["Input.ConfirmPassword"] = newPassword,
            ["__RequestVerificationToken"] = ExtractToken(form)
        });

        using var response = await client.PostAsync(resetPath, content, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(WebUtility.HtmlEncode(invalidTokenMessage), await response.Content.ReadAsStringAsync(cancellationToken));
        await using var verificationContext = CreateContext();
        var persisted = await verificationContext.Users.SingleAsync(user => user.Id == account.Id, cancellationToken);
        Assert.Equal(originalHash, persisted.PasswordHash);
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 after restoring LibMan and installing Chromium.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Rename_WhenNameIsAlreadyUsed_AllowsCorrectionAndResubmission()
    {
        const string takenName = "Other budget";
        const string newName = "Renamed household";
        var (budget, ownerId, _, _, _) = await SeedBudgetAsync();
        Context.Add(Budget.Create(takenName, ownerId));
        var cancellationToken = TestContext.Current.CancellationToken;
        await Context.SaveChangesAsync(cancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            Locale = SupportedCultures.French,
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });
        var response = await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        Assert.True(response?.Ok);

        await page.Locator("[data-budget-action='rename']").ClickAsync();
        var name = page.Locator(".js-budget-action-form input[name='Name']");
        var submit = page.Locator(".js-budget-action-form-submit");
        await name.FillAsync(takenName);
        await submit.ClickAsync();

        await Expect(page.Locator(".js-budget-action-form input[name='Name'] + .invalid-feedback"))
            .ToHaveTextAsync("Ce nom de budget est déjà utilisé.");
        await Expect(name).ToBeEditableAsync();
        await using (var verificationContext = CreateContext())
        {
            var persisted = await verificationContext.Set<Budget>().SingleAsync(x => x.Id == budget.Id, cancellationToken);
            Assert.Equal(budget.Name, persisted.Name);
        }

        await name.FillAsync(newName);
        await submit.ClickAsync();

        await Expect(page).ToHaveTitleAsync($"{newName} - Budget Manager");
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 after restoring LibMan and installing Chromium.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Index_WhenCategoriesAreSelectedInTheModal_DisplaysThemAfterReload()
    {
        var (budget, ownerId, _, first, second) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        var response = await page.GotoAsync(new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}").ToString());
        Assert.True(response?.Ok);

        var add = page.Locator("[data-budget-action='add-category']");
        var firstCheckbox = page.Locator($"#category-{first}");
        var secondCheckbox = page.Locator($"#category-{second}");
        await add.ClickAsync();
        await firstCheckbox.CheckAsync();
        await secondCheckbox.CheckAsync();
        await page.Locator(".js-budget-action-form-submit").ClickAsync();

        await Expect(page.Locator(".budget-category-name span"))
            .ToHaveTextAsync(["Existing category", "First category", "Second category"]);
        var maximumColumns = await page.Locator(".budget-categories").EvaluateAsync<int>("grid => { const originals = [...grid.children]; const clones = Array.from({ length: 10 }, (_, index) => originals[index % originals.length].cloneNode(false)); grid.append(...clones); const previousWidth = grid.style.width; grid.style.width = '2400px'; const count = getComputedStyle(grid).gridTemplateColumns.split(' ').length; clones.forEach(clone => clone.remove()); grid.style.width = previousWidth; return count; }");
        Assert.Equal(4, maximumColumns);
        var firstCard = page.Locator(".budget-category").First;
        var categoryTools = page.Locator(".budget-category-card").First.Locator(".budget-category-tools");
        await Expect(categoryTools)
            .ToHaveCSSAsync("align-items", "center");
        var header = firstCard.Locator("summary");
        var verticalOffset = await categoryTools.EvaluateAsync<double>(
            "tools => { const box = tools.getBoundingClientRect(); const icon = tools.closest('.budget-category-card').querySelector('.budget-card-chevron').getBoundingClientRect(); return Math.abs(box.top + box.height / 2 - icon.top - icon.height / 2); }");
        Assert.True(verticalOffset <= 2, $"Category action buttons are offset {verticalOffset}px from the category heading.");
        var emptyState = firstCard.Locator(".budget-empty");
        await Expect(emptyState).ToBeVisibleAsync();
        await header.HoverAsync();
        await Expect(header.Locator(".budget-card-chevron")).ToHaveCSSAsync("border-radius", "50%");
        Assert.Equal("rgba(0, 0, 0, 0)", await header.Locator(".budget-card-chevron")
            .EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        await header.Locator(".budget-card-chevron").HoverAsync();
        Assert.NotEqual("rgba(0, 0, 0, 0)", await header.Locator(".budget-card-chevron")
            .EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        await Expect(emptyState).ToHaveCSSAsync("text-align", "center");
        await Expect(emptyState).ToHaveCSSAsync("place-items", "center");
        await header.PressAsync("Enter");
        Assert.True(await firstCard.Locator(".budget-category-body").EvaluateAsync<int>("el => el.getAnimations().length") > 0);
        await Expect(emptyState).ToBeHiddenAsync();
        await Expect(header.Locator(".budget-totals")).ToBeVisibleAsync();
        await header.PressAsync("Enter");
        await Expect(emptyState).ToBeVisibleAsync();
        await add.ClickAsync();
        await Expect(firstCheckbox).ToBeDisabledAsync();
        await Expect(secondCheckbox).ToBeDisabledAsync();
    }

    [Fact]
    public async Task ReorderCategories_WhenSubmittedOrderIsStale_PreservesTheSavedOrder()
    {
        var (budget, ownerId, existing, first, second) = await SeedBudgetAsync();
        budget.AssociateCategory(first, ownerId);
        budget.AssociateCategory(second, ownerId);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);

        using var saved = await PostCategoryOrderAsync(client, budget.Id, [second, existing, first], [existing, first, second], token);
        using var stale = await PostCategoryOrderAsync(client, budget.Id, [first, existing, second], [existing, first, second], token);

        Assert.True(await ReadSuccessAsync(saved));
        Assert.False(await ReadSuccessAsync(stale));
        Assert.Equal([second, existing, first], await ReadCategoryIdsAsync(budget.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReorderCategories_WhenBudgetCannotBeEdited_PreservesTheSavedOrder(bool locked)
    {
        var (budget, ownerId, existing, first, _) = await SeedBudgetAsync();
        budget.AssociateCategory(first, ownerId);
        var userId = ownerId;
        if (locked)
        {
            budget.Lock(ownerId);
        }
        else
        {
            var viewer = await TestData.AddUserAsync(Context, "viewer");
            userId = viewer.Id;
            budget.SetPermissions(userId, Permission.View, ownerId);
        }
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, userId);
        using var client = CreateClient(factory);
        var html = await client.GetStringAsync($"/Budget/Index/{budget.Id}", TestContext.Current.CancellationToken);

        using var response = await PostCategoryOrderAsync(client, budget.Id, [first, existing], [existing, first], ExtractToken(html));

        Assert.DoesNotContain("budget-category-handle", html);
        Assert.False(await ReadSuccessAsync(response));
        Assert.Equal([existing, first], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium browser tests.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Index_WhenCategoriesAreMoved_SavesPointerAndKeyboardOrderAndRestoresRejectedMoves()
    {
        var (budget, ownerId, existing, first, second) = await SeedBudgetAsync();
        budget.AssociateCategory(first, ownerId);
        budget.AssociateCategory(second, ownerId);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            HasTouch = true,
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });
        var url = new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}?culture=en-US&ui-culture=en-US");
        Assert.True((await page.GotoAsync(url.ToString()))?.Ok);

        var existingCard = page.Locator($"[data-category-id='{existing}']");
        var handle = existingCard.Locator(".budget-category-handle");
        var secondCard = page.Locator($"[data-category-id='{second}']");
        var status = page.Locator("#budget-category-order-status");
        var names = page.Locator(".budget-categories .budget-category-name span");

        await Expect(handle).ToHaveCSSAsync("cursor", "move");
        var start = (await handle.BoundingBoxAsync())!;
        var source = (await existingCard.BoundingBoxAsync())!;
        var destination = (await secondCard.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(start.X + start.Width / 2, start.Y + start.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(destination.X + destination.Width / 2, destination.Y + destination.Height / 2,
            new MouseMoveOptions { Steps = 10 });
        var preview = page.Locator(".budget-reorder-preview");
        await Expect(preview).ToBeVisibleAsync();
        await Expect(secondCard.Locator("summary")).ToHaveCSSAsync("cursor", "move");
        await Expect(names).ToHaveTextAsync(["First category", "Second category", "Existing category"]);
        var previewBounds = (await preview.BoundingBoxAsync())!;
        var expectedPreviewX = destination.X + destination.Width / 2 - (start.X + start.Width / 2 - source.X);
        Assert.InRange(previewBounds.X, expectedPreviewX - 1, expectedPreviewX + 1);
        Assert.Equal([existing, first, second], await ReadCategoryIdsAsync(budget.Id));
        await page.Mouse.UpAsync();
        await Expect(status).ToHaveTextAsync("Category order saved.");
        await Expect(names).ToHaveTextAsync(["First category", "Second category", "Existing category"]);
        await Expect(preview).ToHaveCountAsync(0);

        await handle.PressAsync("ArrowLeft");
        await Expect(status).ToHaveTextAsync("Category order saved.");
        await Expect(handle).ToBeFocusedAsync();
        Assert.Equal([first, existing, second], await ReadCategoryIdsAsync(budget.Id));

        await page.SetViewportSizeAsync(390, 844);
        var firstCard = page.Locator($"[data-category-id='{first}']");
        start = (await handle.BoundingBoxAsync())!;
        destination = (await firstCard.BoundingBoxAsync())!;
        var touch = await page.Context.NewCDPSessionAsync(page);
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchStart", ["touchPoints"] = new[] { new { x = start.X + start.Width / 2, y = start.Y + start.Height / 2 } }
        });
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchMove", ["touchPoints"] = new[] { new { x = destination.X + destination.Width / 2, y = destination.Y + destination.Height / 2 } }
        });
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>()
        });
        await Expect(status).ToHaveTextAsync("Category order saved.");
        Assert.Equal([existing, first, second], await ReadCategoryIdsAsync(budget.Id));

        await page.ReloadAsync();
        await Expect(names).ToHaveTextAsync(["Existing category", "First category", "Second category"]);

        var token = await GetTokenAsync(client, budget.Id);
        using var locked = await PostActionAsync(client, "Lock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(locked));
        await handle.PressAsync("ArrowDown");
        await Expect(status).ToContainTextAsync("The previous order was restored.");
        await Expect(names).ToHaveTextAsync(["Existing category", "First category", "Second category"]);
        await Expect(handle).ToBeFocusedAsync();
    }

    [Fact]
    public async Task AssociateCategories_WhenTwoCategoriesAreSelected_AppendsBothInSubmittedOrder()
    {
        var (budget, ownerId, existing, first, second) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);
        var partial = await client.GetStringAsync(
            $"/Budget/GetCategoriesPartial/{budget.Id}", TestContext.Current.CancellationToken);

        Assert.Contains("name=\"CategoriesIds\"", partial);
        Assert.Contains($"value=\"{first}\"", partial);
        Assert.Contains($"value=\"{second}\"", partial);

        using var response = await PostCategoriesAsync(client, budget.Id, [second, first], token);

        Assert.True(await ReadSuccessAsync(response));
        Assert.Equal([existing, second, first], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact]
    public async Task AssociateCategories_WhenSelectionContainsAnExistingCategory_PersistsNothing()
    {
        var (budget, ownerId, existing, first, _) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);

        using var response = await PostCategoriesAsync(client, budget.Id, [first, existing], token);

        Assert.False(await ReadSuccessAsync(response));
        Assert.Equal([existing], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact]
    public async Task AssociateCategories_WhenUserCanOnlyView_PersistsNothing()
    {
        var (budget, ownerId, existing, first, _) = await SeedBudgetAsync();
        var viewer = await TestData.AddUserAsync(Context, "viewer");
        budget.SetPermissions(viewer.Id, Permission.View, ownerId);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, viewer.Id);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);

        using var response = await PostCategoriesAsync(client, budget.Id, [first], token);

        Assert.False(await ReadSuccessAsync(response));
        Assert.Equal([existing], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact]
    public async Task AssociateCategories_WhenBudgetIsLockedAfterFormLoads_PersistsNothing()
    {
        var (budget, ownerId, existing, first, _) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);
        using var partial = await client.GetAsync(
            $"/Budget/GetCategoriesPartial/{budget.Id}", TestContext.Current.CancellationToken);
        partial.EnsureSuccessStatusCode();
        budget.Lock(ownerId);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        using var response = await PostCategoriesAsync(client, budget.Id, [first], token);

        Assert.False(await ReadSuccessAsync(response));
        Assert.Equal([existing], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact]
    public async Task AssociateCategories_WhenAntiforgeryTokenIsMissing_RejectsRequestWithoutWriting()
    {
        var (budget, ownerId, existing, first, _) = await SeedBudgetAsync();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);
        await GetTokenAsync(client, budget.Id);

        using var response = await PostCategoriesAsync(client, budget.Id, [first]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([existing], await ReadCategoryIdsAsync(budget.Id));
    }

    [Fact]
    public async Task DissociateCategory_WhenCategoryContainsTransactions_PreservesTheCategory()
    {
        var (owner, budget, category, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Budget/DissociateCategory/{budget.Id}?categoryId={category.Id}");
        request.Headers.Add("XSRF-TOKEN", token);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.False(await ReadSuccessAsync(response));
        Assert.Equal([category.Id], await ReadCategoryIdsAsync(budget.Id));
    }

    [Theory]
    [InlineData("fr-FR", "12,34", true)]
    [InlineData("en-US", "12.34", true)]
    [InlineData("en-US", "12,34", false)]
    public async Task CreateTransaction_ParsesAmountUsingTheRequestCulture(string culture, string amount, bool valid)
    {
        var (owner, budget, category, _, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["BudgetId"] = budget.Id.ToString(),
            ["CategoryId"] = category.Id.ToString(),
            ["AccountId"] = account.Id.ToString(),
            ["Name"] = "Groceries",
            ["Amount"] = amount,
            ["Type"] = nameof(TransactionType.Expense),
            ["Method"] = nameof(PaymentMethod.Cash)
        });

        using var response = await client.PostAsync($"/Budget/CreateTransaction?culture={culture}&ui-culture={culture}",
            content, TestContext.Current.CancellationToken);

        Assert.Equal(valid, await ReadSuccessAsync(response));
        await using var verification = CreateContext();
        var transaction = await verification.Transactions.SingleOrDefaultAsync(
            item => item.BudgetId == budget.Id && item.Name == "Groceries", TestContext.Current.CancellationToken);
        if (valid)
        {
            Assert.NotNull(transaction);
            Assert.Equal(12.34m, transaction.Amount.ToDecimal());
            Assert.Equal(1, transaction.Order);
        }
        else
        {
            Assert.Null(transaction);
        }
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium browser tests.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Index_WhenCategoryActionsAreUsed_CreatesATransferAndRemovesAnEmptyCategory()
    {
        const string emptyName = "<b>Spare</b>";
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var savings = TestData.Account(bank.Id, "Savings", 2);
        var closed = TestData.Account(bank.Id, "Closed", 3);
        closed.Close();
        var empty = TestData.Category(emptyName);
        Context.AddRange(savings, closed, empty);
        budget.AssociateCategory(empty.Id, owner.Id);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        var url = new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}?culture=en-US&ui-culture=en-US");
        Assert.True((await page.GotoAsync(url.ToString()))?.Ok);

        var card = page.Locator($"[data-category-id='{category.Id}']");
        var blockedRemove = card.Locator("[data-budget-action='dissociate-category']");
        await Expect(blockedRemove.Locator(".fa-trash")).ToBeVisibleAsync();
        await blockedRemove.ClickAsync();
        await Expect(page.Locator(".swal2-title")).ToContainTextAsync("This category still contains transactions");
        await Expect(page.Locator(".js-budget-action-confirm-modal")).ToBeHiddenAsync();
        await card.Locator("[data-budget-action='add-transaction']").ClickAsync();
        var form = page.Locator("[data-transaction-form]");
        await Expect(form).ToBeVisibleAsync();
        var source = form.Locator("[name='AccountId']");
        var destination = form.Locator("[name='TransferAccountId']");
        await Expect(source.Locator($"option[value='{closed.Id}']")).ToHaveCountAsync(0);
        await Expect(destination).ToBeHiddenAsync();
        await form.Locator("[name='Name']").FillAsync("Savings transfer");
        await form.Locator("[name='Amount']").FillAsync("20");
        await source.SelectOptionAsync(account.Id.ToString());
        await form.Locator("[name='Method']").SelectOptionAsync(((int)PaymentMethod.BankTransfer).ToString());
        await Expect(destination).ToBeVisibleAsync();
        await Expect(destination.Locator($"option[value='{account.Id}']")).ToBeDisabledAsync();
        await destination.SelectOptionAsync(savings.Id.ToString());
        await page.Locator(".js-budget-action-form-submit").ClickAsync();
        await Expect(card.Locator(".budget-transaction").Last).ToContainTextAsync("Savings transfer");

        await card.Locator("[data-budget-action='add-transaction']").ClickAsync();
        await form.Locator("[name='Name']").FillAsync("Internal transfer");
        await form.Locator("[name='Amount']").FillAsync("15");
        await source.SelectOptionAsync(account.Id.ToString());
        var previousMethod = await form.Locator("[name='Method']").InputValueAsync();
        await form.Locator("[name='Type']").SelectOptionAsync(((int)TransactionType.Transfer).ToString());
        await Expect(form.Locator("[name='Method']")).ToBeHiddenAsync();
        await Expect(destination).ToBeVisibleAsync();
        await form.Locator("[name='Type']").SelectOptionAsync(((int)TransactionType.Expense).ToString());
        await Expect(form.Locator("[name='Method']")).ToBeVisibleAsync();
        await Expect(form.Locator("[name='Method']")).ToHaveValueAsync(previousMethod);
        await Expect(destination).ToBeHiddenAsync();
        await form.Locator("[name='Type']").SelectOptionAsync(((int)TransactionType.Transfer).ToString());
        await Expect(form.Locator("[name='Method']")).ToBeHiddenAsync();
        var selectAccountLabel = await form.GetAttributeAsync("data-select-account-label");
        Assert.False(string.IsNullOrWhiteSpace(selectAccountLabel));
        await Expect(destination.Locator("option[value='']")).ToHaveTextAsync(selectAccountLabel);
        await Expect(destination.Locator($"option[value='{account.Id}']")).ToBeDisabledAsync();
        await page.Locator(".js-budget-action-form-submit").ClickAsync();
        await Expect(destination).ToHaveClassAsync(new Regex("is-invalid"));
        await destination.SelectOptionAsync(savings.Id.ToString());
        await page.Locator(".js-budget-action-form-submit").ClickAsync();

        var internalTransfer = card.Locator(".budget-transaction").Filter(new() { HasText = "Internal transfer" });
        await Expect(internalTransfer).ToContainTextAsync("Current Account (-€15.00) → Savings (+€15.00)");
        await internalTransfer.Locator(".budget-transaction-menu-toggle").ClickAsync();
        await internalTransfer.Locator("[data-budget-action='edit-transaction']").ClickAsync();
        await Expect(destination).ToHaveValueAsync(savings.Id.ToString());
        await form.Locator("[name='Amount']").FillAsync("16");
        await page.Locator(".js-budget-action-form-submit").ClickAsync();
        await Expect(internalTransfer).ToContainTextAsync("Current Account (-€16.00) → Savings (+€16.00)");

        foreach (var (type, name) in new[] { (TransactionType.Income, "External income"), (TransactionType.Expense, "External expense") })
        {
            await card.Locator("[data-budget-action='add-transaction']").ClickAsync();
            await form.Locator("[name='Name']").FillAsync(name);
            await form.Locator("[name='Type']").SelectOptionAsync(((int)type).ToString());
            await form.Locator("[name='Amount']").FillAsync("25");
            await source.SelectOptionAsync(account.Id.ToString());
            await form.Locator("[name='Method']").SelectOptionAsync(((int)PaymentMethod.BankTransfer).ToString());
            await destination.SelectOptionAsync(new SelectOptionValue { Value = "" });
            await page.Locator(".js-budget-action-form-submit").ClickAsync();
            await Expect(card.Locator(".budget-transaction").Last).ToContainTextAsync(name);
        }

        await page.GotoAsync(url.ToString());
        var operations = page.Locator(".budget-bank-operation");
        await Expect(card.Locator(".budget-transaction").Filter(new() { HasText = "External income" }))
            .ToContainTextAsync("External account → Current Account");
        await Expect(operations.Filter(new() { HasText = "External income" })).ToHaveCountAsync(0);
        await Expect(operations.Filter(new() { HasText = "External expense" })).ToContainTextAsync("Current Account → External account");

        var outgoing = card.Locator(".budget-transaction").Filter(new() { HasText = "External expense" });
        await outgoing.Locator(".budget-transaction-menu-toggle").ClickAsync();
        await outgoing.Locator("[data-budget-action='edit-transaction']").ClickAsync();
        await Expect(destination).ToHaveValueAsync("");
        await form.Locator("[name='Name']").FillAsync("Updated external expense");
        await page.Locator(".js-budget-action-form-submit").ClickAsync();
        await Expect(operations.Filter(new() { HasText = "Updated external expense" })).ToContainTextAsync("Current Account");

        var emptyCard = page.Locator($"[data-category-id='{empty.Id}']");
        var remove = emptyCard.Locator("[data-budget-action='dissociate-category']");
        var confirmation = page.Locator(".js-budget-action-confirm-modal");
        await remove.ClickAsync();
        await Expect(confirmation.Locator(".modal-body")).ToContainTextAsync(emptyName);
        await Expect(confirmation.Locator(".modal-body b")).ToHaveCountAsync(0);
        await confirmation.Locator(".js-budget-action-confirm-cancel").ClickAsync();
        await Expect(emptyCard).ToBeVisibleAsync();
        await remove.ClickAsync();
        await confirmation.Locator(".js-budget-action-confirm").ClickAsync();
        await Expect(emptyCard).ToHaveCountAsync(0);
        Assert.Equal([category.Id], await ReadCategoryIdsAsync(budget.Id));
        Assert.True(await Context.Set<BudgetCategory>().AnyAsync(
            item => item.Id == empty.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TransactionPartials_WhenRequestedWithAnotherBudget_ReturnNotFound()
    {
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var transaction = Assert.Single(budget.Transactions);
        var otherBudget = Budget.Create("Other budget", owner.Id);
        Context.Add(otherBudget);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);

        using var edit = await client.GetAsync(
            $"/Budget/GetEditTransactionPartial/{otherBudget.Id}?transactionId={transaction.Id}", TestContext.Current.CancellationToken);
        var token = await GetTokenAsync(client, otherBudget.Id);
        using var locked = await PostActionAsync(client, "Lock", otherBudget.Id, token);
        Assert.True(await ReadSuccessAsync(locked));
        using var details = await client.GetAsync(
            $"/Budget/GetTransactionDetailsPartial/{otherBudget.Id}?transactionId={transaction.Id}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium browser tests.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Index_WhenTransactionMenuIsUsed_EditsViewsAuditAndConfirmsDeletion()
    {
        var (owner, budget, _, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var transaction = Assert.Single(budget.Transactions);
        var savings = TestData.Account(bank.Id, "Savings", 2);
        Context.Add(savings);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            ViewportSize = new ViewportSize { Width = 390, Height = 844 }
        });
        var url = new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}");
        Assert.True((await page.GotoAsync(url.ToString()))?.Ok);

        var row = page.Locator($"[data-transaction-id='{transaction.Id}']");
        var menu = row.Locator(".budget-transaction-menu-toggle");
        var details = row.Locator("[data-budget-action='transaction-details']");
        var edit = row.Locator("[data-budget-action='edit-transaction']");
        var delete = row.Locator("[data-budget-action='delete-transaction']");
        var form = page.Locator("[data-transaction-form]");
        var audit = form.Locator(".budget-transaction-audit input");
        var editSave = page.Locator(".js-budget-action-form-submit");

        await Expect(details).ToHaveCountAsync(0);
        await menu.ClickAsync();
        await edit.ClickAsync();
        await Expect(form.Locator("#Name")).ToHaveValueAsync("Salary");
        await Expect(form.Locator("#Type")).ToHaveJSPropertyAsync("readOnly", true);
        await Expect(form.Locator("#AccountId")).ToHaveJSPropertyAsync("readOnly", true);
        await Expect(audit).ToHaveCountAsync(4);
        var createdOn = await audit.Nth(1).InputValueAsync();
        var updatedOn = await audit.Nth(3).InputValueAsync();
        Assert.NotEmpty(createdOn);
        Assert.NotEmpty(updatedOn);

        await form.Locator("#Name").FillAsync("<b>Updated salary</b>");
        await form.Locator("#Amount").FillAsync("12");
        await form.Locator("#Method").SelectOptionAsync(((int)PaymentMethod.BankTransfer).ToString());
        var destination = form.Locator("#TransferAccountId");
        await Expect(destination.Locator($"option[value='{account.Id}']")).ToBeDisabledAsync();
        await destination.SelectOptionAsync(savings.Id.ToString());
        await editSave.ClickAsync();
        await Expect(row).ToContainTextAsync("<b>Updated salary</b>");

        var token = await GetTokenAsync(client, budget.Id);
        using var locked = await PostActionAsync(client, "Lock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(locked));
        await page.ReloadAsync();
        await Expect(edit).ToHaveCountAsync(0);
        await Expect(delete).ToHaveCountAsync(0);
        await menu.ClickAsync();
        await details.ClickAsync();
        await Expect(form.Locator("#Name")).ToHaveJSPropertyAsync("readOnly", true);
        await Expect(form.Locator("#Name")).ToHaveValueAsync("<b>Updated salary</b>");
        await Expect(form.Locator("#TransferAccountId")).ToHaveValueAsync("Savings (Main Bank)");
        await Expect(editSave).ToBeHiddenAsync();
        await Expect(audit.Nth(1)).ToHaveValueAsync(createdOn);
        await Expect(audit.Nth(3)).Not.ToHaveValueAsync(updatedOn);
        await page.Locator(".js-budget-action-form-close").ClickAsync();

        using var unlocked = await PostActionAsync(client, "Unlock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(unlocked));
        await page.ReloadAsync();
        await menu.ClickAsync();
        await delete.ClickAsync();
        var confirmation = page.Locator(".js-budget-action-confirm-modal");
        await Expect(confirmation.Locator(".modal-body")).ToContainTextAsync("<b>Updated salary</b>");
        await Expect(confirmation.Locator(".modal-body b")).ToHaveCountAsync(0);
        await confirmation.Locator(".js-budget-action-confirm-cancel").ClickAsync();
        await Expect(row).ToBeVisibleAsync();
        await menu.ClickAsync();
        await delete.ClickAsync();
        await confirmation.Locator(".js-budget-action-confirm").ClickAsync();
        await Expect(row).ToHaveCountAsync(0);

        await using var verification = CreateContext();
        Assert.False(await verification.Transactions.AnyAsync(item => item.Id == transaction.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReorderTransactions_WhenRequestIsStaleOrContainsAnotherCategory_PreservesTheSavedOrder()
    {
        var (owner, budget, category, _, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var first = Assert.Single(budget.Transactions);
        var otherCategory = TestData.Category("Other category");
        Context.Add(otherCategory);
        budget.AssociateCategory(otherCategory.Id, owner.Id);
        var second = budget.AddTransaction(category.Id, account.Id, "Groceries", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner.Id);
        var other = budget.AddTransaction(otherCategory.Id, account.Id, "Other", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner.Id);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);
        var token = await GetTokenAsync(client, budget.Id);

        using var saved = await PostTransactionOrderAsync(client, budget.Id, category.Id, [second.Id, first.Id], [first.Id, second.Id], token);
        using var stale = await PostTransactionOrderAsync(client, budget.Id, category.Id, [first.Id, second.Id], [first.Id, second.Id], token);
        using var foreign = await PostTransactionOrderAsync(client, budget.Id, category.Id, [first.Id, other.Id], [second.Id, first.Id], token);

        Assert.True(await ReadSuccessAsync(saved));
        Assert.False(await ReadSuccessAsync(stale));
        Assert.False(await ReadSuccessAsync(foreign));
        Assert.Equal([second.Id, first.Id], await ReadTransactionIdsAsync(budget.Id, category.Id));
        Assert.Equal([other.Id], await ReadTransactionIdsAsync(budget.Id, otherCategory.Id));
    }

    [Fact(Skip = "Set BUDGETMANAGER_BROWSER_TESTS=1 to run Chromium browser tests.",
        SkipType = typeof(AccountTableBrowserTests), SkipUnless = nameof(AccountTableBrowserTests.BrowserTestsEnabled))]
    public async Task Index_WhenTransactionsAreMoved_SavesOnlyDropsAndKeyboardMovesWithinTheCategory()
    {
        var (owner, budget, category, _, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var first = Assert.Single(budget.Transactions);
        var otherCategory = TestData.Category("Other category");
        Context.Add(otherCategory);
        budget.AssociateCategory(otherCategory.Id, owner.Id);
        var second = budget.AddTransaction(category.Id, account.Id, "Groceries", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner.Id);
        var third = budget.AddTransaction(category.Id, account.Id, "Savings", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner.Id);
        var other = budget.AddTransaction(otherCategory.Id, account.Id, "Other", TransactionType.Expense, 10, PaymentMethod.Cash, null, owner.Id);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            HasTouch = true,
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });
        var url = new Uri(client.BaseAddress!, $"/Budget/Index/{budget.Id}?culture=en-US&ui-culture=en-US");
        Assert.True((await page.GotoAsync(url.ToString()))?.Ok);

        var card = page.Locator($"[data-category-id='{category.Id}']");
        var rows = card.Locator(".budget-transaction");
        var handle = card.Locator($"[data-transaction-id='{first.Id}'] .budget-transaction-handle");
        var lastRow = card.Locator($"[data-transaction-id='{third.Id}']");
        var foreignRow = page.Locator($"[data-transaction-id='{other.Id}']");
        var status = page.Locator($"#transaction-order-status-{category.Id}");
        var preview = page.Locator(".budget-reorder-preview");

        var start = (await handle.BoundingBoxAsync())!;
        var destination = (await lastRow.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(start.X + start.Width / 2, start.Y + start.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(start.X + start.Width / 2, destination.Y + destination.Height / 2,
            new MouseMoveOptions { Steps = 10 });
        await Expect(preview).ToBeVisibleAsync();
        await Expect(rows.Last).ToContainTextAsync("Salary");
        Assert.Equal([first.Id, second.Id, third.Id], await ReadTransactionIdsAsync(budget.Id, category.Id));

        destination = (await foreignRow.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(destination.X + destination.Width / 2, destination.Y + destination.Height / 2);
        await page.Mouse.UpAsync();
        await Expect(preview).ToHaveCountAsync(0);
        await Expect(rows.First).ToContainTextAsync("Salary");

        start = (await handle.BoundingBoxAsync())!;
        destination = (await lastRow.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(start.X + start.Width / 2, start.Y + start.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(start.X + start.Width / 2, destination.Y + destination.Height / 2,
            new MouseMoveOptions { Steps = 10 });
        await page.Mouse.UpAsync();
        await Expect(status).ToHaveTextAsync("Transaction order saved.");
        Assert.Equal([second.Id, third.Id, first.Id], await ReadTransactionIdsAsync(budget.Id, category.Id));

        await handle.PressAsync("ArrowUp");
        await Expect(status).ToHaveTextAsync("Transaction order saved.");
        await Expect(handle).ToBeFocusedAsync();
        Assert.Equal([second.Id, first.Id, third.Id], await ReadTransactionIdsAsync(budget.Id, category.Id));

        await page.SetViewportSizeAsync(390, 844);
        await page.ReloadAsync();
        await Expect(rows.First).ToContainTextAsync("Groceries");
        start = (await handle.BoundingBoxAsync())!;
        destination = (await rows.First.BoundingBoxAsync())!;
        var touch = await page.Context.NewCDPSessionAsync(page);
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchStart", ["touchPoints"] = new[] { new { x = start.X + start.Width / 2, y = start.Y + start.Height / 2 } }
        });
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchMove", ["touchPoints"] = new[] { new { x = start.X + start.Width / 2, y = destination.Y + destination.Height / 2 } }
        });
        await Expect(preview).ToBeVisibleAsync();
        await Expect(rows.First).ToContainTextAsync("Salary");
        await touch.SendAsync("Input.dispatchTouchEvent", new()
        {
            ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>()
        });
        await Expect(status).ToHaveTextAsync("Transaction order saved.");
        Assert.Equal([first.Id, second.Id, third.Id], await ReadTransactionIdsAsync(budget.Id, category.Id));
        Assert.Equal([other.Id], await ReadTransactionIdsAsync(budget.Id, otherCategory.Id));

        await page.ReloadAsync();
        await Expect(rows.First).ToContainTextAsync("Salary");
        var token = await GetTokenAsync(client, budget.Id);
        using var locked = await PostActionAsync(client, "Lock", budget.Id, token);
        Assert.True(await ReadSuccessAsync(locked));
        await handle.PressAsync("ArrowDown");
        await Expect(status).ToContainTextAsync("The previous order was restored.");
        await Expect(rows.First).ToContainTextAsync("Salary");
        await page.ReloadAsync();
        await Expect(card.Locator(".budget-transaction-handle")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(50, "€75.00", "+€2,425.00", "positive")]
    [InlineData(3000, "€3,025.00", "-€525.00", "negative")]
    public async Task Index_WhenCategoryHasTransactions_RendersTotalsAndTransactionsInStoredOrder(
        int transferAmount, string expenses, string balance, string balanceClass)
    {
        var (owner, budget, category, bank, account) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var savings = TestData.Account(bank.Id, "Savings", 2);
        Context.Add(savings);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        budget.AddTransaction(category.Id, account.Id, "Savings transfer", TransactionType.Expense, transferAmount,
            PaymentMethod.BankTransfer, savings.Id, owner.Id);
        budget.AddTransaction(category.Id, account.Id, "Groceries", TransactionType.Expense, 25m,
            PaymentMethod.CreditCard, null, owner.Id);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(
            $"/Budget/Index/{budget.Id}?culture=en-US&ui-culture=en-US", TestContext.Current.CancellationToken));

        Assert.Equal(2, Regex.Matches(html, Regex.Escape($"<strong class=\"budget-expense\">{expenses}</strong>")).Count);
        Assert.Equal(2, Regex.Matches(html, @"<strong class=""budget-income"">€2,500\.00</strong>").Count);
        var balanceMarkup = $"<strong class=\"budget-balance budget-balance-{balanceClass}\">{balance}</strong>";
        Assert.Equal(2, Regex.Matches(html, Regex.Escape(balanceMarkup)).Count);
        Assert.Contains("Current Account → Savings", html);
        Assert.Contains("Bank transfer", html);
        Assert.Contains("id=\"budget-bank-operations-title\"", html);
        Assert.Equal(3, Regex.Matches(html, "class=\"budget-bank-operation\"").Count);
        Assert.Contains("<strong>€2,500.00</strong>", html);
        Assert.Contains("<strong>€25.00</strong>", html);
        Assert.Matches(@"class=""budget-bank-operation-method"">\s*Bank transfer\s*</span>\s*<strong>\s*Current Account → Savings", html);
        Assert.Matches(@"class=""budget-bank-operation-method"">\s*Cash withdrawal\s*</span>\s*<strong>\s*Current Account", html);
        Assert.Contains("· Cash", html);
        Assert.Matches(@"(?s)<span>Salary</span>.*<span>Savings transfer</span>.*<span>Groceries</span>", html);

        var frenchHtml = WebUtility.HtmlDecode(await client.GetStringAsync(
            $"/Budget/Index/{budget.Id}?culture=fr-FR&ui-culture=fr-FR", TestContext.Current.CancellationToken));
        Assert.Matches(@"class=""budget-bank-operation-method"">\s*Retrait\s*</span>", frenchHtml);
        Assert.Contains("· Espèces", frenchHtml);
    }

    [Fact]
    public async Task Index_WhenBudgetOnlyHasAnExternalIncomingTransfer_HidesTheBankOperationsBlock()
    {
        var (owner, budget, _, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var salary = Assert.Single(budget.Transactions);
        budget.ChangeTransactionMethod(salary.Id, PaymentMethod.BankTransfer, null, owner.Id);
        var token = TestContext.Current.CancellationToken;
        await Context.SaveChangesAsync(token);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, owner.Id);
        using var client = CreateClient(factory);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(
            $"/Budget/Index/{budget.Id}?culture=en-US&ui-culture=en-US", token));

        Assert.Contains("External account → Current Account", html);
        Assert.Contains("class=\"budget-income\">€2,500.00", html);
        Assert.DoesNotContain("id=\"budget-bank-operations-title\"", html);
    }

    [Fact]
    public async Task Index_WhenCategoryNameContainsMarkup_RendersItAsText()
    {
        const string categoryName = "<b>Food</b> & Drinks";
        var (budget, ownerId, _, _, _) = await SeedBudgetAsync(categoryName);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, ownerId);
        using var client = CreateClient(factory);

        var html = await client.GetStringAsync($"/Budget/Index/{budget.Id}", TestContext.Current.CancellationToken);

        Assert.Contains(WebUtility.HtmlEncode(categoryName), html);
        Assert.DoesNotContain(categoryName, html);
    }

    private async Task<(Budget Budget, Guid OwnerId, Guid Existing, Guid First, Guid Second)> SeedBudgetAsync(
        string existingName = "Existing category")
    {
        var owner = await TestData.AddUserAsync(Context, "owner");
        CurrentUser.UserId = owner.Id;
        var existing = TestData.Category(existingName);
        var first = TestData.Category("First category");
        var second = TestData.Category("Second category");
        var budget = Budget.Create("Household", owner.Id);
        budget.AssociateCategory(existing.Id, owner.Id);
        Context.AddRange(existing, first, second, budget);
        await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (budget, owner.Id, existing.Id, first.Id, second.Id);
    }

    private static HttpClient CreateClient(WebApplicationFactory<BudgetController> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private static async Task<string> GetTokenAsync(HttpClient client, Guid budgetId)
    {
        var html = await client.GetStringAsync($"/Budget/Index/{budgetId}", TestContext.Current.CancellationToken);
        return ExtractToken(html);
    }

    private static string ExtractToken(string html) => ExtractFormValue(html, "__RequestVerificationToken");

    private static string ExtractFormValue(string html, string name)
    {
        var input = Regex.Match(html, $"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]+)\"");
        Assert.True(input.Success, $"The page should render a value for {name}.");
        return WebUtility.HtmlDecode(input.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostActionAsync(HttpClient client, string action, Guid budgetId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Budget/{action}?id={budgetId}");
        request.Headers.Add("XSRF-TOKEN", token);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> PostCategoriesAsync(
        HttpClient client, Guid budgetId, Guid[] categoryIds, string? token = null)
    {
        var values = new List<KeyValuePair<string, string>> { new("Id", budgetId.ToString()) };
        values.AddRange(categoryIds.Select(id => new KeyValuePair<string, string>("CategoriesIds", id.ToString())));
        if (token is not null)
            values.Add(new("__RequestVerificationToken", token));

        using var content = new FormUrlEncodedContent(values);
        return await client.PostAsync("/Budget/AssociateCategories", content, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> PostCategoryOrderAsync(
        HttpClient client, Guid budgetId, Guid[] categoryIds, Guid[] expectedIds, string token)
    {
        var values = categoryIds.Select(id => new KeyValuePair<string, string>("categoriesIds", id.ToString()))
            .Concat(expectedIds.Select(id => new KeyValuePair<string, string>("expectedCategoriesIds", id.ToString())));
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Budget/ReorderCategories/{budgetId}")
        {
            Content = new FormUrlEncodedContent(values)
        };
        request.Headers.Add("XSRF-TOKEN", token);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> PostTransactionOrderAsync(
        HttpClient client, Guid budgetId, Guid categoryId, Guid[] transactionIds, Guid[] expectedIds, string token)
    {
        var values = transactionIds.Select(id => new KeyValuePair<string, string>("TransactionsIds", id.ToString()))
            .Concat(expectedIds.Select(id => new KeyValuePair<string, string>("ExpectedTransactionsIds", id.ToString())));
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Budget/ReorderTransactions/{budgetId}?categoryId={categoryId}")
        {
            Content = new FormUrlEncodedContent(values)
        };
        request.Headers.Add("XSRF-TOKEN", token);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<bool> ReadSuccessAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        return body.RootElement.GetProperty("success").GetBoolean();
    }

    private async Task<Guid[]> ReadCategoryIdsAsync(Guid budgetId)
    {
        await using var verificationContext = CreateContext();
        return await verificationContext.Set<BudgetCategoryAssociation>()
            .Where(association => association.BudgetId == budgetId)
            .OrderBy(association => association.Order)
            .Select(association => association.CategoryId)
            .ToArrayAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Guid[]> ReadTransactionIdsAsync(Guid budgetId, Guid categoryId)
    {
        await using var verificationContext = CreateContext();
        return await verificationContext.Transactions
            .Where(transaction => transaction.BudgetId == budgetId && transaction.CategoryId == categoryId)
            .OrderBy(transaction => transaction.Order)
            .Select(transaction => transaction.Id)
            .ToArrayAsync(TestContext.Current.CancellationToken);
    }
}
