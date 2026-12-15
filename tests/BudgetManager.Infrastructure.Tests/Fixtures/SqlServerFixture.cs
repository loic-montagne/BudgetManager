using Testcontainers.MsSql;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Fixtures;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private MsSqlContainer? _container;

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var configuredConnectionString =
            Environment.GetEnvironmentVariable(
                "BUDGETMANAGER_SQLSERVER_CONNECTION");

        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            ConnectionString = configuredConnectionString;
            return;
        }

        _container =
            new MsSqlBuilder(
                "mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04")
                .Build();

        await _container.StartAsync(
            TestContext.Current.CancellationToken);

        ConnectionString = _container.GetConnectionString();
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition("SQL Server")]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
