using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Common.Pagination;
using BudgetManager.Application.Enums;
using BudgetManager.Application.Features.Account.Search;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class SearchBoundaryTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 100)]
    [InlineData(null, null)]
    public async Task Pagination_AcceptsInclusiveBoundsOrNoPaging(int? offset, int? limit)
    {
        var query = new SearchAccountsQuery(new PagedSearchCriteria(null, true, [], null, offset, limit, null));

        var result = await new SearchAccountsQueryValidator().ValidateAsync(query, TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(null, 10, "Pagination", ErrorCodes.SearchPaginationInvalid, "both")]
    [InlineData(-1, 10, "Offset", ErrorCodes.SearchOffsetInvalid, "0")]
    [InlineData(0, 0, "Limit", ErrorCodes.SearchLimitInvalid, "1 and 100")]
    [InlineData(0, 101, "Limit", ErrorCodes.SearchLimitInvalid, "1 and 100")]
    public async Task Pagination_IdentifiesInvalidParameter(int? offset, int? limit, string field, string code, string detail)
    {
        var query = new SearchAccountsQuery(new PagedSearchCriteria(null, true, [], null, offset, limit, null));

        var result = await new SearchAccountsQueryValidator().ValidateAsync(query, TestContext.Current.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal(field, error.PropertyName);
        Assert.Equal(code, error.ErrorCode);
        Assert.Contains(detail, error.ErrorMessage);
    }

    [Fact]
    public async Task Sorting_ReportsBothInvalidValuesOnSortField()
    {
        var sort = new SortCriterion<AccountSortField>((AccountSortField)888, (SortDirection)999);
        var query = new SearchAccountsQuery(new PagedSearchCriteria(null, true, [], null, null, null, [sort]));

        var result = await new SearchAccountsQueryValidator().ValidateAsync(query, TestContext.Current.CancellationToken);

        Assert.All(result.Errors, error => Assert.Equal("Sort", error.PropertyName));
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.SearchSortFieldInvalid && e.ErrorMessage.Contains("888"));
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.SearchSortDirectionInvalid && e.ErrorMessage.Contains("999"));
    }
}
