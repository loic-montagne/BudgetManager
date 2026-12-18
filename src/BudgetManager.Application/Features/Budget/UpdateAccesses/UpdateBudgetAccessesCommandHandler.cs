using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using MediatR;

namespace BudgetManager.Application.Features.Budget.UpdateAccesses;

public sealed class UpdateBudgetAccessesCommandHandler(IBudgetRepository budgetRepository, IBudgetContext budgetContext, ICurrentUser currentUser) : IRequestHandler<UpdateBudgetAccessesCommand>
{
    public async Task Handle(UpdateBudgetAccessesCommand request, CancellationToken cancellationToken)
    {
        var budget = await budgetContext.GetRequiredAsync(request.BudgetId, cancellationToken);
        if (!request.RowVersion.AsSpan().SequenceEqual(budget.RowVersion))
            throw new BudgetManager.Application.Exceptions.ConcurrencyException(
                "Budget access was modified. Reload the access list before saving.",
                new InvalidOperationException("The budget version is stale."));

        foreach (var access in request.Accesses)
            budget.SetPermissions(access.UserId, access.Permissions, currentUser.RequiredUserId);

        await budgetRepository.UpdateAsync(budget, cancellationToken);
    }
}
