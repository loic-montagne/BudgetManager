namespace BudgetManager.Application.Features.Budget.Dashboard;

[Flags]
public enum DashboardWidget
{
    None = 0,
    Spending = 1,
    Equilibrium = 2,
    Sources = 4,
    Largest = 8,
    Savings = 16,

    Default = Spending | Equilibrium,
    All = Spending | Equilibrium | Sources | Largest | Savings
}
