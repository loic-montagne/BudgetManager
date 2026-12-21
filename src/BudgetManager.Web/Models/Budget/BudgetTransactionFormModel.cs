using BudgetManager.Application.Features.Account.GetAll;
using BudgetManager.Domain.Enums;
using BudgetManager.Web.Models.Common;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BudgetManager.Web.Models.Budget;

public sealed class BudgetTransactionFormModel : AuditableFormModel
{
    public Guid BudgetId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? TransactionId { get; set; }
    public Guid AccountId { get; set; }
    public string? Name { get; set; }
    public TransactionType Type { get; set; }
    public string? Amount { get; set; }
    public PaymentMethod? Method { get; set; }
    public Guid? TransferAccountId { get; set; }
    [BindNever]
    public string CategoryName { get; init; } = string.Empty;
    [BindNever]
    public string AccountLabel { get; init; } = string.Empty;
    [BindNever]
    public string? TransferAccountLabel { get; init; }
    [BindNever]
    public bool IsReadOnly { get; init; }
    [BindNever]
    public IReadOnlyList<AccountDto> Accounts { get; init; } = [];
}
