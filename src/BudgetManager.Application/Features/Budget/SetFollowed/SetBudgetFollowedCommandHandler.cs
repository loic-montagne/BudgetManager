using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Exceptions;
using MediatR;

namespace BudgetManager.Application.Features.Budget.SetFollowed;

public sealed class SetBudgetFollowedCommandHandler(IBudgetRepository repository, ICurrentUser currentUser)
    : IRequestHandler<SetBudgetFollowedCommand>
{
    public async Task Handle(SetBudgetFollowedCommand request, CancellationToken cancellationToken)
    {
        if (!await repository.SetFollowedAsync(request.Id, currentUser.RequiredUserId, request.IsFollowed, cancellationToken))
            throw new NotFoundException<Domain.Entities.Budget>(request.Id);
    }
}
