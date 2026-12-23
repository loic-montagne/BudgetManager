using BudgetManager.Application.Features.User.Common;
using BudgetManager.Domain.Enums;

namespace BudgetManager.Application.Features.Budget.GetById;

public sealed record BankDto(Guid Id, string Name, string Bic);
public sealed record AccountDto(Guid Id, string Name, bool IsClosed, string Iban, BankDto Bank);
public sealed record AccessDto(UserDto User, bool IsOwner, IReadOnlyList<Permission> Permissions);
public sealed record BudgetCategoryDto(Guid Id, string Name, string? Description, int Order, decimal Expenses, decimal Incomes, decimal Balance);
public sealed record TransactionDto(Guid Id, string Name, BudgetCategoryDto Category, TransactionType Type, decimal Amount, decimal SignedAmount, PaymentMethod Method, AccountDto Account, AccountDto? TransferAccount)
{
    private bool IsExternalIncomingTransfer => Method == PaymentMethod.BankTransfer && Type == TransactionType.Income && TransferAccount is null;
    public AccountDto? OriginAccount => IsExternalIncomingTransfer ? null : Account;
    public AccountDto? DestinationAccount => IsExternalIncomingTransfer ? Account : TransferAccount;
}
public sealed record BankOperationDto(PaymentMethod Method, AccountDto? OriginAccount, AccountDto? DestinationAccount, decimal SignedAmount, IReadOnlyList<string> TransactionNames);
public sealed record BudgetDto(Guid Id, string Name, bool IsLocked, decimal Expenses, decimal Incomes, decimal Balance, IReadOnlyList<AccessDto> Accesses, IReadOnlyList<BudgetCategoryDto> Categories, IReadOnlyList<TransactionDto> Transactions, bool IsCurrentUserOwner, IReadOnlyList<Permission> CurrentUserPermissions, Guid CreatedBy, string CreatedByName, DateTimeOffset CreatedOn, Guid UpdatedBy, string UpdatedByName, DateTimeOffset UpdatedOn)
{
    public bool IsFollowed { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public IReadOnlyList<BankOperationDto> BankOperations { get; init; } = [];
}
