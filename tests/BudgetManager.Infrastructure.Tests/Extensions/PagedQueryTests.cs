using BudgetManager.Application.Common.Pagination;
using BudgetManager.Application.Enums;
using BudgetManager.Domain.Entities;
using BudgetManager.Infrastructure.Extensions;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Data;
using System.Linq.Expressions;
using System.Text.RegularExpressions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Extensions;

public sealed class PagedQueryTests
{
    [Fact]
    public async Task GetPagedResultAsync_CountsBeforeFilteringAndReturnsTheRequestedPage()
    {
        var commands = CreatePagedResults();
        await using var context = commands.CreateContext();
        var criteria = new PagedSearchCriteria<BankSortField>("North", 3, 2, null);
        var excludedBankId = Guid.NewGuid();
        var logger = new RecordingLogger<PagedQueryTests>();

        var result = await QueryAsync(context, criteria, bank => bank.Id != excludedBankId, logger);

        Assert.Collection(commands.Calls,
            total =>
            {
                Assert.Contains("COUNT(*)", total.Sql);
                Assert.DoesNotContain("WHERE", total.Sql);
            },
            filtered =>
            {
                Assert.Contains("COUNT(*)", filtered.Sql);
                AssertBankFilters(filtered, excludedBankId);
                Assert.DoesNotContain("OFFSET", filtered.Sql);
            },
            page =>
            {
                AssertBankFilters(page, excludedBankId);
                Assert.Matches(@"SELECT \[\w+\]\.\[Name\]\s+FROM", page.Sql);
                AssertPageParameter(page, @"OFFSET (@\w+) ROWS", 3);
                AssertPageParameter(page, @"FETCH NEXT (@\w+) ROWS ONLY", 2);
            });
        Assert.Equal(["North Bank", "Northern Bank"], result.Results);
        Assert.Equal((9, 5, 2), (result.TotalCount, result.FilteredCount, result.ReturnedCount));
        Assert.Equal((3, 2), (result.Offset, result.Limit));
        Assert.All(logger.Entries, entry => Assert.Equal(LogLevel.Debug, entry.Level));
        Assert.Collection(logger.Entries,
            total => Assert.Contains("Counting Bank entities", total.Message),
            filtered => Assert.Contains("Counting filtered Bank entities", filtered.Message),
            page => Assert.Contains("Executing paged Bank query", page.Message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetPagedResultAsync_IgnoresBlankSearch(string? search)
    {
        var commands = CreatePagedResults();
        await using var context = commands.CreateContext();
        var criteria = new PagedSearchCriteria<BankSortField>(search, null, null, null);

        await QueryAsync(context, criteria);

        Assert.Equal(3, commands.Calls.Count);
        Assert.All(commands.Calls, command => Assert.DoesNotContain("WHERE", command.Sql));
    }

    [Theory]
    [InlineData(SortDirection.Ascending, SortDirection.Descending, "", " DESC")]
    [InlineData(SortDirection.Descending, SortDirection.Ascending, " DESC", "")]
    public async Task GetPagedResultAsync_AppliesSupportedSortsInOrderAndBreaksTiesById(
        SortDirection nameDirection, SortDirection bicDirection, string nameSuffix, string bicSuffix)
    {
        var commands = CreatePagedResults();
        await using var context = commands.CreateContext();
        var criteria = new PagedSearchCriteria<BankSortField>(null, null, null,
        [
            new(BankSortField.AccountsCount, SortDirection.Descending),
            new(BankSortField.Name, nameDirection),
            new(BankSortField.Bic, bicDirection)
        ]);

        await QueryAsync(context, criteria);

        Assert.Matches(
            $@"ORDER BY \[\w+\]\.\[Name\]{nameSuffix}, \[\w+\]\.\[Bic\]{bicSuffix}, \[\w+\]\.\[Id\]\s*\z",
            commands.Calls[2].Sql);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(3, null)]
    [InlineData(3, 0)]
    [InlineData(3, -1)]
    public async Task GetPagedResultAsync_AppliesPaginationOnlyWhenRequested(int? offset, int? limit)
    {
        var commands = CreatePagedResults();
        await using var context = commands.CreateContext();
        var criteria = new PagedSearchCriteria<BankSortField>(null, offset, limit, []);

        await QueryAsync(context, criteria);

        var page = commands.Calls[2];
        Assert.Matches(@"ORDER BY \[\w+\]\.\[Id\](?=\s+OFFSET\b|\s*\z)", page.Sql);
        Assert.DoesNotContain("FETCH NEXT", page.Sql);
        if (offset.HasValue && limit.HasValue)
            AssertPageParameter(page, @"OFFSET (@\w+) ROWS", offset.Value);
        else
            Assert.DoesNotContain("OFFSET", page.Sql);
    }

    private static InterceptedQueries CreatePagedResults()
    {
        var commands = new InterceptedQueries();
        commands.AddScalar(9);
        commands.AddScalar(5);
        var rows = new DataTable();
        rows.Columns.Add("Name", typeof(string));
        rows.Rows.Add("North Bank");
        rows.Rows.Add("Northern Bank");
        commands.AddRows(rows);
        return commands;
    }

    private static Task<PagedResult<string>> QueryAsync(
        ApplicationDbContext context,
        PagedSearchCriteria<BankSortField> criteria,
        Expression<Func<Bank, bool>>? filter = null,
        ILogger<PagedQueryTests>? logger = null)
    {
        var searchPattern = criteria.Search + "%";
        return context.Banks.GetPagedResultAsync(
            criteria,
            logger ?? NullLogger<PagedQueryTests>.Instance,
            bank => bank.Name,
            filter,
            bank => EF.Functions.Like(bank.Name, searchPattern),
            bank => bank.Id,
            sort => sort.Field switch
            {
                BankSortField.Name => bank => bank.Name,
                BankSortField.Bic => bank => bank.Bic.Value,
                _ => null
            },
            TestContext.Current.CancellationToken);
    }

    private static void AssertBankFilters(InterceptedQueries.CapturedQuery command, Guid excludedBankId)
    {
        AssertPageParameter(command, @"\[Id\]\s*<>\s*(@\w+)", excludedBankId);
        AssertPageParameter(command, @"\[Name\]\s+LIKE\s+(@\w+)", "North%");
    }

    private static void AssertPageParameter(InterceptedQueries.CapturedQuery command, string sqlPattern, object value)
    {
        var match = Regex.Match(command.Sql, sqlPattern);
        Assert.True(match.Success, $"Expected command to match '{sqlPattern}':\n{command.Sql}");
        Assert.Equal(value, command.Parameters[match.Groups[1].Value]);
    }
}
