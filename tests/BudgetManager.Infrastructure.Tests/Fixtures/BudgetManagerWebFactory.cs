using System.Security.Claims;
using System.Text.Encodings.Web;
using BudgetManager.Application.Common;
using BudgetManager.Web.Controllers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BudgetManager.Infrastructure.Tests.Fixtures;

internal sealed class BudgetManagerWebFactory(string connectionString, Guid? userId = null, string role = ApplicationRoles.User)
    : WebApplicationFactory<BudgetController>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["AllowedHosts"] = "localhost;127.0.0.1",
                ["Seed:Users:Enabled"] = "false",
                ["Smtp:Host"] = "localhost",
                ["Smtp:Port"] = "25",
                ["Smtp:FromAddress"] = "tests@example.test",
                ["Smtp:FromName"] = "Budget Manager Tests"
            }));

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSolutionRelativeContentRoot("src/BudgetManager.Web");
        if (userId is not Guid authenticatedUserId)
            return;

        builder.ConfigureServices(services =>
        {
            services.AddSingleton(new TestIdentity(authenticatedUserId, role));
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName, _ => { });
        });
    }

    private sealed record TestIdentity(Guid UserId, string Role);

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        TestIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "BudgetManager.Tests";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            Claim[] claims =
            [
                new(ClaimTypes.NameIdentifier, identity.UserId.ToString()),
                new(ClaimTypes.Name, "Budget Manager Tests"),
                new(ClaimTypes.Role, identity.Role)
            ];

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }
}
