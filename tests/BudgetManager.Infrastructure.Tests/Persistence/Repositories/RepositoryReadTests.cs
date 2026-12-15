using System.Data;
using System.Text.RegularExpressions;
using BudgetManager.Domain.ValueObjects;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Repositories;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence.Repositories;

public sealed class RepositoryReadTests
{
    private const string NameFilter = @"\[Name\] = (@\w+)";
    private const string ExcludedIdFilter = @" AND \[\w+\]\.\[Id\] <> (@\w+)";

    [Theory]
    [InlineData("Accounts")]
    [InlineData("Banks")]
    [InlineData("Budgets")]
    [InlineData("BudgetCategories")]
    public async Task IsNameUniqueAsync_ExcludesOnlyTheRecordBeingEdited(string table)
    {
        const string name = "Household";
        var excludedId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        commands.AddScalar(false);
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        Assert.False(await IsNameUniqueAsync(context, table, name, null, token));
        Assert.True(await IsNameUniqueAsync(context, table, name, excludedId, token));

        AssertCollectionFilters(commands, table, NameFilter, name, excludedId);
    }

    [Theory]
    [InlineData("Accounts", "Iban", "FR1420041010050500013M02606")]
    [InlineData("Banks", "Bic", "PSSTFRPP")]
    public async Task IsBankIdentifierUniqueAsync_UsesTheMappedValueAndOptionalExclusion(string table, string column, string value)
    {
        var excludedId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        commands.AddScalar(false);
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        Assert.False(await IsIdentifierUnique(null));
        Assert.True(await IsIdentifierUnique(excludedId));

        AssertCollectionFilters(commands, table, $@"\[{column}\] = (@\w+)", value, excludedId);

        Task<bool> IsIdentifierUnique(Guid? id) => table == "Accounts"
            ? new AccountRepository(context).IsIbanUniqueAsync(Iban.Create(value), id, token)
            : new BankRepository(context).IsBicUniqueAsync(Bic.Create(value), id, token);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task TransactionNameUniqueness_IsScopedToTheBudgetAndCategory(bool excludeCurrent, bool exists)
    {
        const string name = "Groceries";
        var budgetId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        Guid? excludedId = excludeCurrent ? Guid.NewGuid() : null;
        var commands = new InterceptedQueries();
        commands.AddScalar(exists);
        await using var context = commands.CreateContext();
        var repository = new TransactionRepository(context);

        var isUnique = await repository.IsNameUniqueAsync(name, budgetId, categoryId, excludedId,
            TestContext.Current.CancellationToken);

        Assert.Equal(!exists, isUnique);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("FROM [Transactions]", command.Sql);
        const string scope = NameFilter + @" AND \[\w+\]\.\[BudgetId\] = (@\w+) AND \[\w+\]\.\[CategoryId\] = (@\w+)";
        if (excludedId.HasValue)
            AssertParameters(command, scope + ExcludedIdFilter, name, budgetId, categoryId, excludedId.Value);
        else
        {
            AssertParameters(command, scope, name, budgetId, categoryId);
            Assert.DoesNotContain("[Id]", command.Sql);
        }
    }

    [Fact]
    public async Task AccountUsage_ChecksBothEndsOfATransfer()
    {
        var accountId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        commands.AddScalar(false);
        await using var context = commands.CreateContext();
        var repository = new AccountRepository(context);
        var token = TestContext.Current.CancellationToken;

        Assert.True(await repository.IsUsedAsync(accountId, token));
        Assert.False(await repository.IsUsedAsync(accountId, token));

        Assert.Equal(2, commands.Calls.Count);
        Assert.All(commands.Calls, command =>
        {
            Assert.Contains("FROM [Transactions]", command.Sql);
            AssertParameters(command, @"\[AccountId\] = (@\w+) OR \[\w+\]\.\[TransferAccountId\] = (@\w+)", accountId, accountId);
        });
    }

    [Theory]
    [InlineData("Accounts", "BankId")]
    [InlineData("Transactions", "CategoryId")]
    public async Task IsUsedAsync_FiltersByTheRequestedOwnerOfTheReference(string table, string column)
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        var isUsed = table == "Accounts"
            ? await new BankRepository(context).IsUsedAsync(id, token)
            : await new BudgetCategoryRepository(context).IsUsedAsync(id, token);

        Assert.True(isUsed);
        var command = Assert.Single(commands.Calls);
        Assert.Contains($"FROM [{table}]", command.Sql);
        AssertParameters(command, $@"\[{column}\] = (@\w+)", id);
    }

    [Fact]
    public async Task CategoryUsageWithinABudget_RequiresBothTheBudgetAndTheCategory()
    {
        var budgetId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        await using var context = commands.CreateContext();

        var isUsed = await new BudgetCategoryRepository(context).IsUsedAsync(
            categoryId, budgetId, TestContext.Current.CancellationToken);

        Assert.True(isUsed);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("FROM [Transactions]", command.Sql);
        AssertParameters(command, @"\[BudgetId\] = (@\w+) AND \[\w+\]\.\[CategoryId\] = (@\w+)", budgetId, categoryId);
    }

    [Theory]
    [InlineData("Accounts")]
    [InlineData("Banks")]
    [InlineData("Transactions")]
    public async Task GetTrackedByIdAsync_WhenNoRowMatches_ReturnsNull(string table)
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        object? entity = table switch
        {
            "Accounts" => await new AccountRepository(context).GetTrackedByIdAsync(id, token),
            "Banks" => await new BankRepository(context).GetTrackedByIdAsync(id, token),
            "Transactions" => await new TransactionRepository(context).GetTrackedByIdAsync(id, token),
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };

        Assert.Null(entity);
        var command = Assert.Single(commands.Calls);
        Assert.Contains($"FROM [{table}]", command.Sql);
        AssertParameters(command, @"\[Id\] = (@\w+)", id);
    }

    [Fact]
    public async Task GetTrackedBudget_RequestsTheCompleteAggregateForTheRequestedId()
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();

        var budget = await new BudgetRepository(context).GetTrackedByIdAsync(id, TestContext.Current.CancellationToken);

        Assert.Null(budget);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("FROM [Budgets]", command.Sql);
        Assert.Contains("JOIN [BudgetAccesses]", command.Sql);
        Assert.Contains("FROM [BudgetCategoryAssociation]", command.Sql);
        Assert.Contains("JOIN [BudgetCategories]", command.Sql);
        Assert.Contains("JOIN [Transactions]", command.Sql);
        AssertParameters(command, @"\[Id\] = (@\w+)", id);
    }

    [Fact]
    public async Task GetTrackedCategory_IncludesItsAssociatedBudgets()
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();

        var category = await new BudgetCategoryRepository(context).GetTrackedByIdAsync(id,
            TestContext.Current.CancellationToken);

        Assert.Null(category);
        var command = Assert.Single(commands.Calls);
        Assert.Contains("FROM [BudgetCategories]", command.Sql);
        Assert.Contains("FROM [BudgetCategoryAssociation]", command.Sql);
        Assert.Contains("JOIN [Budgets]", command.Sql);
        AssertParameters(command, @"\[Id\] = (@\w+)", id);
    }

    private static Task<bool> IsNameUniqueAsync(ApplicationDbContext context, string table, string name, Guid? id, CancellationToken token) =>
        table switch
        {
            "Accounts" => new AccountRepository(context).IsNameUniqueAsync(name, id, token),
            "Banks" => new BankRepository(context).IsNameUniqueAsync(name, id, token),
            "Budgets" => new BudgetRepository(context).IsNameUniqueAsync(name, id, token),
            "BudgetCategories" => new BudgetCategoryRepository(context).IsNameUniqueAsync(name, id, token),
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };

    private static void AssertCollectionFilters(InterceptedQueries commands, string table, string filter, string value, Guid excludedId)
    {
        Assert.Collection(commands.Calls,
            all =>
            {
                Assert.Contains($"FROM [{table}]", all.Sql);
                AssertParameters(all, filter, value);
                Assert.DoesNotContain("[Id]", all.Sql);
            },
            excluding =>
            {
                Assert.Contains($"FROM [{table}]", excluding.Sql);
                AssertParameters(excluding, filter + ExcludedIdFilter, value, excludedId);
            });
    }

    private static void AssertParameters(InterceptedQueries.CapturedQuery command, string sqlPattern, params object[] expected)
    {
        var match = Regex.Match(command.Sql, sqlPattern);
        Assert.True(match.Success, command.Sql);
        for (var index = 0; index < expected.Length; index++)
            Assert.Equal(expected[index], command.Parameters[match.Groups[index + 1].Value]);
    }
}
