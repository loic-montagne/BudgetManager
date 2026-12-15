using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence.Repositories.Common;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence.Repositories;

public sealed class GenericRepositoryTests
{
    [Fact]
    public async Task CreateAsync_SavesTheNewEntityAsAdded()
    {
        var save = new InterceptedSaves();
        await using var context = save.CreateContext();
        var repository = new GenericRepository<ApplicationUser>(context);
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        var cancellationToken = TestContext.Current.CancellationToken;

        await repository.CreateAsync(user, cancellationToken);

        AssertSave(save, user, EntityState.Added, cancellationToken);
    }

    [Fact]
    public async Task UpdateAsync_SavesChangesToTheTrackedEntity()
    {
        var save = new InterceptedSaves();
        await using var context = save.CreateContext();
        var repository = new GenericRepository<ApplicationUser>(context);
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Alex" };
        context.Attach(user);
        user.FirstName = "Alice";
        var cancellationToken = TestContext.Current.CancellationToken;

        await repository.UpdateAsync(user, cancellationToken);

        AssertSave(save, user, EntityState.Modified, cancellationToken);
    }

    [Fact]
    public async Task UpdateAsync_RejectsDetachedEntityBeforeSaving()
    {
        var save = new InterceptedSaves();
        await using var context = save.CreateContext();
        var repository = new GenericRepository<ApplicationUser>(context);
        var user = new ApplicationUser { Id = Guid.NewGuid() };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.UpdateAsync(user, TestContext.Current.CancellationToken));

        Assert.Equal("The entity must be tracked before it can be updated.", error.Message);
        Assert.Empty(save.Calls);
    }

    [Fact]
    public async Task DeleteAsync_SavesTheEntityAsDeleted()
    {
        var save = new InterceptedSaves();
        await using var context = save.CreateContext();
        var repository = new GenericRepository<ApplicationUser>(context);
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        context.Attach(user);
        var cancellationToken = TestContext.Current.CancellationToken;

        await repository.DeleteAsync(user, cancellationToken);

        AssertSave(save, user, EntityState.Deleted, cancellationToken);
    }

    [Theory]
    [InlineData(nameof(GenericRepository<ApplicationUser>.CreateAsync))]
    [InlineData(nameof(GenericRepository<ApplicationUser>.UpdateAsync))]
    [InlineData(nameof(GenericRepository<ApplicationUser>.DeleteAsync))]
    public async Task WriteOperation_RejectsNullEntityBeforeSaving(string operation)
    {
        var save = new InterceptedSaves();
        await using var context = save.CreateContext();
        var repository = new GenericRepository<ApplicationUser>(context);
        var cancellationToken = TestContext.Current.CancellationToken;
        Func<Task> write = operation switch
        {
            nameof(GenericRepository<ApplicationUser>.CreateAsync) => () => repository.CreateAsync(null!, cancellationToken),
            nameof(GenericRepository<ApplicationUser>.UpdateAsync) => () => repository.UpdateAsync(null!, cancellationToken),
            nameof(GenericRepository<ApplicationUser>.DeleteAsync) => () => repository.DeleteAsync(null!, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        await Assert.ThrowsAsync<ArgumentNullException>("entity", write);

        Assert.Empty(save.Calls);
    }

    private static void AssertSave(
        InterceptedSaves save, ApplicationUser user, EntityState state, CancellationToken cancellationToken)
    {
        var call = Assert.Single(save.Calls);
        var entry = Assert.Single(call.Entries);
        Assert.Same(user, entry.Entity);
        Assert.Equal(state, entry.State);
        Assert.Equal(cancellationToken, call.CancellationToken);
    }
}
