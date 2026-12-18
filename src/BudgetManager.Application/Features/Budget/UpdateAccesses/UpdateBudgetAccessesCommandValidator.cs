using BudgetManager.Application.Abstractions.Contexts;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Extensions;
using FluentValidation;

namespace BudgetManager.Application.Features.Budget.UpdateAccesses;

public sealed class UpdateBudgetAccessesCommandValidator : AbstractValidator<UpdateBudgetAccessesCommand>
{
    public UpdateBudgetAccessesCommandValidator(IBudgetContext budgetContext, IUserContext userContext)
    {
        RuleFor(x => x.BudgetId)
            .NotEmpty()
                .WithMessage("BudgetId is required.")
                .WithErrorCode(ErrorCodes.BudgetIdRequired)
            .MustAsync(budgetContext.ExistsAsync)
                .WithMessage("BudgetId does not exist.")
                .WithErrorCode(ErrorCodes.BudgetNotExists)
            .MustAsync((id, cancellationToken) => budgetContext.HasCurrentUserPermissionAsync(id, Permission.Share, cancellationToken))
                .WithMessage($"Current user does not have permission '{Permission.Share}' on budget.")
                .WithErrorCode(ErrorCodes.BudgetPermissionInvalid);

        RuleFor(x => x.Accesses).NotNull();
        RuleForEach(x => x.Accesses).ChildRules(access =>
        {
            access.RuleFor(x => x.UserId)
                .NotEmpty().WithMessage("UserId is required.").WithErrorCode(ErrorCodes.BudgetUserRequired)
                .MustAsync(userContext.ExistsAsync).WithMessage("UserId must exist.").WithErrorCode(ErrorCodes.BudgetUserNotExists);
            access.RuleFor(x => x.Permissions)
                .Must(permissions => permissions.IsValid())
                    .WithMessage("Permissions must exist.")
                    .WithErrorCode(ErrorCodes.BudgetPermissionsInvalid)
                .Must(permissions => permissions == Permission.None || permissions.Includes(Permission.View))
                    .WithMessage("View permission is required for every budget access.")
                    .WithErrorCode(ErrorCodes.BudgetPermissionsInvalid)
                .MustAsync(async (access, permissions, cancellationToken) =>
                {
                    if (permissions == Permission.None)
                        return true;

                    var user = await userContext.GetAsync(access.UserId, cancellationToken);
                    return user?.EmailConfirmed == true;
                })
                    .WithMessage("User email must be confirmed to receive budget access.")
                    .WithErrorCode(ErrorCodes.UserEmailNotConfirmed);
        });
        RuleFor(x => x.Accesses)
            .Must(accesses => accesses.Select(access => access.UserId).Distinct().Count() == accesses.Count)
            .When(x => x.Accesses is not null)
            .WithMessage("Each user can only be updated once.")
            .WithErrorCode(ErrorCodes.BudgetPermissionsInvalid);
    }
}
