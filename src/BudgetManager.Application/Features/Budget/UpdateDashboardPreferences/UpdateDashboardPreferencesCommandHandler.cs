using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Abstractions.Persistence;
using MediatR;

namespace BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;

public sealed class UpdateDashboardPreferencesCommandHandler(IDashboardPreferencesRepository repository, ICurrentUser user)
    : IRequestHandler<UpdateDashboardPreferencesCommand, IReadOnlyDictionary<Guid, byte[]>>
{
    public Task<IReadOnlyDictionary<Guid, byte[]>> Handle(UpdateDashboardPreferencesCommand request, CancellationToken cancellationToken)
    {
        return repository.SaveAsync(user.RequiredUserId, request.Cards, cancellationToken);
    }
}
