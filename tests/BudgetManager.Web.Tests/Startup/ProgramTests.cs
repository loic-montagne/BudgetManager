using System.Net;
using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Web.Authentication;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.Debug;
using Microsoft.Extensions.Logging.EventSource;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Startup;

public sealed class ProgramTests
{
    private const string LoginPath = "/Identity/Account/Login";
    private static readonly Uri BaseAddress = new("https://budgetmanager.example.test");

    [Fact]
    public async Task Startup_InitializesDatabaseWithTheApplicationStoppingToken()
    {
        await using var factory = new StartupWebFactory();

        var lifetime = factory.Services.GetRequiredService<IHostApplicationLifetime>();

        await factory.Seeder.Received(1).SeedAsync(lifetime.ApplicationStopping);
    }

    [Fact]
    public async Task Startup_RegistersTheWebServicesAndApplicationMediator()
    {
        await using var factory = new StartupWebFactory();
        using var scope = factory.Services.CreateScope();

        Assert.IsType<CurrentUser>(scope.ServiceProvider.GetRequiredService<ICurrentUser>());
        Assert.IsType<BusinessErrorLocalizer>(scope.ServiceProvider.GetRequiredService<IBusinessErrorLocalizer>());
        Assert.IsAssignableFrom<ISender>(scope.ServiceProvider.GetRequiredService<ISender>());
        Assert.IsAssignableFrom<IHttpContextAccessor>(scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>());
    }

    [Fact]
    public async Task Logging_UsesConsoleAndDebugProviders()
    {
        await using var factory = new StartupWebFactory();

        var providers = factory.Services.GetServices<ILoggerProvider>().ToArray();

        Assert.Contains(providers, provider => provider is ConsoleLoggerProvider);
        Assert.Contains(providers, provider => provider is DebugLoggerProvider);
        Assert.DoesNotContain(providers, provider => provider is EventSourceLoggerProvider);
    }

    [Fact]
    public async Task ForwardedHeaders_ConfigurationEnablesSchemeAndClientAddressForOneProxyHop()
    {
        await using var factory = new StartupWebFactory();

        var options = factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);
        Assert.Contains(IPAddress.Loopback, options.KnownProxies);
        Assert.Contains(IPAddress.IPv6Loopback, options.KnownProxies);
    }

    [Fact]
    public async Task Antiforgery_UsesTheHeaderSentByForms()
    {
        await using var factory = new StartupWebFactory();

        var options = factory.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;

        Assert.Equal("XSRF-TOKEN", options.HeaderName);
    }

    [Fact]
    public async Task IdentityCookie_UsesTheApplicationLoginAndAccessDeniedPages()
    {
        await using var factory = new StartupWebFactory();

        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);

        Assert.Equal(LoginPath, options.LoginPath.Value);
        Assert.Equal("/Identity/Account/AccessDenied", options.AccessDeniedPath.Value);
    }

    [Theory]
    [InlineData("/Identity/Account/ActivateAccountConfirmation")]
    [InlineData("/Identity/Account/ForgotPasswordConfirmation")]
    [InlineData("/Identity/Account/Lockout")]
    [InlineData("/Identity/Account/ResetPasswordConfirmation")]
    public async Task IdentityConfirmationPages_RenderForAnonymousUsers(string path)
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<body", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Localization_UsesTheSharedResourcesForValidation()
    {
        await using var factory = new StartupWebFactory();
        var localizers = Substitute.For<IStringLocalizerFactory>();
        var expectedLocalizer = Substitute.For<IStringLocalizer>();
        localizers.Create(typeof(SharedResource)).Returns(expectedLocalizer);

        var options = factory.Services.GetRequiredService<IOptions<MvcDataAnnotationsLocalizationOptions>>().Value;
        var resources = factory.Services.GetRequiredService<IOptions<LocalizationOptions>>().Value;

        Assert.Equal("Resources", resources.ResourcesPath);
        Assert.NotNull(options.DataAnnotationLocalizerProvider);
        Assert.Same(expectedLocalizer, options.DataAnnotationLocalizerProvider(typeof(object), localizers));
    }

    [Fact]
    public async Task Localization_SupportsBothLanguagesAndDefaultsToFrench()
    {
        await using var factory = new StartupWebFactory();

        var options = factory.Services.GetRequiredService<IOptions<RequestLocalizationOptions>>().Value;

        Assert.Equal("fr-FR", options.DefaultRequestCulture.Culture.Name);
        Assert.Equal("fr-FR", options.DefaultRequestCulture.UICulture.Name);
        Assert.Equal(["en-US", "fr-FR"], options.SupportedCultures!.Select(culture => culture.Name).Order());
        Assert.Equal(["en-US", "fr-FR"], options.SupportedUICultures!.Select(culture => culture.Name).Order());
    }

    [Theory]
    [InlineData("", "fr-FR")]
    [InlineData("?culture=en-US&ui-culture=en-US", "en-US")]
    public async Task LoginPage_RendersInTheNegotiatedLanguage(string queryString, string language)
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(LoginPath + queryString, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains($"<html lang=\"{language}\"", html);
    }

    [Fact]
    public async Task Home_ChallengesAnonymousRequestsThroughTheLoginPage()
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(LoginPath, response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task StaticFiles_ServesSiteIconToAnonymousClients()
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/favicon.ico", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HttpRequest_RedirectsToTheSamePathOnHttps()
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);
        var address = new Uri("http://budgetmanager.example.test" + LoginPath);

        using var response = await client.GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(new Uri(BaseAddress, LoginPath), response.Headers.Location);
    }

    [Fact]
    public async Task RequestFromLoopbackProxy_UsesForwardedHttpsScheme()
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory, context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });
        var address = new Uri("http://budgetmanager.example.test" + LoginPath);

        using var response = await client.GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(nameof(Environments.Development), false)]
    [InlineData(nameof(Environments.Production), true)]
    public async Task Hsts_IsEnabledInProductionOnly(string environment, bool expected)
    {
        await using var factory = new StartupWebFactory(environment);
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(LoginPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected, response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task ProductionException_RendersTheErrorPage()
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/StartupProbe/Fail?culture=en-US&ui-culture=en-US", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("An error occurred while processing your request.", html);
    }

    [Theory]
    [InlineData("/StartupProbe/Login", 10)]
    [InlineData("/StartupProbe/EmailSecurity", 2)]
    public async Task RateLimiter_RejectsRequestsAboveTheConfiguredPolicyLimit(string path, int permittedRequests)
    {
        await using var factory = new StartupWebFactory();
        using var client = CreateClient(factory);
        var token = TestContext.Current.CancellationToken;

        for (var index = 0; index < permittedRequests; index++)
        {
            using var permitted = await client.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.OK, permitted.StatusCode);
        }

        using var rejected = await client.GetAsync(path, token);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Theory]
    [InlineData("/StartupProbe/Login", 10)]
    [InlineData("/StartupProbe/EmailSecurity", 2)]
    public async Task RateLimiter_TracksSeparateClientsIndependently(string path, int permittedRequests)
    {
        await using var factory = new StartupWebFactory();
        var firstAddress = IPAddress.Parse("192.0.2.1");
        var secondAddress = IPAddress.Parse("192.0.2.2");
        using var first = CreateClient(factory, context => context.Connection.RemoteIpAddress = firstAddress);
        using var second = CreateClient(factory, context => context.Connection.RemoteIpAddress = secondAddress);
        var token = TestContext.Current.CancellationToken;

        for (var index = 0; index < permittedRequests; index++)
        {
            using var response = await first.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var rejected = await first.GetAsync(path, token);
        using var allowed = await second.GetAsync(path, token);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    private static HttpClient CreateClient(StartupWebFactory factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = BaseAddress, AllowAutoRedirect = false });

    private static HttpClient CreateClient(StartupWebFactory factory, Action<HttpContext> configureRequest)
        => new(factory.Server.CreateHandler(configureRequest)) { BaseAddress = BaseAddress };
}
