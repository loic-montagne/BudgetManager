using BudgetManager.Infrastructure;
using BudgetManager.Application.Abstractions.Api;
using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Identity;
using BudgetManager.Application.Abstractions.Localization;
using BudgetManager.Application.Abstractions.Email;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Common;
using BudgetManager.Infrastructure.Api;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Localization;
using BudgetManager.Infrastructure.Email;
using BudgetManager.Infrastructure.Email.Smtp;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Interceptors;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Persistence.Seed;
using BudgetManager.Infrastructure.Tests.Fixtures;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using BudgetManager.Infrastructure.Configuration;

namespace BudgetManager.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddInfrastructure_WhenServicesIsNull_Throws()
    {
        // Arrange

        IServiceCollection services =
            null!;

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false"
                });

        // Act

        var action = () => services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        // Assert

        Assert.Equal("services", Assert.Throws<ArgumentNullException>(action).ParamName);
    }

    [Fact]
    public void AddInfrastructure_WhenConfigurationIsNull_Throws()
    {
        // Arrange

        var services =
            new ServiceCollection();

        // Act

        var action = () => services.AddInfrastructure(
            null!,
            isDevelopment: true);

        // Assert

        Assert.Throws<ArgumentNullException>(
            action);
    }


    [Fact]
    public void AddInfrastructure_WhenConnectionStringIsMissing_Throws()
    {
        // Arrange

        var services =
            new ServiceCollection();

        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    [])
                .Build();

        // Act

        var action = () =>
            services.AddInfrastructure(
                configuration,
                isDevelopment: true);

        // Assert

        Assert.Contains("DefaultConnection", Assert.Throws<InvalidOperationException>(action).Message);
    }

    [Fact]
    public void AddInfrastructure_WhenConfigurationIsValid_RegistersRepositoriesQueriesAndSeeders()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false"
                });

        // Act

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        using var scope =
            provider.CreateScope();

        // Assert

        Assert.IsType<AccountRepository>(
            scope.ServiceProvider.GetRequiredService<IAccountRepository>());

        Assert.IsType<BankRepository>(
            scope.ServiceProvider.GetRequiredService<IBankRepository>());

        Assert.IsType<BudgetRepository>(
            scope.ServiceProvider.GetRequiredService<IBudgetRepository>());

        Assert.IsType<BudgetCategoryRepository>(
            scope.ServiceProvider.GetRequiredService<IBudgetCategoryRepository>());

        Assert.IsType<DashboardPreferencesRepository>(
            scope.ServiceProvider.GetRequiredService<IDashboardPreferencesRepository>());

        Assert.IsType<TransactionRepository>(
            scope.ServiceProvider.GetRequiredService<ITransactionRepository>());

        Assert.IsType<BudgetManager.Infrastructure.Identity.UserManager>(
            scope.ServiceProvider.GetRequiredService<IUserManager>());

        Assert.IsType<BudgetManager.Infrastructure.Identity.PasswordValidator>(
            scope.ServiceProvider.GetRequiredService<IPasswordValidator>());

        Assert.IsType<BudgetManager.Infrastructure.Identity.ProfilePictureProcessor>(
            scope.ServiceProvider.GetRequiredService<IProfilePictureProcessor>());

        Assert.IsType<PasswordGenerator>(
            scope.ServiceProvider.GetRequiredService<IPasswordGenerator>());

        Assert.IsType<ActivationUrlGenerator>(
            scope.ServiceProvider.GetRequiredService<IActivationUrlGenerator>());

        Assert.IsType<DateTimeLocalizer>(
            scope.ServiceProvider.GetRequiredService<IDateTimeLocalizer>());

        Assert.IsType<EmailTemplateRenderer>(
            scope.ServiceProvider.GetRequiredService<IEmailTemplateRenderer>());

        Assert.IsType<SmtpEmailSender>(
            scope.ServiceProvider.GetRequiredService<IEmailSender>());

        Assert.IsType<TemplatedEmailSender>(
            scope.ServiceProvider.GetRequiredService<ITemplatedEmailSender>());

        Assert.IsType<AccountQueries>(
            scope.ServiceProvider.GetRequiredService<IAccountQueries>());

        Assert.IsType<BudgetQueries>(
            scope.ServiceProvider.GetRequiredService<IBudgetQueries>());

        Assert.IsType<BankQueries>(scope.ServiceProvider.GetRequiredService<IBankQueries>());
        Assert.IsType<BudgetAccessQueries>(scope.ServiceProvider.GetRequiredService<IBudgetAccessQueries>());
        Assert.IsType<BudgetCategoryQueries>(scope.ServiceProvider.GetRequiredService<IBudgetCategoryQueries>());
        Assert.IsType<TransactionQueries>(scope.ServiceProvider.GetRequiredService<ITransactionQueries>());
        Assert.IsType<UserQueries>(scope.ServiceProvider.GetRequiredService<IUserQueries>());
        Assert.IsType<AuditableInterceptor>(scope.ServiceProvider.GetRequiredService<IInterceptor>());
        Assert.IsType<DatabaseInitializer>(scope.ServiceProvider.GetRequiredService<DatabaseInitializer>());

        Assert.Equal(
            2,
            scope.ServiceProvider.GetServices<IDataSeeder>().Count());
    }

    [Fact]
    public void AddInfrastructure_WhenEnabledSeedUserHasInvalidRole_OptionsValidationFails()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "true",
                    ["Seed:Users:Users:Admin:Enabled"] = "true",
                    ["Seed:Users:Users:Admin:Role"] = "Unknown",
                    ["Seed:Users:Users:Admin:Email"] = "admin@example.test",
                    ["Seed:Users:Users:Admin:Password"] = "ValidPassword!123",
                    ["Seed:Users:Users:Admin:LastName"] = "Admin",
                    ["Seed:Users:Users:Admin:FirstName"] = "Bootstrap"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        // Act

        var action = () =>
            provider.GetRequiredService<IOptions<UsersSeedOptions>>().Value;

        // Assert

        var error = Assert.Throws<OptionsValidationException>(action);
        Assert.Contains(error.Failures, failure => failure.Contains("enabled seed users", StringComparison.Ordinal));
    }

    [Fact]
    public void AddInfrastructure_WhenUserSeedingEnabledWithoutEnabledUser_OptionsValidationFails()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "true",
                    ["Seed:Users:Users:Disabled:Enabled"] = "false"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        // Act

        var action = () =>
            provider.GetRequiredService<IOptions<UsersSeedOptions>>().Value;

        // Assert

        var error = Assert.Throws<OptionsValidationException>(action);
        Assert.Contains(error.Failures, failure => failure.Contains("At least one seed user", StringComparison.Ordinal));
    }

    [Fact]
    public void AddInfrastructure_WhenOnlyTheEnabledSeedUserIsComplete_AcceptsSeedOptions()
    {
        var values = CreateSeedUserConfiguration("Admin");
        values["Seed:Users:Users:Disabled:Enabled"] = "false";

        var services = CreateServices();
        services.AddInfrastructure(CreateConfiguration(values), isDevelopment: true);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<UsersSeedOptions>>().Value;

        Assert.True(options.Users["Admin"].Enabled);
        Assert.False(options.Users["Disabled"].Enabled);
    }

    [Theory]
    [InlineData("Role", " ")]
    [InlineData("Email", null)]
    [InlineData("Email", " ")]
    [InlineData("Password", null)]
    [InlineData("Password", " ")]
    [InlineData("LastName", null)]
    [InlineData("LastName", " ")]
    [InlineData("FirstName", null)]
    [InlineData("FirstName", " ")]
    public void AddInfrastructure_WhenAnyEnabledSeedUserIsIncomplete_RejectsSeedOptions(
        string field, string? value)
    {
        var values = CreateSeedUserConfiguration("Admin");
        foreach (var setting in CreateSeedUserConfiguration("Other"))
            values[setting.Key] = setting.Value;
        values[$"Seed:Users:Users:Other:{field}"] = value;

        var services = CreateServices();
        services.AddInfrastructure(CreateConfiguration(values), isDevelopment: true);
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<UsersSeedOptions>>().Value);
    }

    [Theory]
    [InlineData(null, "absolute URI")]
    [InlineData("/budget", "absolute URI")]
    [InlineData("http://budget.example.test/", "must use HTTPS")]
    public void AddInfrastructure_WhenProductionPublicUrlIsInvalid_RejectsApplicationOptions(string? url, string reason)
    {
        var services = CreateServices();
        var configuration = CreateConfiguration(new Dictionary<string, string?> { ["Application:PublicUrl"] = url });
        services.AddSingleton(configuration);
        services.AddInfrastructure(configuration, isDevelopment: false);
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<ApplicationOptions>>().Value);
        Assert.Contains(error.Failures, failure => failure.Contains(reason, StringComparison.Ordinal));
    }

    [Fact]
    public void AddInfrastructure_WhenProductionPublicUrlUsesHttps_ConfiguresPublicUrlBuilder()
    {
        const string url = "https://budget.example.test/budget";
        var services = CreateServices();
        services.AddRouting();
        var configuration = CreateConfiguration(new Dictionary<string, string?> { ["Application:PublicUrl"] = url });
        services.AddSingleton(configuration);
        services.AddInfrastructure(configuration, isDevelopment: false);
        using var provider = services.BuildServiceProvider();

        Assert.Equal(new Uri(url), provider.GetRequiredService<IOptions<ApplicationOptions>>().Value.PublicUrl);
        Assert.IsType<ApplicationUrlBuilder>(provider.GetRequiredService<IApplicationUrlBuilder>());
    }

    [Theory]
    [InlineData(null, 120)]
    [InlineData("42", 42)]
    public void AddInfrastructure_UsesExpectedSqlCommandTimeout(string? timeout, int expected)
    {
        var values = new Dictionary<string, string?>();
        if (timeout is not null)
            values["Database:CommandTimeout"] = timeout;

        var services = CreateServices();
        services.AddInfrastructure(CreateConfiguration(values), isDevelopment: true);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(expected, context.Database.GetCommandTimeout());
    }

    private static Dictionary<string, string?> CreateSeedUserConfiguration(string code)
    {
        var prefix = $"Seed:Users:Users:{code}:";
        return new Dictionary<string, string?>
        {
            ["Seed:Users:Enabled"] = "true",
            [prefix + "Enabled"] = "true",
            [prefix + "Role"] = ApplicationRoles.Administrator,
            [prefix + "Email"] = $"{code}@example.test",
            [prefix + "Password"] = "ValidPassword!123",
            [prefix + "FirstName"] = "Seed",
            [prefix + "LastName"] = "User"
        };
    }

    [Fact]
    public void AddInfrastructure_WhenSmtpConfigurationIsValid_OptionsAreBound()
    {
        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    ["Smtp:UserName"] = "smtp-user",
                    ["Smtp:Password"] = "smtp-password"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        var options =
            provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        Assert.Equal(
            "smtp.example.test",
            options.Host);

        Assert.Equal(
            587,
            options.Port);

        Assert.Equal(
            SecureSocketOptions.StartTls,
            options.SecureOptions);

        Assert.Equal(
            10000,
            options.Timeout);

        Assert.Equal(
            "smtp-user",
            options.UserName);

        Assert.Equal(
            "smtp-password",
            options.Password);

        Assert.Equal(
            "noreply@example.test",
            options.FromAddress);

        Assert.Equal(
            "Budget Manager",
            options.FromName);
    }

    [Fact]
    public void AddInfrastructure_WhenSmtpAuthenticationIsNotConfigured_OptionsValidationSucceeds()
    {
        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    ["Smtp:UserName"] = string.Empty,
                    ["Smtp:Password"] = string.Empty
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        var exception =
            Record.Exception(
                () => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);

        Assert.Null(
            exception);
    }

    [Theory]
    [InlineData("Smtp:Host", "")]
    [InlineData("Smtp:Port", "0")]
    [InlineData("Smtp:SecureOptions", "999")]
    [InlineData("Smtp:Timeout", "0")]
    [InlineData("Smtp:FromAddress", "")]
    [InlineData("Smtp:FromName", "")]
    public void AddInfrastructure_WhenSmtpConfigurationValueIsInvalid_OptionsValidationFails(
        string key,
        string value)
    {
        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    [key] = value
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        var action = () =>
            provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        var error = Assert.Throws<OptionsValidationException>(action);
        Assert.Contains(error.Failures, failure => failure.Contains("Email configuration", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("smtp-user", "")]
    [InlineData("", "smtp-password")]
    public void AddInfrastructure_WhenOnlyOneSmtpCredentialIsConfigured_OptionsValidationFails(
        string userName,
        string password)
    {
        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    ["Smtp:UserName"] = userName,
                    ["Smtp:Password"] = password
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        var action = () =>
            provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        Assert.Throws<OptionsValidationException>(
            action);
    }

    private static ServiceCollection CreateServices()
    {
        var services =
            new ServiceCollection();

        services.AddLogging();

        services.AddSingleton<ICurrentUser>(
            new TestCurrentUser(
                Guid.NewGuid()));

        services.AddSingleton<TimeProvider>(
            TimeProvider.System);

        return services;
    }

    private static IConfiguration CreateConfiguration(
        IDictionary<string, string?> values)
    {
        var data =
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost;Database=BudgetManagerTests;Trusted_Connection=True;TrustServerCertificate=True",
                ["Smtp:Host"] = "smtp.example.test",
                ["Smtp:Port"] = "587",
                ["Smtp:SecureOptions"] = nameof(SecureSocketOptions.StartTls),
                ["Smtp:Timeout"] = "10000",
                ["Smtp:UserName"] = string.Empty,
                ["Smtp:Password"] = string.Empty,
                ["Smtp:FromAddress"] = "noreply@example.test",
                ["Smtp:FromName"] = "Budget Manager"
            };

        foreach (var value in values)
        {
            data[value.Key] = value.Value;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(
                data)
            .Build();
    }
    [Fact]
    public void AddInfrastructure_ConfiguresIdentityPolicies()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        // Act

        var options =
            provider.GetRequiredService<IOptions<IdentityOptions>>().Value;

        // Assert

        Assert.Equal(
            12,
            options.Password.RequiredLength);

        Assert.Equal(
            4,
            options.Password.RequiredUniqueChars);

        Assert.True(
            options.Password.RequireDigit);

        Assert.True(
            options.Password.RequireUppercase);

        Assert.True(
            options.Password.RequireLowercase);

        Assert.True(
            options.Password.RequireNonAlphanumeric);

        Assert.True(
            options.User.RequireUniqueEmail);

        Assert.True(
            options.SignIn.RequireConfirmedAccount);

        Assert.True(
            options.SignIn.RequireConfirmedEmail);

        Assert.Equal(
            5,
            options.Lockout.MaxFailedAccessAttempts);

        Assert.True(options.Lockout.AllowedForNewUsers);

        Assert.Equal(
            TimeSpan.FromMinutes(15),
            options.Lockout.DefaultLockoutTimeSpan);
    }


    [Fact]
    public void AddInfrastructure_ConfiguresDedicatedIdentityTokenProvidersAndLifetimes()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    ["IdentityTokens:AccountActivationLifetime"] = "2.00:00:00",
                    ["IdentityTokens:EmailChangeLifetime"] = "05:00:00",
                    ["IdentityTokens:PasswordResetLifetime"] = "00:45:00"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        // Act

        var identityOptions =
            provider.GetRequiredService<IOptions<IdentityOptions>>().Value;

        var activationOptions =
            provider.GetRequiredService<IOptions<AccountActivationTokenProviderOptions>>().Value;

        var emailChangeOptions =
            provider.GetRequiredService<IOptions<EmailChangeTokenProviderOptions>>().Value;

        var passwordResetOptions =
            provider.GetRequiredService<IOptions<PasswordResetTokenProviderOptions>>().Value;

        // Assert

        Assert.Equal(
            UserTokenProviders.AccountActivation,
            identityOptions.Tokens.EmailConfirmationTokenProvider);

        Assert.Equal(
            UserTokenProviders.EmailChange,
            identityOptions.Tokens.ChangeEmailTokenProvider);

        Assert.Equal(
            UserTokenProviders.PasswordReset,
            identityOptions.Tokens.PasswordResetTokenProvider);

        Assert.Equal(
            TimeSpan.FromDays(2),
            activationOptions.TokenLifespan);

        Assert.Equal(
            TimeSpan.FromHours(5),
            emailChangeOptions.TokenLifespan);

        Assert.Equal(
            TimeSpan.FromMinutes(45),
            passwordResetOptions.TokenLifespan);
    }

    [Theory]
    [InlineData("AccountActivationLifetime", "00:00:00")]
    [InlineData("AccountActivationLifetime", "-00:00:01")]
    [InlineData("EmailChangeLifetime", "00:00:00")]
    [InlineData("EmailChangeLifetime", "-00:00:01")]
    [InlineData("PasswordResetLifetime", "00:00:00")]
    [InlineData("PasswordResetLifetime", "-00:00:01")]
    public void AddInfrastructure_WhenIdentityTokenLifetimeIsNotPositive_OptionsValidationFails(
        string option, string lifetime)
    {
        // Arrange

        var services =
            CreateServices();

        var values = new Dictionary<string, string?>
        {
            ["Seed:Users:Enabled"] = "false",
            ["IdentityTokens:AccountActivationLifetime"] = "7.00:00:00",
            ["IdentityTokens:EmailChangeLifetime"] = "1.00:00:00",
            ["IdentityTokens:PasswordResetLifetime"] = "01:00:00"
        };
        values[$"IdentityTokens:{option}"] = lifetime;
        var configuration = CreateConfiguration(values);

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        // Act

        var action = () =>
            provider.GetRequiredService<IOptions<IdentityTokenOptions>>().Value;

        // Assert

        var error = Assert.Throws<OptionsValidationException>(action);
        Assert.Contains(error.Failures, failure => failure.Contains("Identity token lifetime", StringComparison.Ordinal));
    }

    [Fact]
    public void AddInfrastructure_WhenTimeZoneIsInvalid_OptionsValidationFails()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false",
                    ["Localization:TimeZone"] = "Invalid/TimeZone"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider();

        // Act

        var action = () =>
            provider.GetRequiredService<IOptions<LocalizationOptions>>().Value;

        // Assert

        var error = Assert.Throws<OptionsValidationException>(action);
        Assert.Contains(error.Failures, failure => failure.Contains("time zone", StringComparison.Ordinal));
    }

    [Fact]
    public void PasswordGenerator_WhenDistinctCharactersAreRequired_FillsTheRequestedLengthWithoutRepeats()
    {
        var services = CreateServices();
        services.AddInfrastructure(CreateConfiguration(new Dictionary<string, string?>
        {
            ["Seed:Users:Enabled"] = "false"
        }), isDevelopment: true);
        services.Configure<IdentityOptions>(options =>
        {
            options.Password.RequiredLength = 10;
            options.Password.RequiredUniqueChars = 12;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireDigit = false;
            options.Password.RequireNonAlphanumeric = false;
        });
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<IPasswordGenerator>();

        var password = generator.Generate(12);

        Assert.Equal(12, password.Length);
        Assert.Equal(12, password.Distinct().Count());
        Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(11));
    }

    [Fact]
    public void PasswordGenerator_GeneratesPasswordMatchingConfiguredIdentityPolicy()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        using var scope =
            provider.CreateScope();

        var passwordGenerator =
            scope.ServiceProvider.GetRequiredService<IPasswordGenerator>();

        // Act

        var password =
            passwordGenerator.Generate(20);

        // Assert

        Assert.Equal(
            20,
            password.Length);

        Assert.Contains(password, char.IsLower);

        Assert.Contains(password, char.IsUpper);

        Assert.Contains(password, char.IsDigit);

        Assert.Contains(password, character => !char.IsLetterOrDigit(character));

        Assert.True(
            password.Distinct().Count() >= 4);
    }

    [Fact]
    public void PasswordGenerator_WhenRequestedLengthIsBelowPolicy_ThrowsArgumentOutOfRangeException()
    {
        // Arrange

        var services =
            CreateServices();

        var configuration =
            CreateConfiguration(
                new Dictionary<string, string?>
                {
                    ["Seed:Users:Enabled"] = "false"
                });

        services.AddInfrastructure(
            configuration,
            isDevelopment: true);

        using var provider =
            services.BuildServiceProvider(
                validateScopes: true);

        using var scope =
            provider.CreateScope();

        var passwordGenerator =
            scope.ServiceProvider.GetRequiredService<IPasswordGenerator>();

        // Act

        var action = () =>
            passwordGenerator.Generate(11);

        // Assert

        Assert.Throws<ArgumentOutOfRangeException>(
            action);
    }


}
