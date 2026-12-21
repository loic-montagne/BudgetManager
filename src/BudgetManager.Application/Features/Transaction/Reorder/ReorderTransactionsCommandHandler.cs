using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Exceptions;
using MediatR;

namespace BudgetManager.Application.Features.Transaction.Reorder;

public sealed class ReorderTransactionsCommandHandler(IBudgetRepository budgetRepository, IBudgetContext budgetContext, ICurrentUser currentUser)
    : IRequestHandler<ReorderTransactionsCommand>
{
    public async Task Handle(ReorderTransactionsCommand request, CancellationToken cancellationToken)
    {
        var budget = await budgetContext.GetRequiredAsync(request.BudgetId, cancellationToken);
        var currentOrder = budget.Transactions
            .Where(transaction => transaction.CategoryId == request.CategoryId)
            .OrderBy(transaction => transaction.Order)
            .ThenBy(transaction => transaction.Id)
            .Select(transaction => transaction.Id);
        if (!currentOrder.SequenceEqual(request.ExpectedTransactionsIds))
        {
            throw new ConcurrencyException(
                "The transaction order has changed.",
                new InvalidOperationException("The submitted transaction order is stale."));
        }

        budget.ReorderTransactions(request.CategoryId, request.TransactionsIds, currentUser.RequiredUserId);
        await budgetRepository.UpdateAsync(budget, cancellationToken);
    }
}
