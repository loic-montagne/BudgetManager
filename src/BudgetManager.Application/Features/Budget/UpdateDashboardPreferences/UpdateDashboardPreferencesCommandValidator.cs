using BudgetManager.Application.Features.Budget.Dashboard;
using FluentValidation;

namespace BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;

public sealed class UpdateDashboardPreferencesCommandValidator : AbstractValidator<UpdateDashboardPreferencesCommand>
{
    public UpdateDashboardPreferencesCommandValidator()
    {
        RuleFor(x => x.Cards)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(cards => cards.All(card => card is not null))
            .Must(cards => cards.DistinctBy(card => card.BudgetId).Count() == cards.Count)
            .ForEach(rule => rule.ChildRules(card =>
            {
                card.RuleFor(x => x.BudgetId).NotEmpty();
                card.RuleFor(x => x.VisibleWidgets).Must(value => (value & ~DashboardWidget.All) == 0);
                card.RuleFor(x => x.RowVersion).Must(version => version is null or { Length: 8 });
            }));
    }
}
