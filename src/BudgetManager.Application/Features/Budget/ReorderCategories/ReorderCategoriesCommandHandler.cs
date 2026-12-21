using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Exceptions;
using MediatR;

namespace BudgetManager.Application.Features.Budget.ReorderCategories;

public sealed class ReorderCategoriesCommandHandler(IBudgetRepository budgetRepository, IBudgetContext budgetContext, ICurrentUser currentUser) : IRequestHandler<ReorderCategoriesCommand>
{
    public async Task Handle(ReorderCategoriesCommand request, CancellationToken cancellationToken)
    {
        var budget = await budgetContext.GetRequiredAsync(request.BudgetId, cancellationToken);
        if (request.ExpectedCategoriesIds is { } expectedIds &&
            !budget.AssociatedCategories.OrderBy(category => category.Order).Select(category => category.CategoryId).SequenceEqual(expectedIds))
        {
            throw new ConcurrencyException(
                "The budget category order has changed.",
                new InvalidOperationException("The submitted category order is stale."));
        }

        budget.ReorderCategories(request.CategoriesIds, currentUser.RequiredUserId);
        await budgetRepository.UpdateAsync(budget, cancellationToken);
    }
}
