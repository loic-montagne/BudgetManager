using BudgetManager.Application.Common.Errors;
using FluentValidation;

namespace BudgetManager.Application.Features.User.FindForBudgetSharing;

public sealed class FindUserForBudgetSharingByEmailQueryValidator : AbstractValidator<FindUserForBudgetSharingByEmailQuery>
{
    public FindUserForBudgetSharingByEmailQueryValidator()
    {
        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.").WithErrorCode(ErrorCodes.UserEmailRequired)
            .EmailAddress().WithMessage("Email is invalid.").WithErrorCode(ErrorCodes.UserEmailInvalid);
    }
}
