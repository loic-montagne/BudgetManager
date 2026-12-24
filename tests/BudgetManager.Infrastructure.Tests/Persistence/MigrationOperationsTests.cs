using BudgetManager.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class MigrationOperationsTests
{
    private const string SqlServerProvider = "Microsoft.EntityFrameworkCore.SqlServer";

    [Theory]
    [InlineData(typeof(AddAccountSavingsFlag), "Accounts", "IsSavingsAccount")]
    [InlineData(typeof(AddBudgetAccessFollowFlag), "BudgetAccesses", "IsFollowed")]
    public void FlagMigration_DefaultsExistingRowsToFalseAndRollsBackOnlyTheFlag(
        Type migrationType, string table, string column)
    {
        var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(migrationType));

        var added = Assert.IsType<AddColumnOperation>(Assert.Single(migration.UpOperations));
        Assert.Equal(table, added.Table);
        Assert.Equal(column, added.Name);
        Assert.Equal(typeof(bool), added.ClrType);
        Assert.Equal("bit", added.ColumnType);
        Assert.False(added.IsNullable);
        Assert.False(Assert.IsType<bool>(added.DefaultValue));

        var dropped = Assert.IsType<DropColumnOperation>(Assert.Single(migration.DownOperations));
        Assert.Equal(table, dropped.Table);
        Assert.Equal(column, dropped.Name);
    }

    [Fact]
    public void DashboardPreferencesMigration_CreatesTheAccessDependentTableAndDropsOnlyThatTableOnRollback()
    {
        var migration = new AddDashboardBudgetPreferences { ActiveProvider = SqlServerProvider };
        var expected = Assert.Single(GetSchema(migration).OfType<CreateTableOperation>(),
            table => table.Name == "DashboardBudgetPreferences");

        var created = Assert.IsType<CreateTableOperation>(Assert.Single(migration.UpOperations));
        AssertTable(expected, created);
        var access = Assert.Single(created.ForeignKeys);
        Assert.Equal("BudgetAccesses", access.PrincipalTable);
        Assert.Equal(ReferentialAction.Cascade, access.OnDelete);

        var dropped = Assert.IsType<DropTableOperation>(Assert.Single(migration.DownOperations));
        Assert.Equal(created.Name, dropped.Name);
    }

    [Fact]
    public void TransactionOrderMigration_RanksEachCategoryBeforeMakingOrderRequired()
    {
        var migration = new AddTransactionOrderInCategory();

        Assert.Collection(migration.UpOperations,
            operation =>
            {
                var added = Assert.IsType<AddColumnOperation>(operation);
                Assert.Equal("Transactions", added.Table);
                Assert.Equal("Order", added.Name);
                Assert.Equal("int", added.ColumnType);
                Assert.Equal(typeof(int), added.ClrType);
                Assert.True(added.IsNullable);
            },
            operation =>
            {
                var sql = Assert.IsType<SqlOperation>(operation).Sql;
                Assert.Contains("PARTITION BY [BudgetId], [CategoryId]", sql);
                Assert.Contains("ORDER BY [Name] COLLATE French_100_CS_AS", sql);
                Assert.Contains("CONVERT(char(36), [Id]) COLLATE Latin1_General_100_BIN2", sql);
                Assert.Contains(") - 1 AS [Position]", sql);
                Assert.Contains("SET [Order] = [RankedTransactions].[Position]", sql);
                Assert.Contains("ON [Transactions].[Id] = [RankedTransactions].[Id]", sql);
            },
            operation =>
            {
                var altered = Assert.IsType<AlterColumnOperation>(operation);
                Assert.Equal("Transactions", altered.Table);
                Assert.Equal("Order", altered.Name);
                Assert.Equal("int", altered.ColumnType);
                Assert.False(altered.IsNullable);
                Assert.Equal("int", altered.OldColumn.ColumnType);
                Assert.True(altered.OldColumn.IsNullable);
            });

        var dropped = Assert.IsType<DropColumnOperation>(Assert.Single(migration.DownOperations));
        Assert.Equal("Transactions", dropped.Table);
        Assert.Equal("Order", dropped.Name);
    }

    // The generated historical models provide an independent reference for the migration operations.
    private static readonly Lazy<IReadOnlyList<MigrationOperation>> InitialSchema =
        new(() => GetSchema(new InitialCreate { ActiveProvider = SqlServerProvider }));

    private static readonly Lazy<IReadOnlyList<MigrationOperation>> OrderedCategoriesSchema =
        new(() => GetSchema(new AddBudgetCategoryOrderInBudget { ActiveProvider = SqlServerProvider }));

    [Fact]
    public void InitialMigration_CreatesTablesAndIndexesFromTheHistoricalModel()
    {
        var operations = new InitialCreate { ActiveProvider = SqlServerProvider }.UpOperations;
        var expectedTables = InitialSchema.Value.OfType<CreateTableOperation>().OrderBy(table => table.Name).ToArray();
        var actualTables = operations.OfType<CreateTableOperation>().OrderBy(table => table.Name).ToArray();

        Assert.Equal(expectedTables.Select(table => table.Name), actualTables.Select(table => table.Name));
        foreach (var (expected, actual) in expectedTables.Zip(actualTables))
            AssertTable(expected, actual);

        var expectedIndexes = InitialSchema.Value.OfType<CreateIndexOperation>();
        // EF Core 10 needs these two indexes on complex value objects to be created manually.
        var actualIndexes = operations.OfType<CreateIndexOperation>()
            .Where(index => index.Name is not ("IX_Accounts_Iban" or "IX_Banks_Bic"));
        Assert.Equal(IndexShapes(expectedIndexes), IndexShapes(actualIndexes));
    }

    [Theory]
    [InlineData("Accounts", "Iban", "IX_Accounts_Iban")]
    [InlineData("Banks", "Bic", "IX_Banks_Bic")]
    public void InitialMigration_CreatesTheManualUniqueIndexes(string table, string column, string name)
    {
        var operations = new InitialCreate { ActiveProvider = SqlServerProvider }.UpOperations;

        var index = Assert.Single(operations.OfType<CreateIndexOperation>(), item => item.Name == name);
        Assert.Equal(table, index.Table);
        Assert.Equal(column, Assert.Single(index.Columns));
        Assert.True(index.IsUnique);
        Assert.Null(index.Filter);
    }

    [Fact]
    public void InitialMigration_RollbackDropsDependentTablesBeforeTheirPrincipals()
    {
        var operations = new InitialCreate { ActiveProvider = SqlServerProvider }.DownOperations;
        var tables = InitialSchema.Value.OfType<CreateTableOperation>().ToArray();

        var dropped = operations.Select(operation => Assert.IsType<DropTableOperation>(operation).Name).ToArray();
        Assert.Equal(tables.Select(table => table.Name).Order(), dropped.Order());
        var order = dropped.Select((table, index) => (table, index)).ToDictionary(x => x.table, x => x.index);
        foreach (var table in tables)
        {
            foreach (var foreignKey in table.ForeignKeys.Where(key => key.PrincipalTable != table.Name))
                Assert.True(order[table.Name] < order[foreignKey.PrincipalTable], foreignKey.Name);
        }
    }

    [Fact]
    public void UserTokenValidityMigration_AddsAndRollsBackBothNullableTimestamps()
    {
        var migration = new AddUserTokenValidity { ActiveProvider = SqlServerProvider };
        string[] names = ["ActivationEmailExpiresOn", "ActivationEmailSentOn"];

        var added = migration.UpOperations.Select(operation => Assert.IsType<AddColumnOperation>(operation)).ToArray();
        Assert.Equal(names, added.Select(column => column.Name).Order());
        Assert.All(added, column =>
        {
            Assert.Equal("AspNetUsers", column.Table);
            Assert.Equal("datetimeoffset", column.ColumnType);
            Assert.Equal(typeof(DateTimeOffset), column.ClrType);
            Assert.True(column.IsNullable);
        });

        var dropped = migration.DownOperations.Select(operation => Assert.IsType<DropColumnOperation>(operation)).ToArray();
        Assert.Equal(names, dropped.Select(column => column.Name).Order());
        Assert.All(dropped, column => Assert.Equal("AspNetUsers", column.Table));
    }

    [Theory]
    [InlineData(false, "BudgetCategoryAssociation", "BudgetBudgetCategory")]
    [InlineData(true, "BudgetBudgetCategory", "BudgetCategoryAssociation")]
    public void CategoryOrderMigration_TransfersAssociationsBeforeDroppingTheOldTable(
        bool rollback, string destination, string source)
    {
        var migration = new AddBudgetCategoryOrderInBudget { ActiveProvider = SqlServerProvider };
        var operations = rollback ? migration.DownOperations : migration.UpOperations;
        var expectedSchema = rollback ? InitialSchema.Value : OrderedCategoriesSchema.Value;
        var expectedTable = Assert.Single(expectedSchema.OfType<CreateTableOperation>(), table => table.Name == destination);
        var expectedIndexes = expectedSchema.OfType<CreateIndexOperation>().Where(index => index.Table == destination);

        Assert.Collection(operations,
            operation => AssertTable(expectedTable, Assert.IsType<CreateTableOperation>(operation)),
            operation => Assert.Equal(IndexShapes(expectedIndexes), IndexShapes([Assert.IsType<CreateIndexOperation>(operation)])),
            operation =>
            {
                var sql = Assert.IsType<SqlOperation>(operation).Sql;
                Assert.Contains($"INSERT INTO {destination}", sql, StringComparison.OrdinalIgnoreCase);
                Assert.Contains($"FROM {source}", sql, StringComparison.OrdinalIgnoreCase);
                if (!rollback)
                    Assert.Matches(@"ROW_NUMBER\s*\(\)\s+OVER\s*\(\s*PARTITION BY BudgetsId\s+ORDER BY CategoriesId\s*\)\s*-\s*1", sql);
            },
            operation => Assert.Equal(source, Assert.IsType<DropTableOperation>(operation).Name));
    }

    private static IReadOnlyList<MigrationOperation> GetSchema(Migration migration)
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseSqlServer().Options);
        var model = context.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel, designTime: true);
        return context.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel());
    }

    private static void AssertTable(CreateTableOperation expected, CreateTableOperation actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Schema, actual.Schema);
        Assert.NotNull(expected.PrimaryKey);
        Assert.NotNull(actual.PrimaryKey);
        Assert.Equal(expected.PrimaryKey.Name, actual.PrimaryKey.Name);
        Assert.Equal(expected.PrimaryKey.Columns, actual.PrimaryKey.Columns);
        Assert.Equal(ColumnShapes(expected.Columns), ColumnShapes(actual.Columns));
        Assert.Equal(ForeignKeyShapes(expected.ForeignKeys), ForeignKeyShapes(actual.ForeignKeys));
    }

    private static IEnumerable<ColumnShape> ColumnShapes(IEnumerable<AddColumnOperation> columns) =>
        columns.OrderBy(column => column.Name).Select(column => new ColumnShape(
            column.Name, column.ColumnType, column.ClrType, column.IsNullable, column.MaxLength, column.IsRowVersion,
            column.Collation, column.FindAnnotation("SqlServer:Identity")?.Value));

    private static IEnumerable<IndexShape> IndexShapes(IEnumerable<CreateIndexOperation> indexes) =>
        indexes.OrderBy(index => index.Name).Select(index => new IndexShape(
            index.Name, index.Table, string.Join(",", index.Columns), index.IsUnique, index.Filter));

    private static IEnumerable<ForeignKeyShape> ForeignKeyShapes(IEnumerable<AddForeignKeyOperation> keys) =>
        keys.OrderBy(key => key.Name).Select(key => new ForeignKeyShape(
            key.Name, string.Join(",", key.Columns), key.PrincipalTable, string.Join(",", key.PrincipalColumns!), key.OnDelete));

    private sealed record ColumnShape(string Name, string? SqlType, Type ClrType, bool Nullable, int? MaxLength,
        bool RowVersion, string? Collation, object? Identity);
    private sealed record IndexShape(string Name, string Table, string Columns, bool Unique, string? Filter);
    private sealed record ForeignKeyShape(string Name, string Columns, string PrincipalTable, string PrincipalColumns,
        ReferentialAction Deletion);
}
