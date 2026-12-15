using BudgetManager.Application.Exceptions;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence;
using BudgetManager.Infrastructure.Persistence.Interceptors;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Persistence;

public sealed class SaveChangesBehaviorTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SaveChanges_ReportsAConcurrencyConflictWithItsCause(bool asynchronous, bool explicitAcceptChanges)
    {
        var cause = new DbUpdateConcurrencyException("The update matched no rows.");
        var logger = new RecordingLogger<ApplicationDbContext>();
        await using var context = CreateContext(logger, new SimulatedSave(cause));

        var error = await Assert.ThrowsAsync<ConcurrencyException>(() =>
            SaveAsync(context, asynchronous, explicitAcceptChanges));

        Assert.Same(cause, error.InnerException);
        Assert.Equal("The entity was modified by another operation.", error.Message);
        var diagnostic = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, diagnostic.Level);
        Assert.Same(cause, diagnostic.Cause);
        Assert.StartsWith("Concurrency conflict while saving changes", diagnostic.Message);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SaveChanges_ReportsADatabaseFailureWithItsCause(bool asynchronous, bool explicitAcceptChanges)
    {
        var detail = new InvalidOperationException("The value violates a unique constraint.");
        var cause = new DbUpdateException("The database rejected the write.", detail);
        var logger = new RecordingLogger<ApplicationDbContext>();
        await using var context = CreateContext(logger, new SimulatedSave(cause));

        var error = await Assert.ThrowsAsync<UpdateException>(() =>
            SaveAsync(context, asynchronous, explicitAcceptChanges));

        Assert.Same(cause, error.InnerException);
        Assert.Equal("The entity was not saved.", error.Message);
        var diagnostic = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, diagnostic.Level);
        Assert.Same(cause, diagnostic.Cause);
        Assert.StartsWith("Error while saving changes", diagnostic.Message);
        Assert.Contains(detail.Message, diagnostic.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_AuditsOnlyNewAndModifiedEntities(bool asynchronous)
    {
        var originalTime = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);
        var currentTime = originalTime.AddDays(1);
        var originalUser = Guid.NewGuid();
        var currentUser = Guid.NewGuid();
        var audit = new AuditableInterceptor(new TestCurrentUser(currentUser), new FixedTimeProvider(currentTime));
        await using var context = CreateContext(audit, new SimulatedSave());

        var added = new ApplicationUser { Id = Guid.NewGuid() };
        context.Add(added);
        var modified = TrackExistingUser(context, EntityState.Modified, originalTime, originalUser);
        var deleted = TrackExistingUser(context, EntityState.Deleted, originalTime, originalUser);
        var unchanged = TrackExistingUser(context, EntityState.Unchanged, originalTime, originalUser);

        await SaveAsync(context, asynchronous, explicitAcceptChanges: true);

        Assert.Equal((currentTime, currentUser), (added.CreatedOn, added.CreatedBy));
        Assert.Equal((currentTime, currentUser), (added.UpdatedOn, added.UpdatedBy));
        Assert.Equal((originalTime, originalUser), (modified.CreatedOn, modified.CreatedBy));
        Assert.Equal((currentTime, currentUser), (modified.UpdatedOn, modified.UpdatedBy));
        Assert.Equal((originalTime, originalUser), (deleted.UpdatedOn, deleted.UpdatedBy));
        Assert.Equal((originalTime, originalUser), (unchanged.UpdatedOn, unchanged.UpdatedBy));
    }

    private static ApplicationDbContext CreateContext(params IInterceptor[] interceptors)
        => CreateContext(NullLogger<ApplicationDbContext>.Instance, interceptors);

    private static ApplicationDbContext CreateContext(ILogger<ApplicationDbContext> logger, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
        return new ApplicationDbContext(options, interceptors, logger);
    }

    private static ApplicationUser TrackExistingUser(
        ApplicationDbContext context, EntityState state, DateTimeOffset createdOn, Guid createdBy)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        user.MarkCreated(createdOn, createdBy);
        context.Entry(user).State = state;
        return user;
    }

    private static async Task SaveAsync(ApplicationDbContext context, bool asynchronous, bool explicitAcceptChanges)
    {
        if (asynchronous)
        {
            var token = TestContext.Current.CancellationToken;
            if (explicitAcceptChanges)
                await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, token);
            else
                await context.SaveChangesAsync(token);
        }
        else if (explicitAcceptChanges)
            context.SaveChanges(acceptAllChangesOnSuccess: false);
        else
            context.SaveChanges();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class SimulatedSave(DbUpdateException? error = null) : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
            error is null ? InterceptionResult<int>.SuppressWithResult(0) : throw error;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(SavingChanges(eventData, result));
    }
}
