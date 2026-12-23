using BudgetManager.Application.Exceptions;
using BudgetManager.Infrastructure.Extensions;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Extensions;

public sealed class PersistenceErrorTests
{
    [Fact]
    public void DatabaseFailureForBudgetAccess_IdentifiesBothPartsOfTheKey()
    {
        var owner = Guid.NewGuid();
        var budget = BudgetManager.Domain.Entities.Budget.Create("Household", owner);
        var commands = new Fixtures.InterceptedQueries();
        using var context = commands.CreateContext();
        var entry = context.Entry(Assert.Single(budget.Accesses));
        entry.State = EntityState.Deleted;
        var error = new DbUpdateException("Access deletion failed", [entry]);

        var details = error.ToErrorString();

        Assert.Contains($"UserId={owner}, BudgetId={budget.Id}", details);
    }

    [Fact]
    public void DatabaseFailureWithoutEntityEntries_PreservesNestedProviderMessages()
    {
        var cause = new InvalidOperationException("Connection unavailable", new TimeoutException("Timed out"));
        var error = new DbUpdateException("Save failed", cause);

        Assert.Equal($"Connection unavailable{Environment.NewLine}Timed out", error.ToErrorString());
    }

    [Fact]
    public void DatabaseFailureWithTrackedEntries_ReportsEachEntityStateAndKey()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
        using var context = new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
        var modified = new ApplicationUser { Id = Guid.NewGuid() };
        var deleted = new ApplicationUser { Id = Guid.NewGuid() };
        var modifiedEntry = context.Entry(modified);
        var deletedEntry = context.Entry(deleted);
        modifiedEntry.State = EntityState.Modified;
        deletedEntry.State = EntityState.Deleted;
        var error = new DbUpdateException("Write rejected", [modifiedEntry, deletedEntry]);

        var details = error.ToErrorString().Split(Environment.NewLine);

        Assert.Collection(details,
            line =>
            {
                Assert.Contains(nameof(ApplicationUser), line);
                Assert.Contains(nameof(EntityState.Modified), line);
                Assert.Contains($"Id={modified.Id}", line);
            },
            line =>
            {
                Assert.Contains(nameof(EntityState.Deleted), line);
                Assert.Contains($"Id={deleted.Id}", line);
            });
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
        Assert.Equal("One or more errors occurred while saving user.", exception.Message);
        var cause = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("Updating profile", cause.Message);
        Assert.Contains($"First: First failure{Environment.NewLine}Second: Second failure", cause.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuccessfulOrAbsentIdentityResult_DoesNotReportAnError(bool hasResult)
    {
        IdentityResult? result = hasResult ? IdentityResult.Success : null;

        Assert.Empty(result.GetResult().Errors);
        result.EnsureSucceeded("Saving account preferences");
    }
}
