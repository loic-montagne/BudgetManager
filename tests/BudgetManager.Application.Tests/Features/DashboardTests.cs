using BudgetManager.Application.Abstractions.Persistence;
using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Application.Features.Budget.GetAll;
using BudgetManager.Domain.Enums;
using NSubstitute;
using Xunit;

namespace BudgetManager.Application.Tests;

public sealed class DashboardTests
{
    private readonly BudgetDto _budget = new(Guid.NewGuid(), "Forecast", false, true);
    private readonly SavingsAccount _savings = new(Guid.NewGuid(), "Savings");
    private readonly SavingsAccount _other = new(Guid.NewGuid(), "Other");
    private readonly Guid _category = Guid.NewGuid();

    [Theory]
    [InlineData(TransactionType.Expense, -500, 500)]
    [InlineData(TransactionType.Transfer, 0, 0)]
    public void Deposit_RespectsTransactionTypeAndExcludesSavingsFromConsumption(
        TransactionType type, int balance, int expenses)
    {
        var summary = new BudgetSummary(_budget,
            [new(_budget.Id, _category, "Saving", "Deposit", type, 500, null, _savings, true)]);

        Assert.Equal(balance, summary.Balance);
        Assert.Equal(expenses, summary.Expenses);
        Assert.Equal(500, summary.NetSavings);
        Assert.Empty(summary.LargestExpenses);
        Assert.Empty(summary.Spending);
    }

    [Fact]
    public void Savings_IncludeGiftsAndDirectExpensesAndNeutralizeInternalMovements()
    {
        var summary = new BudgetSummary(_budget, [
            new(_budget.Id, _category, "Gift", "Gift", TransactionType.Income, 300, _savings, null, false),
            new(_budget.Id, _category, "Gift", "Purchase", TransactionType.Expense, 50, _savings, null, false),
            new(_budget.Id, _category, "Gift", "Withdrawal", TransactionType.Transfer, 80, _savings, null, true),
            new(_budget.Id, _category, "Gift", "Internal", TransactionType.Transfer, 200, _savings, _other, true),
            new(_budget.Id, _category, "Gift", "Checking", TransactionType.Transfer, 900, null, null, true)
        ]);

        Assert.Equal(300, summary.Deposits);
        Assert.Equal(130, summary.Withdrawals);
        Assert.Equal(170, summary.NetSavings);
        Assert.Equal(250, summary.Balance);
        Assert.Equal(200, summary.Savings.Single(x => x.Id == _other.Id).Amount);
        Assert.Equal(-30, summary.Savings.Single(x => x.Id == _savings.Id).Amount);
        Assert.Equal(300, Assert.Single(summary.IncomeSources).Amount);
        Assert.Equal(50, Assert.Single(summary.Spending).Amount);
    }

    [Fact]
    public void Summary_GroupsCategoriesAndUsesNameToBreakAmountTies()
    {
        var firstCategory = Guid.NewGuid();
        var secondCategory = Guid.NewGuid();
        var summary = new BudgetSummary(_budget, [
            new(_budget.Id, firstCategory, "Zed", "Zulu", TransactionType.Expense, 50, null, null, false),
            new(_budget.Id, firstCategory, "Zed", "Alpha", TransactionType.Expense, 50, null, null, false),
            new(_budget.Id, secondCategory, "Able", "Beta", TransactionType.Expense, 100, null, null, false),
            new(_budget.Id, secondCategory, "Able", "Income B", TransactionType.Income, 20, null, null, false),
            new(_budget.Id, secondCategory, "Able", "Income A", TransactionType.Income, 20, null, null, false)
        ]);

        Assert.Equal(["Beta", "Alpha", "Zulu"], summary.LargestExpenses.Select(x => x.Name));
        Assert.Equal(["Able", "Zed"], summary.Spending.Select(x => x.Name));
        Assert.Equal(["Able"], summary.IncomeSources.Select(x => x.Name));
        Assert.Equal(40, Assert.Single(summary.IncomeSources).Amount);
    }

    [Fact]
    public void Summary_DirectIncomeToSavingsCountsAsDepositAndUsesAccountAsDestination()
    {
        var summary = new BudgetSummary(_budget, [
            new(_budget.Id, _category, "Gift", "Gift", TransactionType.Income, 125, _savings, null, false)
        ]);

        Assert.Equal(125, summary.Deposits);
        Assert.Equal(0, summary.Withdrawals);
        Assert.Equal(125, Assert.Single(summary.Savings).Amount);
        Assert.Equal(1, summary.Count);
    }

    [Fact]
    public async Task Dashboard_PreservesEmptyBudgetsAndSeparatesScenarios()
    {
        var queries = Substitute.For<IBudgetQueries>();
        var id = Guid.NewGuid();
        var token = TestContext.Current.CancellationToken;
        var empty = new BudgetDto(Guid.NewGuid(), "Empty", true, true);
        var hidden = new BudgetDto(Guid.NewGuid(), "Hidden", false);
        queries.GetAllAsync(id, Permission.View, token).Returns(new[] { _budget, empty, hidden });
        queries.GetFollowedTransactionsAsync(id, token).Returns(Enumerable.Range(1, 6)
            .Select(i => new ForecastItem(_budget.Id, _category, "Living", $"Bill {i}", TransactionType.Expense,
                i, null, null, false)).ToList());
        var result = await new GetDashboardQueryHandler(queries, new TestCurrentUser(true, id))
            .Handle(new GetDashboardQuery(), token);

        Assert.Equal(2, result.Budgets.Count);
        Assert.Equal(-21, result.Budgets[0].Balance);
        Assert.Equal(21, Assert.Single(result.Budgets[0].Spending).Amount);
        Assert.Equal([6m, 5m, 4m, 3m, 2m], result.Budgets[0].LargestExpenses.Select(x => x.Amount));
        Assert.Equal(0, result.Budgets[1].Count);
        Assert.Equal(0, result.Budgets[1].Balance);
        Assert.Equal(id, result.UserId);
        Assert.Equal(3, result.Choices.Count);
    }

    [Fact]
    public async Task WithoutFollowedBudgets_SkipsTransactionQuery()
    {
        var queries = Substitute.For<IBudgetQueries>();
        var handler = new GetDashboardQueryHandler(queries, new TestCurrentUser(true, Guid.NewGuid()));
        var dashboard = await handler.Handle(new GetDashboardQuery(), TestContext.Current.CancellationToken);
        Assert.Empty(dashboard.Budgets);
        await queries.DidNotReceiveWithAnyArgs().GetFollowedTransactionsAsync(default, TestContext.Current.CancellationToken);
    }
}
