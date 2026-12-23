using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Features.Budget.Dashboard;

public sealed record SavingsAccount(Guid Id, string Name);
public sealed record ForecastItem(Guid BudgetId, Guid CategoryId, string Category, string Name,
    TransactionType Type, decimal Amount, SavingsAccount? Account, SavingsAccount? TransferAccount,
    bool HasDestination);
public sealed record Breakdown(Guid Id, string Name, decimal Amount);

public sealed class BudgetSummary
{
    public GetAll.BudgetDto Budget { get; }
    public int Count { get; }
    public decimal Expenses { get; }
    public decimal Incomes { get; }
    public decimal Balance => Incomes - Expenses;
    public decimal Deposits { get; }
    public decimal Withdrawals { get; }
    public decimal NetSavings => Deposits - Withdrawals;
    public IReadOnlyList<Breakdown> Savings { get; }
    public IReadOnlyList<Breakdown> Spending { get; }
    public IReadOnlyList<Breakdown> IncomeSources { get; }
    public IReadOnlyList<ForecastItem> LargestExpenses { get; }

    public BudgetSummary(GetAll.BudgetDto budget, IEnumerable<ForecastItem> transactions)
    {
        Budget = budget;
        var items = transactions.ToList();
        Count = items.Count;
        var expenses = items.Where(x => x.Type == TransactionType.Expense).ToList();
        var incomes = items.Where(x => x.Type == TransactionType.Income).ToList();
        Expenses = expenses.Sum(x => x.Amount);
        Incomes = incomes.Sum(x => x.Amount);

        // A budgeted expense paid into savings still counts in the original budget totals.
        var spending = expenses.Where(x => x.TransferAccount is null).ToList();
        Spending = ByCategory(spending);
        IncomeSources = ByCategory(incomes);
        LargestExpenses = spending.OrderByDescending(x => x.Amount).ThenBy(x => x.Name).Take(5).ToList();

        var changes = new Dictionary<SavingsAccount, decimal>();
        foreach (var item in items)
        {
            // For an external income Account is the recipient. Internal transfers always
            // run from Account to TransferAccount, independently of their budget type.
            var incoming = item.Type == TransactionType.Income && !item.HasDestination;
            var source = incoming ? null : item.Account;
            var destination = incoming ? item.Account : item.TransferAccount;
            if (source is not null)
                changes[source] = changes.GetValueOrDefault(source) - item.Amount;
            if (destination is not null)
                changes[destination] = changes.GetValueOrDefault(destination) + item.Amount;
            if (source is null && destination is not null)
                Deposits += item.Amount;
            if (source is not null && destination is null)
                Withdrawals += item.Amount;
        }

        Savings = changes.Select(x => new Breakdown(x.Key.Id, x.Key.Name, x.Value))
            .OrderByDescending(x => x.Amount).ThenBy(x => x.Name).ToList();
    }

    private static List<Breakdown> ByCategory(IEnumerable<ForecastItem> items) =>
        items.GroupBy(x => x.CategoryId)
            .Select(g => new Breakdown(g.Key, g.First().Category, g.Sum(x => x.Amount)))
            .Where(x => x.Amount > 0)
            .OrderByDescending(x => x.Amount).ThenBy(x => x.Name).ToList();
}
