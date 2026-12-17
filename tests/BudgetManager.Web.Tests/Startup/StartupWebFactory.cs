using System.Collections.Concurrent;
using System.Data.Common;
using System.Xml.Linq;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Seed;
using BudgetManager.Web.Controllers;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace BudgetManager.Web.Tests.Startup;

internal sealed class StartupWebFactory(string environment = nameof(Environments.Production)) : WebApplicationFactory<BudgetController>
{
    internal IDataSeeder Seeder { get; } = Substitute.For<IDataSeeder>();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=BudgetManagerStartup;Integrated Security=true",
                ["AllowedHosts"] = "budgetmanager.example.test",
                ["Logging:LogLevel:Default"] = "Warning",
                ["Seed:Users:Enabled"] = "false",
                ["Smtp:Host"] = "localhost",
                ["Smtp:Port"] = "25",
                ["Smtp:FromAddress"] = "startup@example.test",
                ["Smtp:FromName"] = "Budget Manager Startup Tests"
            }));

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSolutionRelativeContentRoot("src/BudgetManager.Web");
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<ApplicationDbContext>(options => options
                .ReplaceService<IMigrator, NoDatabaseMigrator>()
                .AddInterceptors(new RejectDatabaseConnection()), ServiceLifetime.Scoped);
            services.RemoveAll<IDataSeeder>();
            services.AddScoped(_ => Seeder);
            services.Configure<KeyManagementOptions>(options => options.XmlRepository = new InMemoryKeyRepository());
            services.Configure<HttpsRedirectionOptions>(options => options.HttpsPort = 443);

            var applicationParts = services.LastOrDefault(service => service.ServiceType == typeof(ApplicationPartManager));
            if (applicationParts?.ImplementationInstance is ApplicationPartManager manager)
                manager.ApplicationParts.Add(new AssemblyPart(typeof(StartupProbeController).Assembly));
        });
    }

    private sealed class NoDatabaseMigrator : IMigrator
    {
        public Task MigrateAsync(string? targetMigration = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Migrate(string? targetMigration = null) => throw new NotSupportedException();
        public bool HasPendingModelChanges() => throw new NotSupportedException();

        public string GenerateScript(string? fromMigration = null, string? toMigration = null,
            MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default) => throw new NotSupportedException();
    }

    private sealed class RejectDatabaseConnection : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            => throw new InvalidOperationException("Web startup tests must run without a database connection.");

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Web startup tests must run without a database connection.");
    }

    private sealed class InMemoryKeyRepository : IXmlRepository
    {
        private readonly ConcurrentQueue<XElement> _keys = new();

        public IReadOnlyCollection<XElement> GetAllElements() => _keys.Select(key => new XElement(key)).ToArray();

        public void StoreElement(XElement element, string friendlyName) => _keys.Enqueue(new XElement(element));
    }
}
