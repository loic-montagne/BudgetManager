using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using BudgetManager.Application.Abstractions.Email;
using BudgetManager.Application.Common;
using BudgetManager.Application.Email.Templates;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using BudgetManager.Web.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SkiaSharp;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Web;

[Collection(SqlServerCollection.Name)]
public sealed class IdentityWorkflowTests(SqlServerFixture fixture) : InfrastructureTestBase(fixture)
{
    [Fact]
    public async Task ForgetBrowser_RevokesRememberedClientWithoutDisablingTwoFactor()
    {
        const string path = "/Identity/Account/Manage/TwoFactorAuthentication";
        var user = TestData.User();
        var token = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);

        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.CreateAsync(user)).Succeeded);
        Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
        Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);

        // Issue the same protected cookie as a successful authenticator challenge.
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Scheme = "https";
        http.Request.Host = new Microsoft.AspNetCore.Http.HostString("localhost");
        signIn.Context = http;
        await signIn.RememberTwoFactorClientAsync(user);
        var cookie = Assert.Single(http.Response.Headers.SetCookie.ToArray())!.Split(';')[0];
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        var form = await client.GetStringAsync(path, token);
        Assert.Contains("Forget this browser", form);

        using var response = await PostFormAsync(client, path, form, []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var cookieName = cookie.Split('=')[0];
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value =>
            value.StartsWith(cookieName + "=;", StringComparison.Ordinal) && value.Contains("1970", StringComparison.Ordinal));
        client.DefaultRequestHeaders.Remove("Cookie");
        var refreshed = await client.GetStringAsync(path, token);
        Assert.DoesNotContain("Forget this browser", refreshed);
        Assert.Contains("/Identity/Account/Manage/Disable2fa", refreshed);
    }

    [Theory]
    [InlineData("", "Doe", "D")]
    [InlineData("Jane", "", "J")]
    public async Task Profile_WithIncompleteName_UsesOnlyAvailableInitialInPreviewAndMenu(
        string firstName, string lastName, string initial)
    {
        var user = TestData.User();
        user.FirstName = firstName;
        user.LastName = lastName;
        Context.Add(user);
        var token = TestContext.Current.CancellationToken;
        await Context.SaveChangesAsync(token);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);

        var html = await client.GetStringAsync("/Identity/Account/Manage", token);

        Assert.Contains($"<span aria-hidden=\"true\">{initial}</span>", html);
        Assert.Contains($"class=\"user-profile-avatar user-profile-initials\" aria-hidden=\"true\">{initial}</span>", html);
        Assert.Contains(user.Email!, html);
    }

    [Fact]
    public async Task Profile_ThemeChange_SynchronizesOnceAfterRedirect()
    {
        const string path = "/Identity/Account/Manage";
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        var token = TestContext.Current.CancellationToken;
        var form = await client.GetStringAsync(path, token);

        using var response = await PostFormAsync(client, path + "?handler=Save", form, new Dictionary<string, string>
        {
            ["Input.FirstName"] = user.FirstName,
            ["Input.LastName"] = user.LastName,
            ["Input.PreferredCulture"] = user.PreferredCulture,
            ["Input.PreferredTheme"] = SupportedThemes.Dark
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var redirected = await client.GetStringAsync(response.Headers.Location, token);
        Assert.Contains("data-profile-preferences-sync=\"true\"", redirected);
        Assert.Contains($"data-preferred-theme=\"{SupportedThemes.Dark}\"", redirected);
        Assert.DoesNotContain("data-profile-preferences-sync", await client.GetStringAsync(path, token));
        await using var verification = CreateContext();
        Assert.Equal(SupportedThemes.Dark, (await verification.Users.SingleAsync(x => x.Id == user.Id, token)).PreferredTheme);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TwoFactorSettings_RequireTrackingConsentWhenCookiePolicyIsActive(bool consentRequired)
    {
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        await using var application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IStartupFilter>(new TrackingPolicy(consentRequired))));
        using var client = CreateClient(application);
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);

        var html = await client.GetStringAsync("/Identity/Account/Manage/TwoFactorAuthentication",
            TestContext.Current.CancellationToken);

        Assert.Equal(consentRequired, html.Contains("Privacy and cookie policy have not been accepted.", StringComparison.Ordinal));
        Assert.Equal(!consentRequired, html.Contains("id=\"enable-authenticator\"", StringComparison.Ordinal));
    }

    private sealed class TrackingPolicy(bool consentRequired) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseCookiePolicy(new CookiePolicyOptions { CheckConsentNeeded = _ => consentRequired });
            next(app);
        };
    }

    [Fact]
    public async Task ForgotPassword_WhenLinkIsReused_OnlyFirstPasswordChangeSucceeds()
    {
        const string forgot = "/Identity/Account/ForgotPassword";
        const string reset = "/Identity/Account/ResetPassword";
        const string replacement = "Replacement-Test-123!";
        const string replay = "Second-Test-456!";
        var sender = Substitute.For<ITemplatedEmailSender>();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        await using var application = factory.WithWebHostBuilder(
            builder => builder.ConfigureServices(services => services.AddSingleton(sender)));
        using var client = CreateClient(application);
        var user = TestData.User();
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, "Original-Test-123!")).Succeeded);
        }
        var cancellationToken = TestContext.Current.CancellationToken;
        var form = await client.GetStringAsync(forgot, cancellationToken);
        using var request = await PostFormAsync(client, forgot, form,
            new Dictionary<string, string> { ["Input.Email"] = user.Email! });
        Assert.Equal(HttpStatusCode.Redirect, request.StatusCode);
        var call = Assert.Single(sender.ReceivedCalls());
        var email = Assert.IsType<PasswordResetEmailModel>(call.GetArguments()[1]);
        var link = new Uri(email.ResetUrl);
        Assert.Equal(reset, link.AbsolutePath);

        async Task<HttpResponseMessage> ResetAsync(string password)
        {
            var resetForm = await client.GetStringAsync(link.PathAndQuery, cancellationToken);
            return await PostFormAsync(client, reset, resetForm, new Dictionary<string, string>
            {
                ["Input.Code"] = ReadInput(resetForm, "Input.Code"),
                ["Input.Email"] = user.Email!,
                ["Input.Password"] = password,
                ["Input.ConfirmPassword"] = password
            });
        }

        using var accepted = await ResetAsync(replacement);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.EndsWith("/ResetPasswordConfirmation", accepted.Headers.Location?.OriginalString);
        using var rejected = await ResetAsync(replay);
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        await using var verification = application.Services.CreateAsyncScope();
        var manager = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var persisted = await manager.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(persisted);
        Assert.True(await manager.CheckPasswordAsync(persisted, replacement));
        Assert.False(await manager.CheckPasswordAsync(persisted, replay));
    }

    [Fact]
    public async Task ManageEmail_WhenChangeRequested_KeepsOriginalAddressUntilConfirmation()
    {
        const string path = "/Identity/Account/Manage/Email";
        const string newAddress = "next+test@example.test";
        var user = TestData.User();
        var cancellationToken = TestContext.Current.CancellationToken;
        var sender = Substitute.For<ITemplatedEmailSender>();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        await using var application = factory.WithWebHostBuilder(
            builder => builder.ConfigureServices(services => services.AddSingleton(sender)));
        using var client = CreateClient(application);
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, "Original-Test-123!")).Succeeded);
        }
        var form = await client.GetStringAsync(path, cancellationToken);
        Assert.Equal(user.Email, ReadInput(form, "Input.NewEmail"));

        using var response = await PostFormAsync(client, path + "?handler=ChangeEmail", form,
            new Dictionary<string, string> { ["Input.NewEmail"] = newAddress });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var call = Assert.Single(sender.ReceivedCalls());
        var email = Assert.IsType<EmailChangeConfirmationEmailModel>(call.GetArguments()[1]);
        var link = new Uri(email.ConfirmationUrl);
        Assert.Equal("/Identity/Account/ConfirmEmailChange", link.AbsolutePath);
        Assert.Equal(newAddress, QueryHelpers.ParseQuery(link.Query)["email"].ToString());
        await using (var before = CreateContext())
        {
            Assert.Equal(user.Email, (await before.Users.SingleAsync(x => x.Id == user.Id, cancellationToken)).Email);
        }

        using var confirmation = await client.GetAsync(link.PathAndQuery, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        await using var after = CreateContext();
        var updated = await after.Users.SingleAsync(x => x.Id == user.Id, cancellationToken);
        Assert.Equal(newAddress, updated.Email);
        Assert.Equal(newAddress, updated.UserName);
    }

    [Fact]
    public async Task LoginWithTwoFactor_WhenCodeIsInvalid_DoesNotIssueAnApplicationSession()
    {
        const string password = "Budget-Test-124!";
        var user = TestData.User();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, ApplicationRoles.User)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
        }

        var cancellationToken = TestContext.Current.CancellationToken;
        using var login = await SubmitLoginAsync(client, user.Email!, password);
        var location = login.Headers.Location;
        Assert.NotNull(location);
        Assert.Contains("/LoginWith2fa", location.OriginalString);
        var form = await client.GetStringAsync(location, cancellationToken);
        using var rejected = await PostFormAsync(client, location.OriginalString, form,
            new Dictionary<string, string> { ["Input.TwoFactorCode"] = "ABCDEF" });

        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var html = WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains("Le code d'authentification est invalide.", html);
        using var protectedPage = await client.GetAsync("/Home/Index", cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, protectedPage.StatusCode);
        Assert.Contains("/Identity/Account/Login", protectedPage.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmEmail_WhenTokenBelongsToAnotherUser_DoesNotConfirmTarget(bool matchingUser)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        var target = TestData.User("target");
        var other = TestData.User("other");
        target.EmailConfirmed = other.EmailConfirmed = false;
        string code;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(target)).Succeeded);
            Assert.True((await users.CreateAsync(other)).Succeeded);
            code = await users.GenerateEmailConfirmationTokenAsync(matchingUser ? target : other);
        }
        var link = QueryHelpers.AddQueryString("/Identity/Account/ConfirmEmail", new Dictionary<string, string?>
        {
            ["userId"] = target.Id.ToString(),
            ["code"] = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code))
        });

        var html = WebUtility.HtmlDecode(await client.GetStringAsync(link, cancellationToken));

        Assert.Contains(matchingUser ? "Merci d'avoir confirmé votre adresse mail."
            : "Erreur lors de la confirmation de votre adresse mail.", html);
        await using var verification = CreateContext();
        var persisted = await verification.Users.SingleAsync(x => x.Id == target.Id, cancellationToken);
        Assert.Equal(matchingUser, persisted.EmailConfirmed);
        Assert.False(await verification.Users.AnyAsync(x => x.Id == other.Id && x.EmailConfirmed, cancellationToken));
    }

    [Fact]
    public async Task SaveProfile_WhenPhoneIsInvalid_ShowsErrorBesideInputWithoutSavingOtherChanges()
    {
        const string path = "/Identity/Account/Manage";
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        var token = TestContext.Current.CancellationToken;
        var form = await client.GetStringAsync(path, token);

        using var response = await PostFormAsync(client, path + "?handler=Save", form, new Dictionary<string, string>
        {
            ["Input.FirstName"] = "Updated",
            ["Input.LastName"] = user.LastName,
            ["Input.PhoneNumber"] = "+0",
            ["Input.PreferredCulture"] = SupportedCultures.French,
            ["Input.PreferredTheme"] = SupportedThemes.System
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(token));
        Assert.Matches("data-valmsg-for=\"Input.PhoneNumber\"[^>]*>Le numéro de téléphone est invalide\\.<", html);
        Assert.Equal("Updated", ReadInput(html, "Input.FirstName"));
        await using var verification = CreateContext();
        var persisted = await verification.Users.SingleAsync(x => x.Id == user.Id, token);
        Assert.Equal(user.FirstName, persisted.FirstName);
        Assert.Null(persisted.PhoneNumber);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangePassword_RequiresCorrectCurrentPasswordAndPreservesSession(bool correctPassword)
    {
        const string path = "/Identity/Account/Manage/ChangePassword";
        const string original = "Original-Test-123!";
        const string replacement = "Replacement-Test-456!";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        var user = TestData.User();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, original)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, ApplicationRoles.User)).Succeeded);
        }
        using var login = await SubmitLoginAsync(client, user.Email!, original);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var form = await client.GetStringAsync(path, cancellationToken);

        using var response = await PostFormAsync(client, path, form, new Dictionary<string, string>
        {
            ["Input.OldPassword"] = correctPassword ? original : "Wrong-Test-999!",
            ["Input.NewPassword"] = replacement,
            ["Input.ConfirmPassword"] = replacement
        });

        Assert.Equal(correctPassword ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
        using var profile = await client.GetAsync("/Identity/Account/Manage", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        await using var verification = factory.Services.CreateAsyncScope();
        var manager = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var persisted = await manager.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(persisted);
        Assert.Equal(correctPassword, await manager.CheckPasswordAsync(persisted, replacement));
        Assert.Equal(!correctPassword, await manager.CheckPasswordAsync(persisted, original));
    }

    [Theory]
    [InlineData("Disable2fa", false)]
    [InlineData("ResetAuthenticator", true)]
    public async Task ManageTwoFactor_WhenDisablingOrResetting_OnlyResetReplacesTheKey(string action, bool reset)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = TestData.User();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        string? previousKey;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
            previousKey = await users.GetAuthenticatorKeyAsync(user);
            Assert.NotNull(previousKey);
        }
        var path = $"/Identity/Account/Manage/{action}";
        var form = await client.GetStringAsync(path, cancellationToken);

        using var response = await PostFormAsync(client, path, form, []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location;
        Assert.NotNull(location);
        Assert.EndsWith(reset ? "/EnableAuthenticator" : "/TwoFactorAuthentication", location.OriginalString);
        var nextPage = await client.GetStringAsync(location, cancellationToken);
        Assert.Contains(reset ? "id=\"qrCodeData\"" : "id=\"enable-authenticator\"", nextPage);
        await using var verification = factory.Services.CreateAsyncScope();
        var manager = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var persisted = await manager.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(persisted);
        Assert.False(await manager.GetTwoFactorEnabledAsync(persisted));
        var key = await manager.GetAuthenticatorKeyAsync(persisted);
        Assert.NotNull(key);
        Assert.Equal(reset, key != previousKey);
    }

    [Theory]
    [InlineData("unknown", false)]
    [InlineData("confirmed", false)]
    [InlineData("pending", true)]
    public async Task ResendConfirmation_OnlySendsToPendingAccountsAndReturnsSamePublicMessage(string state, bool shouldSend)
    {
        const string path = "/Identity/Account/ResendEmailConfirmation";
        var cancellationToken = TestContext.Current.CancellationToken;
        var sender = Substitute.For<ITemplatedEmailSender>();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        await using var application = factory.WithWebHostBuilder(
            builder => builder.ConfigureServices(services => services.AddSingleton(sender)));
        using var client = CreateClient(application);
        var user = TestData.User();
        if (state != "unknown")
        {
            user.EmailConfirmed = state == "confirmed";
            await using var scope = application.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, "Temporary-Test-123!")).Succeeded);
        }
        var form = await client.GetStringAsync(path, cancellationToken);

        using var response = await PostFormAsync(client, path, form,
            new Dictionary<string, string> { ["Input.Email"] = user.Email! });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains("Un mail d'activation de compte a été envoyé.", html);
        if (!shouldSend)
        {
            Assert.Empty(sender.ReceivedCalls());
            return;
        }

        var call = Assert.Single(sender.ReceivedCalls());
        var model = Assert.IsType<AccountActivationEmailModel>(call.GetArguments()[1]);
        var activationUri = new Uri(model.ActivationUrl);
        Assert.Equal(Uri.UriSchemeHttps, activationUri.Scheme);
        Assert.EndsWith("/Identity/Account/ActivateAccount", activationUri.AbsolutePath);
        Assert.True(QueryHelpers.ParseQuery(activationUri.Query).ContainsKey("activationCode"));
        await using var verification = CreateContext();
        var persisted = await verification.Users.SingleAsync(x => x.Id == user.Id, cancellationToken);
        Assert.NotNull(persisted.ActivationEmailSentOn);
        Assert.True(persisted.ActivationEmailExpiresOn > persisted.ActivationEmailSentOn);
    }

    [Fact]
    public async Task GenerateRecoveryCodes_ReplacesOldCodesAndDisplaysNewCodesOnlyOnce()
    {
        const string pagePath = "/Identity/Account/Manage/GenerateRecoveryCodes";
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        string oldCode;
        await using (var setupScope = factory.Services.CreateAsyncScope())
        {
            var users = setupScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var storedUser = await users.FindByIdAsync(user.Id.ToString());
            Assert.NotNull(storedUser);
            Assert.True((await users.ResetAuthenticatorKeyAsync(storedUser)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(storedUser, true)).Succeeded);
            oldCode = Assert.Single((await users.GenerateNewTwoFactorRecoveryCodesAsync(storedUser, 1))!);
        }

        var form = await client.GetStringAsync(pagePath, cancellationToken);
        using var generated = await PostFormAsync(client, pagePath, form, []);
        Assert.Equal(HttpStatusCode.Redirect, generated.StatusCode);
        var codesPage = generated.Headers.Location;
        Assert.NotNull(codesPage);
        Assert.Contains("/ShowRecoveryCodes", codesPage.OriginalString);

        var html = await client.GetStringAsync(codesPage, cancellationToken);
        var codes = Regex.Matches(html, "<code class=\"recovery-code\" role=\"listitem\">([^<]+)</code>")
            .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))
            .ToArray();
        Assert.Equal(10, codes.Length);
        Assert.Equal(10, codes.Distinct(StringComparer.Ordinal).Count());

        using var refreshed = await client.GetAsync(codesPage, cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, refreshed.StatusCode);
        Assert.Contains("/TwoFactorAuthentication", refreshed.Headers.Location?.OriginalString);

        await using var verification = factory.Services.CreateAsyncScope();
        var persistedUsers = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var persisted = await persistedUsers.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(persisted);
        Assert.False((await persistedUsers.RedeemTwoFactorRecoveryCodeAsync(persisted, oldCode)).Succeeded);
        Assert.True((await persistedUsers.RedeemTwoFactorRecoveryCodeAsync(persisted, codes[0])).Succeeded);
        Assert.Equal(9, await persistedUsers.CountRecoveryCodesAsync(persisted));
    }

    [Fact]
    public async Task ConfirmEmailChange_WhenAddressDiffersFromTokenPurpose_PreservesEmailUntilValidLinkIsUsed()
    {
        const string path = "/Identity/Account/ConfirmEmailChange";
        const string requestedEmail = "updated@example.test";
        const string otherEmail = "different@example.test";
        var cancellationToken = TestContext.Current.CancellationToken;
        var user = TestData.User();
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        string token;
        await using (var setupScope = factory.Services.CreateAsyncScope())
        {
            var users = setupScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, "Budget-Test-124!")).Succeeded);
            token = await users.GenerateChangeEmailTokenAsync(user, requestedEmail);
        }
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = QueryHelpers.AddQueryString(path, "userId", user.Id.ToString());

        var rejected = await client.GetStringAsync(
            QueryHelpers.AddQueryString(link, new Dictionary<string, string?> { ["email"] = otherEmail, ["code"] = encoded }),
            cancellationToken);
        Assert.Contains("Une erreur est survenue lors de la confirmation de votre nouvelle adresse mail.",
            WebUtility.HtmlDecode(rejected));
        await using (var verification = CreateContext())
        {
            var unchanged = await verification.Users.SingleAsync(x => x.Id == user.Id, cancellationToken);
            Assert.Equal(user.Email, unchanged.Email);
            Assert.Equal(user.UserName, unchanged.UserName);
        }

        var accepted = await client.GetStringAsync(
            QueryHelpers.AddQueryString(link, new Dictionary<string, string?> { ["email"] = requestedEmail, ["code"] = encoded }),
            cancellationToken);
        Assert.Contains("Votre nouvelle adresse mail a bien été confirmée.", WebUtility.HtmlDecode(accepted));
        await using var updatedContext = CreateContext();
        var updated = await updatedContext.Users.SingleAsync(x => x.Id == user.Id, cancellationToken);
        Assert.Equal(requestedEmail, updated.Email, ignoreCase: true);
        Assert.Equal(requestedEmail, updated.UserName, ignoreCase: true);
    }

    [Theory]
    [InlineData(false, 0, null)]
    [InlineData(true, 0, "You have no recovery codes left.")]
    [InlineData(true, 1, "You have 1 recovery code left.")]
    [InlineData(true, 3, "You have 3 recovery codes left.")]
    [InlineData(true, 4, null)]
    public async Task ManageTwoFactor_WhenRecoveryCodesVary_ShowsRelevantWarningAndActions(
        bool enabled, int codes, string? warning)
    {
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.English);
        if (enabled)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var trackedUser = await users.FindByIdAsync(user.Id.ToString());
            Assert.NotNull(trackedUser);
            Assert.True((await users.ResetAuthenticatorKeyAsync(trackedUser)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(trackedUser, true)).Succeeded);
            if (codes > 0)
                Assert.Equal(codes, (await users.GenerateNewTwoFactorRecoveryCodesAsync(trackedUser, codes))!.Count());
        }

        var html = await client.GetStringAsync(
            "/Identity/Account/Manage/TwoFactorAuthentication", TestContext.Current.CancellationToken);

        if (warning is not null)
            Assert.Contains(warning, html);
        else
            Assert.DoesNotContain("recovery codes left.", html);

        Assert.Equal(enabled, html.Contains("href=\"/Identity/Account/Manage/Disable2fa\"", StringComparison.Ordinal));
        Assert.Equal(enabled, html.Contains("id=\"reset-authenticator\"", StringComparison.Ordinal));
        Assert.Contains(enabled ? "Set up authenticator app" : "Add authenticator app", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(true, true)]
    public async Task ActivateAccount_WhenPendingUserSubmitsLink_RequiresValidTokenAndPassword(bool validToken, bool weakPassword = false)
    {
        const string temporaryPassword = "Temp-Pass-124!";
        var newPassword = weakPassword ? "aaaaaaaaaaaa" : "New-Pass-567!";
        const string activationPath = "/Identity/Account/ActivateAccount";
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var client = CreateClient(factory);
        var user = TestData.User("pending");
        user.EmailConfirmed = false;
        var cancellationToken = TestContext.Current.CancellationToken;
        string token;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, temporaryPassword)).Succeeded);
            token = validToken ? await users.GenerateEmailConfirmationTokenAsync(user) : "invalid-token";
        }

        var link = QueryHelpers.AddQueryString(activationPath, "activationCode",
            WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)));
        var form = await client.GetStringAsync(link, cancellationToken);
        using var response = await PostFormAsync(client, activationPath, form, new Dictionary<string, string>
        {
            ["Input.Email"] = user.Email!,
            ["Input.ActivationCode"] = ReadInput(form, "Input.ActivationCode"),
            ["Input.Password"] = newPassword,
            ["Input.ConfirmPassword"] = newPassword
        });

        if (weakPassword)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            Assert.Matches("data-valmsg-for=\"Input.Password\"[^>]*>[^<]+<", html);
        }
        else if (validToken)
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/ActivateAccountConfirmation", response.Headers.Location?.OriginalString);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("One or more errors occurred while saving user.",
                await response.Content.ReadAsStringAsync(cancellationToken));
        }

        await using var verification = factory.Services.CreateAsyncScope();
        var persistedUsers = verification.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var persisted = await persistedUsers.FindByIdAsync(user.Id.ToString());
        Assert.NotNull(persisted);
        var activated = validToken && !weakPassword;
        Assert.Equal(activated, persisted.EmailConfirmed);
        Assert.True(await persistedUsers.CheckPasswordAsync(persisted, activated ? newPassword : temporaryPassword));
    }

    [Fact]
    public async Task LoginWithRecoveryCode_WhenCodeWasConsumed_RejectsReuseInNewSession()
    {
        const string password = "Budget-Test-124!";
        const string recoveryPath = "/Identity/Account/LoginWithRecoveryCode";
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString);
        using var firstSession = CreateClient(factory);
        var user = TestData.User();
        string recoveryCode;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, ApplicationRoles.User)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
            recoveryCode = Assert.Single((await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 1))!);
        }
        var cancellationToken = TestContext.Current.CancellationToken;

        using var firstLogin = await SubmitLoginAsync(firstSession, user.Email!, password);
        Assert.Contains("/LoginWith2fa", firstLogin.Headers.Location?.OriginalString);
        var firstForm = await firstSession.GetStringAsync(recoveryPath, cancellationToken);
        using var firstResponse = await PostFormAsync(firstSession, recoveryPath, firstForm,
            new Dictionary<string, string> { ["Input.RecoveryCode"] = recoveryCode });
        Assert.Equal(HttpStatusCode.Redirect, firstResponse.StatusCode);
        using var authenticatedPage = await firstSession.GetAsync("/Home/Index", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, authenticatedPage.StatusCode);

        using var secondSession = CreateClient(factory);
        using var secondLogin = await SubmitLoginAsync(secondSession, user.Email!, password);
        Assert.Contains("/LoginWith2fa", secondLogin.Headers.Location?.OriginalString);
        var secondForm = await secondSession.GetStringAsync(recoveryPath, cancellationToken);
        using var secondResponse = await PostFormAsync(secondSession, recoveryPath, secondForm,
            new Dictionary<string, string> { ["Input.RecoveryCode"] = recoveryCode });

        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Contains("Le code de récupération saisi est invalide.",
            WebUtility.HtmlDecode(await secondResponse.Content.ReadAsStringAsync(cancellationToken)));
        using var protectedPage = await secondSession.GetAsync("/Home/Index", cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, protectedPage.StatusCode);
    }

    [Fact]
    public async Task UpdatePicture_WhenInvalidFileFollowsValidUpload_PreservesStoredPicture()
    {
        const string profilePath = "/Identity/Account/Manage";
        var user = await TestData.AddUserAsync(Context);
        await using var factory = new BudgetManagerWebFactory(DatabaseConnectionString, user.Id);
        using var client = CreateClient(factory);
        var cancellationToken = TestContext.Current.CancellationToken;
        using var bitmap = new SKBitmap(512, 512);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var form = await client.GetStringAsync(profilePath, cancellationToken);

        using var accepted = await UploadPictureAsync(client, profilePath, form, png.ToArray());
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        byte[] storedPicture;
        await using (var verification = CreateContext())
        {
            var persisted = await verification.Set<ApplicationUserProfilePicture>()
                .SingleAsync(x => x.UserId == user.Id, cancellationToken);
            Assert.Equal("image/webp", persisted.ContentType);
            Assert.NotEmpty(persisted.Content);
            storedPicture = persisted.Content;
        }

        var updatedForm = await client.GetStringAsync(profilePath, cancellationToken);
        Assert.Contains("data:image/webp;base64,", updatedForm);
        using var rejected = await UploadPictureAsync(client, profilePath, updatedForm, [1, 2, 3]);

        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var rejectedForm = await rejected.Content.ReadAsStringAsync(cancellationToken);
        Assert.Contains("La photo de profil est invalide.", rejectedForm);
        Assert.Contains("data:image/webp;base64,", rejectedForm);
        await using var verifyRejected = CreateContext();
        var remaining = await verifyRejected.Set<ApplicationUserProfilePicture>()
            .SingleAsync(x => x.UserId == user.Id, cancellationToken);
        Assert.Equal(storedPicture, remaining.Content);
    }

    private static HttpClient CreateClient(WebApplicationFactory<BudgetController> factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(SupportedCultures.French);
        return client;
    }

    private static async Task<HttpResponseMessage> SubmitLoginAsync(HttpClient client, string email, string password)
    {
        const string loginPath = "/Identity/Account/Login";
        var form = await client.GetStringAsync(loginPath, TestContext.Current.CancellationToken);
        return await PostFormAsync(client, loginPath, form, new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password
        });
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string path, string form, Dictionary<string, string> fields)
    {
        fields.Add("__RequestVerificationToken", ReadInput(form, "__RequestVerificationToken"));
        using var content = new FormUrlEncodedContent(fields);
        return await client.PostAsync(path, content, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> UploadPictureAsync(HttpClient client, string path, string form, byte[] bytes)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(ReadInput(form, "__RequestVerificationToken")), "__RequestVerificationToken");
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "ProfilePicture", "picture.png");
        return await client.PostAsync($"{path}?handler=UpdatePicture", content, TestContext.Current.CancellationToken);
    }

    private static string ReadInput(string html, string name)
    {
        var input = Regex.Match(html, $"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]+)\"");
        Assert.True(input.Success, $"The page should render a value for {name}.");
        return WebUtility.HtmlDecode(input.Groups[1].Value);
    }
}
