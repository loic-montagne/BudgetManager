using BudgetManager.Application.Features.Account.GetAll;
using BudgetManager.Domain.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BudgetManager.Web.Models.Budget;

public sealed class CreateBudgetTransactionFormModel
{
    public Guid BudgetId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid AccountId { get; set; }
    public string? Name { get; set; }
    public TransactionType Type { get; set; }
    public string? Amount { get; set; }
    public PaymentMethod? Method { get; set; }
    public Guid? TransferAccountId { get; set; }
    [BindNever]
    public string CategoryName { get; init; } = string.Empty;
    [BindNever]
    public IReadOnlyList<AccountDto> Accounts { get; init; } = [];
}
