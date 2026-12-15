using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Seed;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Seed;

public sealed class DatabaseInitializationOrderTests
{
    [Fact]
    public async Task InitializeAsync_MigratesBeforeRunningSeedersInOrder()
    {
        var operations = new List<string>();
        var token = TestContext.Current.CancellationToken;
        await using var context = CreateContext();
        var migrator = (RecordingMigrator)context.GetService<IMigrator>();
        migrator.RunMigration = migrationToken =>
        {
            Assert.Equal(token, migrationToken);
            operations.Add("migrate");
            return Task.CompletedTask;
        };
        var users = CreateSeeder(20, token, () => operations.Add("users"));
        var roles = CreateSeeder(10, token, () => operations.Add("roles"));
        var logger = new RecordingLogger<DatabaseInitializer>();
        var initializer = new DatabaseInitializer(context, [users, roles], logger);

        await initializer.InitializeAsync(token);

        Assert.Equal(["migrate", "roles", "users"], operations);
        Assert.All(logger.Entries, entry => Assert.Equal(LogLevel.Information, entry.Level));
        Assert.Collection(logger.Entries,
            started => Assert.Contains("Database initialization started", started.Message),
            migrating => Assert.Contains("Applying migrations", migrating.Message),
            migrated => Assert.Contains("Database migrations application completed", migrated.Message),
            rolesStarted => Assert.Contains("Running seeder", rolesStarted.Message),
            usersStarted => Assert.Contains("Running seeder", usersStarted.Message),
            seeded => Assert.Contains("Database seed completed", seeded.Message),
            completed => Assert.Contains("Database initialization completed", completed.Message));
    }

    [Fact]
    public async Task InitializeAsync_WhenMigrationFails_LeavesAllSeedersUnstarted()
    {
        await using var context = CreateContext();
        var migrator = (RecordingMigrator)context.GetService<IMigrator>();
        var cause = new InvalidOperationException("The migration could not be applied.");
        migrator.RunMigration = _ => Task.FromException(cause);
        var seeder = Substitute.For<IDataSeeder>();
        var initializer = new DatabaseInitializer(context, [seeder], NullLogger<DatabaseInitializer>.Instance);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.InitializeAsync(TestContext.Current.CancellationToken));

        Assert.Same(cause, error);
        await seeder.DidNotReceive().SeedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InitializeAsync_WhenASeederFails_SkipsLaterSeeders()
    {
        await using var context = CreateContext();
        var migrator = (RecordingMigrator)context.GetService<IMigrator>();
        migrator.RunMigration = _ => Task.CompletedTask;
        var token = TestContext.Current.CancellationToken;
        var cause = new InvalidOperationException("The roles could not be seeded.");
        var roles = CreateSeeder(10, token, () => throw cause);
        var users = CreateSeeder(20, token, () => { });
        var initializer = new DatabaseInitializer(context, [users, roles], NullLogger<DatabaseInitializer>.Instance);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.InitializeAsync(token));

        Assert.Same(cause, error);
        await users.DidNotReceive().SeedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UseDatabaseInitializationAsync_WhenStartupFails_RecordsAndPropagatesTheFailure()
    {
        await using var context = CreateContext();
        var migrator = (RecordingMigrator)context.GetService<IMigrator>();
        var cause = new InvalidOperationException("The migration was rejected.");
        migrator.RunMigration = _ => Task.FromException(cause);
        var logger = new RecordingLogger<DatabaseInitializer>();
        var initializer = new DatabaseInitializer(context, [], logger);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(DatabaseInitializer)).Returns(initializer);
        services.GetService(typeof(ILogger<DatabaseInitializer>)).Returns(logger);
        using var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(services);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scope.UseDatabaseInitializationAsync(
            TestContext.Current.CancellationToken));

        Assert.Same(cause, error);
        var failure = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Same(cause, failure.Cause);
        Assert.Contains("database initialization", failure.Message);
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("initialization completed", StringComparison.Ordinal));
    }

    private static IDataSeeder CreateSeeder(int order, CancellationToken token, Action seed)
    {
        var seeder = Substitute.For<IDataSeeder>();
        seeder.Order.Returns(order);
        seeder.SeedAsync(token).Returns(_ =>
        {
            seed();
            return Task.CompletedTask;
        });
        return seeder;
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer()
            .ReplaceService<IMigrator, RecordingMigrator>()
            .Options;
        return new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
    }

    private sealed class RecordingMigrator : IMigrator
    {
        public Func<CancellationToken, Task> RunMigration { get; set; } = _ => throw new InvalidOperationException();

        public Task MigrateAsync(string? targetMigration = null, CancellationToken cancellationToken = default) =>
            RunMigration(cancellationToken);

        public void Migrate(string? targetMigration = null) => throw new NotSupportedException();
        public bool HasPendingModelChanges() => throw new NotSupportedException();

        public string GenerateScript(string? fromMigration = null, string? toMigration = null,
            MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default) =>
            throw new NotSupportedException();
    }
}
