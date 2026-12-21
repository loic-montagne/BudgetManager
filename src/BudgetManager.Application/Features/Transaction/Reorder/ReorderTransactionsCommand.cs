using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Common;

namespace BudgetManager.Application.Features.Transaction.Reorder;

public sealed record ReorderTransactionsCommand(
    Guid BudgetId, Guid CategoryId, IReadOnlyList<Guid> TransactionsIds, IReadOnlyList<Guid> ExpectedTransactionsIds)
    : ICommand, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => ApplicationRoles.All;
}
