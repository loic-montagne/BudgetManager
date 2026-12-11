using BudgetManager.Application.Exceptions;
using BudgetManager.Infrastructure.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Extensions;

public sealed class PersistenceErrorTests
{
    [Fact]
    public void DatabaseFailureWithoutEntityEntries_PreservesNestedProviderMessages()
    {
        var cause = new InvalidOperationException("Connection unavailable", new TimeoutException("Timed out"));
        var error = new DbUpdateException("Save failed", cause);

        Assert.Equal($"Connection unavailable{Environment.NewLine}Timed out", error.ToErrorString());
    }

    [Fact]
    public void FailedIdentityOperation_PreservesAllCodesAndDescriptionsInOrder()
    {
        var failure = IdentityResult.Failed(
            new IdentityError { Code = "First", Description = "First failure" },
            new IdentityError { Code = "Second", Description = "Second failure" });

        var result = failure.GetResult();
        var exception = Assert.Throws<UpdateException>(() => failure.EnsureSucceeded("Updating profile"));

        Assert.Equal([("First", "First failure"), ("Second", "Second failure")], result.Errors);
        var cause = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("Updating profile", cause.Message);
        Assert.Contains($"First: First failure{Environment.NewLine}Second: Second failure", cause.Message);
    }
}
