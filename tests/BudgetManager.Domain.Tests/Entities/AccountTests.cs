using BudgetManager.Domain.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Exceptions;
using BudgetManager.Domain.ValueObjects;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class AccountTests
{
    [Fact]
    public void Create_RejectsBlankName()
        => Assert.Throws<ArgumentException>("name", () => Account.Create("  ", Guid.NewGuid(), ValidIban));

    [Fact]
    public void Rename_RejectsBlankNameAndPreservesOriginal()
    {
        var entity = Account.Create("Original", Guid.NewGuid(), ValidIban);

        Assert.Throws<ArgumentException>("name", () => entity.Rename("  "));

        Assert.Equal("Original", entity.Name);
    }

    [Fact]
    public void Create_RequiresIban()
        => Assert.Throws<ArgumentNullException>("iban", () => Account.Create("Checking", Guid.NewGuid(), null!));

    [Fact]
    public void Create_WithoutBank_RejectsOtherwiseValidAccount()
        => GuardAssert.Empty("bankId", () => Account.Create("Checking", Guid.Empty, ValidIban));

    [Fact]
    public void SetSavingsAccount_WhenClosed_RejectsChange()
    {
        var account = Account.Create("Savings", Guid.NewGuid(), ValidIban, isSavingsAccount: true);
        account.Close();

        Assert.Throws<AccountClosedException>(() => account.SetSavingsAccount(false));
        Assert.True(account.IsSavingsAccount);
    }

    private static readonly Iban ValidIban = Iban.Create("FR7630006000011234567890189");

    [Fact]
    public void Create_WithValidValues_TrimsNameAndInitializesOpenAccount()
    {
        var bankId = Guid.NewGuid();

        var account = Account.Create("  Compte courant  ", bankId, ValidIban);

        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.Equal("Compte courant", account.Name);
        Assert.Equal(bankId, account.BankId);
        Assert.False(account.IsClosed);
        Assert.False(account.IsSavingsAccount);
    }

    [Fact]
    public void ClosedAccount_CannotBeRenamedOrClosedAgain()
    {
        var account = Account.Create("Compte", Guid.NewGuid(), ValidIban);
        account.Close();

        Assert.Throws<AccountClosedException>(() => account.Rename("Nouveau nom"));
        Assert.Throws<AccountAlreadyClosedException>(account.Close);
    }

    [Fact]
    public void Create_WhenNameHasMaximumLength_CreatesAccount()
    {
        // Arrange

        var name = new string(
            'A',
            StringPropertyLengths.NameLength);

        var bankId = Guid.NewGuid();

        // Act

        var account = Account.Create(
            name,
            bankId,
            ValidIban);

        // Assert

        Assert.Equal(
            name,
            account.Name);
    }

    [Fact]
    public void Create_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var name = new string(
            'A',
            StringPropertyLengths.NameLength + 1);

        var bankId = Guid.NewGuid();

        // Act

        var action = () => Account.Create(
            name,
            bankId,
            ValidIban);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }

    [Fact]
    public void Rename_WhenNameHasMaximumLength_RenamesAccount()
    {
        // Arrange

        var account = Account.Create(
            "Compte",
            Guid.NewGuid(),
            ValidIban);

        var name = new string(
            'A',
            StringPropertyLengths.NameLength);

        // Act

        account.Rename(name);

        // Assert

        Assert.Equal(
            name,
            account.Name);
    }

    [Fact]
    public void Rename_WhenNameExceedsMaximumLength_Throws()
    {
        // Arrange

        var account = Account.Create(
            "Compte",
            Guid.NewGuid(),
            ValidIban);

        var name = new string(
            'A',
            StringPropertyLengths.NameLength + 1);

        // Act

        var action = () =>
            account.Rename(name);

        // Assert

        var exception = Assert.Throws<ArgumentException>("name", action);
        Assert.Contains($"{StringPropertyLengths.NameLength}", exception.Message);
    }
}
