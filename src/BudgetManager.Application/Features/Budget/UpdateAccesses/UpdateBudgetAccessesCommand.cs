using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Common;
using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Features.Budget.UpdateAccesses;

public sealed record BudgetAccessUpdate(Guid UserId, Permission Permissions);

public sealed record UpdateBudgetAccessesCommand(Guid BudgetId, IReadOnlyCollection<BudgetAccessUpdate> Accesses) : ICommand, IAuthorizedRequest
{
    public byte[] RowVersion { get; init; } = [];

    public IReadOnlyCollection<string> RequiredRoles => ApplicationRoles.All;
}
