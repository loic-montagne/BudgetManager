using BudgetManager.Domain.Enums;

namespace BudgetManager.Web.Models.Budget;

public sealed class BudgetAccessesFormModel
{
    public byte[] RowVersion { get; set; } = [];
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid CurrentUserId { get; set; }
    public Permission CurrentUserPermissions { get; set; }
    public bool CurrentUserIsOwner { get; set; }
    public List<BudgetAccessFormModel> Accesses { get; set; } = [];
}

public sealed class BudgetAccessFormModel
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsOwner { get; set; }
    public bool CanManage { get; set; }
    public bool View { get; set; }
    public bool Edit { get; set; }
    public bool Share { get; set; }
    public bool Lock { get; set; }
}

public sealed class UpdateBudgetAccessesFormModel
{
    public Guid Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<BudgetAccessChange> Accesses { get; set; } = [];
}

public sealed class BudgetAccessChange
{
    public Guid UserId { get; set; }
    public bool IsRemoved { get; set; }
    public bool Edit { get; set; }
    public bool Share { get; set; }
    public bool Lock { get; set; }
}
