using System.Net;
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
