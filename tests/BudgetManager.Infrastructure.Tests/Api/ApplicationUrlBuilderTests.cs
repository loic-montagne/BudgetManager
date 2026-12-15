using BudgetManager.Infrastructure.Api;
using BudgetManager.Infrastructure.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Api;

public sealed class ApplicationUrlBuilderTests
{
    private const string Page = "/Account/ResetPassword";

    [Theory]
    [InlineData("https://budget.example.test/finance")]
    [InlineData("https://budget.example.test/finance/")]
    public void ProductionUrl_PreservesPublicSubpathAndEncodedRouteValues(string publicUrl)
    {
        var links = Substitute.For<LinkGenerator>();
        links.GetPathByAddress(Arg.Any<RouteValuesAddress>(),
                Arg.Is<RouteValueDictionary>(values =>
                    (string?)values["page"] == Page && (string?)values["area"] == "Identity" &&
                    (string?)values["code"] == "ab+c/d="),
                Arg.Any<PathString>(), Arg.Any<FragmentString>(), Arg.Any<LinkOptions>())
            .Returns("/Identity/Account/ResetPassword?code=ab%2Bc%2Fd%3D");
        var builder = new ApplicationUrlBuilder(links, Options.Create(new ApplicationOptions { PublicUrl = new Uri(publicUrl) }));

        var url = new Uri(builder.GetPageUrl(Page, new { area = "Identity", code = "ab+c/d=" }));

        Assert.Equal("https", url.Scheme);
        Assert.Equal("budget.example.test", url.Host);
        Assert.Equal("/finance/Identity/Account/ResetPassword", url.AbsolutePath);
        Assert.Equal("ab+c/d=", QueryHelpers.ParseQuery(url.Query)["code"].ToString());
    }

    [Fact]
    public void ProductionUrl_RejectsARelativePublicBase()
    {
        var options = Options.Create(new ApplicationOptions { PublicUrl = new Uri("/finance", UriKind.Relative) });

        var error = Assert.Throws<InvalidOperationException>(() => new ApplicationUrlBuilder(Substitute.For<LinkGenerator>(), options));

        Assert.Contains("Application:PublicUrl", error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetPageUrl_WhenRouteCannotBeResolved_ReportsThePage(bool development)
    {
        using var services = new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        var links = services.GetRequiredService<LinkGenerator>();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Scheme = "https";
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);

        var error = Assert.Throws<InvalidOperationException>(() => development
            ? new DevApplicationUrlBuilder(links, accessor).GetPageUrl(Page)
            : new ApplicationUrlBuilder(links,
                Options.Create(new ApplicationOptions { PublicUrl = new Uri("https://budget.example.test/") })).GetPageUrl(Page));

        Assert.Contains(Page, error.Message);
    }

    [Fact]
    public void DevelopmentUrl_UsesTheActiveRequestAndItsScheme()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost", 7443);
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var links = Substitute.For<LinkGenerator>();
        links.GetUriByAddress(context, Arg.Any<RouteValuesAddress>(), Arg.Any<RouteValueDictionary>(),
            Arg.Any<RouteValueDictionary>(), "https", Arg.Any<HostString?>(),
            Arg.Any<PathString?>(), Arg.Any<FragmentString>(), Arg.Any<LinkOptions>())
            .Returns("https://localhost:7443/Identity/Account/ResetPassword");
        var builder = new DevApplicationUrlBuilder(links, accessor);

        var url = builder.GetPageUrl(Page, new { area = "Identity" });

        Assert.Equal("https://localhost:7443/Identity/Account/ResetPassword", url);
    }

    [Fact]
    public void DevelopmentUrl_RequiresAnActiveRequest()
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns((HttpContext?)null);
        var builder = new DevApplicationUrlBuilder(Substitute.For<LinkGenerator>(), accessor);

        var error = Assert.Throws<InvalidOperationException>(() => builder.GetPageUrl(Page));

        Assert.Contains("HTTP context", error.Message);
    }
}
