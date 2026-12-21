using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Extensions;
using FluentValidation;

namespace BudgetManager.Application.Features.Transaction.Reorder;

public sealed class ReorderTransactionsCommandValidator : AbstractValidator<ReorderTransactionsCommand>
{
    public ReorderTransactionsCommandValidator(IBudgetContext budgetContext)
    {
        RuleFor(command => command.BudgetId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithErrorCode(ErrorCodes.BudgetIdRequired)
            .MustAsync(budgetContext.ExistsAsync)
                .WithErrorCode(ErrorCodes.BudgetNotExists)
            .CustomAsync(async (id, context, cancellationToken) =>
                (await budgetContext.IsEditableAsync(id, cancellationToken)).GetBudgetEditableStatusError(context))
            .DependentRules(() =>
            {
                RuleFor(command => command.TransactionsIds)
                    .Cascade(CascadeMode.Stop)
                    .NotEmpty()
                        .WithErrorCode(ErrorCodes.TransactionOrderInvalid)
                    .MustAsync(async (command, ids, cancellationToken) =>
                    {
                        var budget = await budgetContext.GetRequiredAsync(command.BudgetId, cancellationToken);
                        var categoryIds = budget.Transactions.Where(transaction => transaction.CategoryId == command.CategoryId)
                            .Select(transaction => transaction.Id).ToHashSet();
                        return categoryIds.Count == ids.Count && categoryIds.SetEquals(ids);
                    })
                        .WithErrorCode(ErrorCodes.TransactionOrderInvalid)
                        .WithMessage("The order must contain each transaction in the category exactly once.");
            });
    }
}
