using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BudgetManager.Application.Abstractions.Email;
using BudgetManager.Application.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Infrastructure.Tests.Fixtures;
using BudgetManager.Web.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class AdministrationAccessTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Fact]
    public async Task BudgetCategoryForms_ShowUsageInEditAndPreserveItAfterRename()
    {
        const string newName = "Household costs";
        const string newDescription = "Updated description";
        var (administrator, budget, category, _, _) = await TestData.AddBudgetGraphAsync(Context, CurrentUser);
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);

        var add = await client.GetStringAsync("/BudgetCategory/GetAddPartial", cancellationToken);
        Assert.Contains("name=\"Description\"", add);
        Assert.DoesNotContain("name=\"BudgetsCount\"", add);
        var edit = await client.GetStringAsync($"/BudgetCategory/GetEditPartial/{category.Id}", cancellationToken);
        var usage = Regex.Match(edit, "<input\\b[^>]*\\bname=\"BudgetsCount\"[^>]*>").Value;
        Assert.Contains("readonly", usage);
        Assert.Contains("value=\"1\"", usage);
        Assert.Contains(category.Name, edit);

        var page = await client.GetStringAsync("/BudgetCategory/Index", cancellationToken);
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "The page should render an antiforgery token.");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Id"] = category.Id.ToString(),
            ["Name"] = newName,
            ["Description"] = newDescription,
            ["BudgetsCount"] = "0",
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value)
        });
        using var saved = await client.PostAsync("/BudgetCategory/PostEdit", content, cancellationToken);
        saved.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await saved.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(result.RootElement.GetProperty("success").GetBoolean());

        await using var verification = CreateContext();
        var updated = await verification.Set<BudgetCategory>().SingleAsync(x => x.Id == category.Id, cancellationToken);
        Assert.Equal(newName, updated.Name);
        Assert.Equal(newDescription, updated.Description);
        var link = Assert.Single(await verification.Set<BudgetCategoryAssociation>()
            .Where(x => x.CategoryId == category.Id).ToListAsync(cancellationToken));
        Assert.Equal(budget.Id, link.BudgetId);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task EditAndListUser_WhenActivationStateVaries_ReflectsThatState(
        bool activated, bool hasSentEmail)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var target = TestData.User("target");
        target.EmailConfirmed = activated;
        if (hasSentEmail)
        {
            target.ActivationEmailSentOn = new DateTimeOffset(2026, 8, 10, 8, 0, 0, TimeSpan.Zero);
            target.ActivationEmailExpiresOn = target.ActivationEmailSentOn.Value.AddDays(7);
        }
        Context.Add(target);
        await Context.SaveChangesAsync(cancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);

        var partial = await client.GetStringAsync($"/User/GetEditPartial/{target.Id}", cancellationToken);
        var emailInput = Regex.Match(partial, "<input\\b[^>]*\\bname=\"Email\"[^>]*>").Value;
        Assert.Contains("readonly", emailInput);
        Assert.Contains(target.Email!, emailInput);
        Assert.Contains(activated ? "User account activated" : "User account not activated", partial);
        Assert.Equal(hasSentEmail, partial.Contains("Activation email sent on", StringComparison.Ordinal));
        Assert.Equal(hasSentEmail, partial.Contains("Valid until", StringComparison.Ordinal));

        var filter = activated ? "true" : "false";
        var url = $"/User/GetDatatable?draw=1&start=0&length=10&isActivated={filter}&search%5Bvalue%5D={Uri.EscapeDataString(target.Email!)}";
        using var json = JsonDocument.Parse(await client.GetStringAsync(url, cancellationToken));
        var row = Assert.Single(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(target.Email, row[3].GetString());
        var status = row[5].GetString();
        if (activated)
        {
            Assert.Equal("1", status);
        }
        else
        {
            Assert.StartsWith("0", status);
            Assert.Equal(hasSentEmail, status!.Contains("Activation email sent on", StringComparison.Ordinal));
            Assert.Equal(hasSentEmail, status.Contains("Valid until", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task AddUserForm_DefaultsToStandardRoleAndAllowsEmailEntry()
    {
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);

        var partial = await client.GetStringAsync("/User/GetAddPartial", TestContext.Current.CancellationToken);

        var role = Regex.Match(partial, "<option\\b[^>]*\\bvalue=\"User\"[^>]*>").Value;
        Assert.Contains("selected", role);
        var emailInput = Regex.Match(partial, "<input\\b[^>]*\\bname=\"Email\"[^>]*>").Value;
        Assert.NotEmpty(emailInput);
        Assert.DoesNotContain("readonly", emailInput);
    }

    [Fact]
    public async Task AccountForms_WhenOpeningAddAndEdit_AllowOnlyTheIntendedFields()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var (_, account) = await TestData.AddBankAndAccountAsync(Context, bankName: "Zulu Bank");
        var firstBank = TestData.Bank("Alpha Bank", "AGRIFRPP");
        Context.Add(firstBank);
        await Context.SaveChangesAsync(cancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);

        var add = await client.GetStringAsync("/Account/GetAddPartial", cancellationToken);
        var edit = await client.GetStringAsync($"/Account/GetEditPartial/{account.Id}", cancellationToken);

        var addBank = Regex.Match(add, "<select\\b[^>]*\\bname=\"BankId\"[^>]*>").Value;
        Assert.NotEmpty(addBank);
        Assert.DoesNotContain("disabled", addBank);
        var addOption = Regex.Match(add, $"<option\\b[^>]*\\bvalue=\"{firstBank.Id}\"[^>]*>").Value;
        Assert.Contains("selected", addOption);
        var addIban = Regex.Match(add, "<input\\b[^>]*\\bname=\"Iban\"[^>]*>").Value;
        Assert.NotEmpty(addIban);
        Assert.DoesNotContain("readonly", addIban);

        var editBank = Regex.Match(edit, "<select\\b[^>]*\\bname=\"BankId\"[^>]*>").Value;
        Assert.Contains("disabled", editBank);
        var editOption = Regex.Match(edit, $"<option\\b[^>]*\\bvalue=\"{account.BankId}\"[^>]*>").Value;
        Assert.Contains("selected", editOption);
        var editIban = Regex.Match(edit, "<input\\b[^>]*\\bname=\"Iban\"[^>]*>").Value;
        Assert.Contains("readonly", editIban);
    }

    [Fact]
    public async Task AccountDatatable_WhenUserIsNotAdministrator_DoesNotDiscloseAccounts()
    {
        const string accountName = "Restricted account";
        const string url = "/Account/GetDatatable?draw=1&start=0&length=10";
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = await TestData.AddUserAsync(Context);
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var (_, account) = await TestData.AddBankAndAccountAsync(Context, accountName: accountName);

        await using var adminFactory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var adminClient = CreateClient(adminFactory);
        var authorizedBody = await adminClient.GetStringAsync(url, cancellationToken);
        Assert.Contains(accountName, authorizedBody);

        await using var userFactory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var userClient = CreateClient(userFactory);

        using var response = await userClient.GetAsync(url, cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.DoesNotContain(accountName, body);
        Assert.DoesNotContain(account.Iban.Value, body);
    }

    [Fact]
    public async Task AddBank_WhenAntiforgeryTokenIsMissing_RejectsRequestWithoutWriting()
    {
        const string bankName = "New bank";
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);
        using var page = await client.GetAsync("/Bank/Index", cancellationToken);
        page.EnsureSuccessStatusCode();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = bankName,
            ["Bic"] = "BNPAFRPP"
        });

        using var response = await client.PostAsync("/Bank/PostAdd", form, cancellationToken);

        await using var verificationContext = CreateContext();
        var bankExists = await verificationContext.Set<Bank>().AnyAsync(bank => bank.Name == bankName, cancellationToken);
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.False(bankExists));
    }

    [Theory]
    [InlineData(ApplicationRoles.Administrator, false, HttpStatusCode.BadRequest)]
    [InlineData(ApplicationRoles.User, true, HttpStatusCode.Forbidden)]
    public async Task CloseAccount_WhenRequestLacksAuthorizationOrAntiforgeryToken_KeepsAccountOpen(
        string role, bool includeToken, HttpStatusCode expectedStatus)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = await TestData.AddUserAsync(Context);
        CurrentUser.UserId = user.Id;
        var (_, account) = await TestData.AddBankAndAccountAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id, role);
        using var client = CreateClient(factory);
        var page = await client.GetStringAsync("/Home/Index", cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Account/Close?id={account.Id}");
        if (includeToken)
        {
            var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            Assert.True(token.Success, "The page should render an antiforgery token.");
            request.Headers.Add("XSRF-TOKEN", WebUtility.HtmlDecode(token.Groups[1].Value));
        }

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(expectedStatus, response.StatusCode);
        await using var verificationContext = CreateContext();
        var persisted = await verificationContext.Set<Account>().SingleAsync(x => x.Id == account.Id, cancellationToken);
        Assert.False(persisted.IsClosed);
    }

    [Fact]
    public async Task DeleteBudgetCategory_WhenAntiforgeryTokenIsMissing_KeepsCategory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var category = TestData.Category();
        Context.Add(category);
        await Context.SaveChangesAsync(cancellationToken);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        using var client = CreateClient(factory);
        using var page = await client.GetAsync("/BudgetCategory/Index", cancellationToken);
        page.EnsureSuccessStatusCode();

        using var response = await client.PostAsync($"/BudgetCategory/Delete?id={category.Id}", null, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var verificationContext = CreateContext();
        Assert.True(await verificationContext.Set<BudgetCategory>().AnyAsync(x => x.Id == category.Id, cancellationToken));
    }

    [Fact]
    public async Task SendActivationEmail_WhenAntiforgeryTokenIsMissing_DoesNotSendOrUpdateUser()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await TestData.AddUserAsync(Context, "administrator");
        CurrentUser.UserId = administrator.Id;
        var pendingUser = TestData.User("pending");
        pendingUser.EmailConfirmed = false;
        Context.Add(pendingUser);
        await Context.SaveChangesAsync(cancellationToken);
        var emailSender = Substitute.For<ITemplatedEmailSender>();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, administrator.Id, ApplicationRoles.Administrator);
        await using var configuredFactory = factory.WithWebHostBuilder(
            builder => builder.ConfigureServices(services => services.AddSingleton(emailSender)));
        using var client = CreateClient(configuredFactory);
        using var page = await client.GetAsync("/User/Index", cancellationToken);
        page.EnsureSuccessStatusCode();

        using var response = await client.PostAsync($"/User/SendActivationEmail?id={pendingUser.Id}", null, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(emailSender.ReceivedCalls());
        await using var verificationContext = CreateContext();
        var persisted = await verificationContext.Users.SingleAsync(x => x.Id == pendingUser.Id, cancellationToken);
        Assert.Null(persisted.ActivationEmailSentOn);
        Assert.Null(persisted.ActivationEmailExpiresOn);
    }

    private static HttpClient CreateClient(WebApplicationFactory<BudgetController> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
}
