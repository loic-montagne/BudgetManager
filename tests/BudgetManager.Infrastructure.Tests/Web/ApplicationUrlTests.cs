using BudgetManager.Infrastructure.Api;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class ApplicationUrlTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Fact]
    public void RelativePublicUrl_CannotBeUsedToBuildEmailLinks()
    {
        using var services = new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        var links = services.GetRequiredService<LinkGenerator>();
        var options = Options.Create(new ApplicationOptions { PublicUrl = new Uri("/finance", UriKind.Relative) });

        var error = Assert.Throws<InvalidOperationException>(() => new ApplicationUrlBuilder(links, options));

        Assert.Contains("Application:PublicUrl", error.Message);
    }

    [Theory]
    [InlineData("https://example.test/finance")]
    [InlineData("https://example.test/finance/")]
    public async Task GetPageUrl_WhenHostedUnderSubpath_PreservesPublicBaseAndEscapesToken(string baseUrl)
    {
        await using var application = new BudgetManagerWebFactory(DatabaseConnectionString);
        var links = application.Services.GetRequiredService<LinkGenerator>();
        var builder = new ApplicationUrlBuilder(links,
            Options.Create(new ApplicationOptions { PublicUrl = new Uri(baseUrl) }));

        var link = new Uri(builder.GetPageUrl("/Account/ResetPassword", new { area = "Identity", code = "ab+c/d=" }));

        Assert.Equal("example.test", link.Host);
        Assert.Equal("/finance/Identity/Account/ResetPassword", link.AbsolutePath);
        Assert.Equal("ab+c/d=", QueryHelpers.ParseQuery(link.Query)["code"].ToString());
    }

    [Fact]
    public async Task DevPageUrl_RequiresActiveRequestAndUsesItsOrigin()
    {
        await using var application = new BudgetManagerWebFactory(DatabaseConnectionString);
        var links = application.Services.GetRequiredService<LinkGenerator>();
        var accessor = new HttpContextAccessor();
        var builder = new DevApplicationUrlBuilder(links, accessor);
        Assert.Throws<InvalidOperationException>(() => builder.GetPageUrl("/Account/Login", new { area = "Identity" }));
        var context = new DefaultHttpContext { RequestServices = application.Services };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost", 7443);
        accessor.HttpContext = context;
        try
        {
            var link = builder.GetPageUrl("/Account/Login", new { area = "Identity" });

            Assert.Equal("https://localhost:7443/Identity/Account/Login", link);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    [Fact]
    public void GetPageUrl_WhenRoutingHasNoEndpoints_RejectsUnresolvedLinks()
    {
        using var services = new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        var links = services.GetRequiredService<LinkGenerator>();
        var options = Options.Create(new ApplicationOptions { PublicUrl = new Uri("https://example.test/") });
        var production = new ApplicationUrlBuilder(links, options);
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");
        var accessor = new HttpContextAccessor { HttpContext = context };
        try
        {
            var development = new DevApplicationUrlBuilder(links, accessor);
            Assert.Throws<InvalidOperationException>(() => production.GetPageUrl("/Account/ResetPassword"));
            Assert.Throws<InvalidOperationException>(() => development.GetPageUrl("/Account/ResetPassword"));
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }
}
