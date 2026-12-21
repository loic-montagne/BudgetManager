using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities.Common;
using BudgetManager.Domain.Enums;
using BudgetManager.Domain.Exceptions;
using BudgetManager.Domain.Extensions;
using BudgetManager.Domain.ValueObjects;

namespace BudgetManager.Domain.Entities;

public sealed class Transaction : Entity
{
    public string Name { get; private set; } = string.Empty;
    public TransactionType Type { get; private set; }
    public UDecimal Amount { get; private set; }
    public PaymentMethod Method { get; private set; }
    public int Order { get; internal set; }

    public decimal SignedAmount => Type switch
    {
        TransactionType.Expense => -Amount.ToDecimal(),
        TransactionType.Income => Amount.ToDecimal(),
        _ => 0
    };

    public Guid BudgetId { get; private set; }
    public Budget Budget { get; private set; } = null!;
    public Guid CategoryId { get; private set; }
    public BudgetCategory Category { get; private set; } = null!;
    public Guid AccountId { get; private set; }
    public Account Account { get; private set; } = null!;
    public Guid? TransferAccountId { get; private set; }
    public Account? TransferAccount { get; private set; } = null!;

    private Transaction()
    {
    }

    private static Guid? ValidateMethod(TransactionType type, PaymentMethod method, Guid accountId, Guid? transferAccountId)
    {
        method.ThrowIfNotValid(nameof(method));

        if (type == TransactionType.Transfer)
        {
            if (method != PaymentMethod.BankTransfer)
                throw new ArgumentException("Transfers require the bank transfer payment method.", nameof(method));
            if (transferAccountId is null)
                throw new ArgumentException("Transfers require a destination account.", nameof(transferAccountId));
        }

        if (method != PaymentMethod.BankTransfer)
            return null;

        if (transferAccountId == Guid.Empty)
            throw new ArgumentException("TransferAccountId cannot be empty.", nameof(transferAccountId));

        if (accountId == transferAccountId)
            throw new CannotTransferToSameAccountException();

        return transferAccountId;
    }
    internal static Transaction Create(Guid budgetId, Guid categoryId, Guid accountId, string name, TransactionType type, UDecimal amount, PaymentMethod method, Guid? transferAccountId)
    {
        if (budgetId == Guid.Empty)
            throw new ArgumentException("BudgetId cannot be empty.", nameof(budgetId));
        if (categoryId == Guid.Empty)
            throw new ArgumentException("CategoryId cannot be empty.", nameof(categoryId));
        if (accountId == Guid.Empty)
            throw new ArgumentException("AccountId cannot be empty.", nameof(accountId));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > StringPropertyLengths.NameLength)
            throw new ArgumentException($"Name cannot be longer than {StringPropertyLengths.NameLength} characters.", nameof(name));
        type.ThrowIfNotValid(nameof(type));
        if (amount == 0)
            throw new ArgumentException("Amount must be greater than 0.", nameof(amount));
        transferAccountId = ValidateMethod(type, method, accountId, transferAccountId);

        return new Transaction
        {
            Id = Guid.NewGuid(),
            BudgetId = budgetId,
            CategoryId = categoryId,
            AccountId = accountId,
            Name = name.Trim(),
            Type = type,
            Amount = amount,
            Method = method,
            TransferAccountId = transferAccountId
        };
    }

    internal void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > StringPropertyLengths.NameLength)
            throw new ArgumentException($"Name cannot be longer than {StringPropertyLengths.NameLength} characters.", nameof(name));
        Name = name.Trim();
    }
    internal void ChangeAmount(UDecimal amount)
    {
        if (amount == 0)
            throw new ArgumentException("Amount must be greater than 0.", nameof(amount));
        Amount = amount;
    }
    internal void ChangeMethod(PaymentMethod method, Guid? transferAccountId)
    {
        transferAccountId = ValidateMethod(Type, method, AccountId, transferAccountId);
        Method = method;
        TransferAccountId = transferAccountId;
    }
}
