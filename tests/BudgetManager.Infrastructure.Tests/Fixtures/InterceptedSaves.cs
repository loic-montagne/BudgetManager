using BudgetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace BudgetManager.Infrastructure.Tests.Fixtures;

internal sealed class InterceptedSaves : SaveChangesInterceptor
{
    public List<CapturedSave> Calls { get; } = [];
    public DbUpdateException? Failure { get; set; }

    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer()
            .AddInterceptors(this)
            .Options;
        return new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context!;
        var entries = context.ChangeTracker.Entries()
            .Select(entry => (entry.Entity, entry.State))
            .ToArray();
        Calls.Add(new CapturedSave(entries, cancellationToken, context.Database.CurrentTransaction is not null));
        if (Failure is not null)
            throw Failure;
        return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }

    public sealed record CapturedSave(
        IReadOnlyList<(object Entity, EntityState State)> Entries,
        CancellationToken CancellationToken,
        bool IsInTransaction);
}
