namespace BudgetManager.Web.Models.Budget;

public sealed class BudgetTransferOwnershipFormModel
{
    public byte[] RowVersion { get; set; } = [];
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<BudgetTransferOwnershipMemberModel> Members { get; set; } = [];
}

public sealed class BudgetTransferOwnershipMemberModel
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}
