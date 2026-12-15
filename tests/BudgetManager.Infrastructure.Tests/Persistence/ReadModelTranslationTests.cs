using System.Data;
using BudgetManager.Application.Common.Pagination;
using BudgetManager.Application.Enums;
using BudgetManager.Infrastructure.Persistence.Queries;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using AccountSearch = BudgetManager.Application.Features.Account.Search.PagedSearchCriteria;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class ReadModelTranslationTests
{
    [Theory]
    [InlineData("Accounts", "INNER JOIN [Banks]")]
    [InlineData("Banks", "COUNT(*)")]
    [InlineData("BudgetCategories", "COUNT(*)")]
    public async Task GetAllAsync_RequestsTheFieldsNeededForTheSummary(string table, string relatedData)
    {
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        int count = table switch
        {
            "Accounts" => (await new AccountQueries(context, NullLogger<AccountQueries>.Instance).GetAllAsync(token)).Count,
            "Banks" => (await new BankQueries(context, NullLogger<BankQueries>.Instance).GetAllAsync(token)).Count,
            "BudgetCategories" => (await new BudgetCategoryQueries(context, NullLogger<BudgetCategoryQueries>.Instance).GetAllAsync(token)).Count,
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };

        Assert.Equal(0, count);
        var sql = Assert.Single(commands.Calls).Sql;
        Assert.Contains($"FROM [{table}]", sql);
        Assert.Contains(relatedData, sql);
    }

    [Theory]
    [InlineData("Accounts", "[Banks]")]
    [InlineData("Banks", "[Accounts]")]
    [InlineData("BudgetCategories", "[BudgetCategoryAssociation]")]
    public async Task GetByIdAsync_UsesTheRequestedIdAndKeepsOptionalAuditUsers(string table, string relatedTable)
    {
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddRows(new DataTable());
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;

        object? result = table switch
        {
            "Accounts" => await new AccountQueries(context, NullLogger<AccountQueries>.Instance).GetByIdAsync(id, token),
            "Banks" => await new BankQueries(context, NullLogger<BankQueries>.Instance).GetByIdAsync(id, token),
            "BudgetCategories" => await new BudgetCategoryQueries(context, NullLogger<BudgetCategoryQueries>.Instance).GetByIdAsync(id, token),
            _ => throw new ArgumentOutOfRangeException(nameof(table))
        };

        Assert.Null(result);
        var command = Assert.Single(commands.Calls);
        Assert.Contains($"FROM [{table}]", command.Sql);
        Assert.Contains(relatedTable, command.Sql);
        Assert.Matches(@"WHERE \[\w+\]\.\[Id\] = @\w+", command.Sql);
        Assert.Contains(id, command.Parameters.Values);
        Assert.Matches(@"LEFT JOIN \[AspNetUsers\].*\[CreatedBy\] = \[\w+\]\.\[Id\]", command.Sql);
        Assert.Matches(@"LEFT JOIN \[AspNetUsers\].*\[UpdatedBy\] = \[\w+\]\.\[Id\]", command.Sql);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, false)]
    [InlineData(false, null)]
    [InlineData(false, true)]
    public async Task AccountSearchAsync_AppliesOnlyTheRequestedBankAndClosureFilters(bool allBanks, bool? isClosed)
    {
        var commands = EmptyPage();
        var bankIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        await using var context = commands.CreateContext();
        var criteria = new AccountSearch(isClosed, allBanks, bankIds, null, null, null, null);

        await new AccountQueries(context, NullLogger<AccountQueries>.Instance)
            .SearchAsync(criteria, TestContext.Current.CancellationToken);

        Assert.Equal(3, commands.Calls.Count);
        Assert.DoesNotContain("WHERE", commands.Calls[0].Sql);
        Assert.All(commands.Calls.Skip(1), command =>
        {
            if (isClosed.HasValue)
            {
                Assert.Matches(@"(@\w+ = \[\w+\]\.\[IsClosed\]|\[\w+\]\.\[IsClosed\] = @\w+)", command.Sql);
                Assert.Contains(isClosed.Value, command.Parameters.Values);
            }
            if (!allBanks)
            {
                Assert.Matches(@"\[BankId\] IN\s*\(", command.Sql);
                Assert.All(bankIds, id => Assert.Contains(id, command.Parameters.Values));
            }
            if (!allBanks && isClosed.HasValue)
                Assert.Contains(" AND ", command.Sql);
            if (allBanks && !isClosed.HasValue)
                Assert.DoesNotContain("WHERE", command.Sql);
            Assert.Equal((isClosed.HasValue ? 1 : 0) + (allBanks ? 0 : bankIds.Length), command.Parameters.Count);
        });
    }

    [Theory]
    [InlineData("Accounts", "Iban", "Bic")]
    [InlineData("Banks", "Bic", "Bic")]
    [InlineData("BudgetCategories", "Description", "Description")]
    public async Task SearchAsync_CombinesSearchFieldsAndUsesAStableOrder(string table, string secondColumn, string sortColumn)
    {
        var commands = EmptyPage();
        await using var context = commands.CreateContext();
        var token = TestContext.Current.CancellationToken;
        const string search = "North_";

        switch (table)
        {
            case "Accounts":
                await new AccountQueries(context, NullLogger<AccountQueries>.Instance)
                    .SearchAsync(new AccountSearch(null, true, [], search, null, null,
                        [new(AccountSortField.Bic, SortDirection.Descending)]), token);
                break;
            case "Banks":
                await new BankQueries(context, NullLogger<BankQueries>.Instance)
                    .SearchAsync(new PagedSearchCriteria<BankSortField>(search, null, null,
                        [new(BankSortField.Bic, SortDirection.Descending)]), token);
                break;
            case "BudgetCategories":
                await new BudgetCategoryQueries(context, NullLogger<BudgetCategoryQueries>.Instance)
                    .SearchAsync(new PagedSearchCriteria<BudgetCategorySortField>(search, null, null,
                        [new(BudgetCategorySortField.Description, SortDirection.Descending)]), token);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(table));
        }

        Assert.Equal(3, commands.Calls.Count);
        Assert.All(commands.Calls.Skip(1), command =>
        {
            Assert.Contains($"FROM [{table}]", command.Sql);
            Assert.Contains(@"%North\_%", command.Parameters.Values);
            Assert.Matches($@"\[Name\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[{secondColumn}\] LIKE", command.Sql);
            if (table == "Accounts")
            {
                Assert.Matches(@"\[Iban\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[Name\] LIKE", command.Sql);
                Assert.Matches(@"\[Name\] LIKE @\w+ ESCAPE N'\\' OR \[\w+\]\.\[Bic\] LIKE", command.Sql);
            }
        });
        Assert.Matches($@"ORDER BY \[\w+\]\.\[{sortColumn}\] DESC, \[\w+\]\.\[Id\]\s*\z", commands.Calls[2].Sql);
    }

    private static InterceptedQueries EmptyPage()
    {
        var commands = new InterceptedQueries();
        commands.AddScalar(8);
        commands.AddScalar(0);
        commands.AddRows(new DataTable());
        return commands;
    }
}
