using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using Xunit;

namespace BudgetManager.Domain.Tests.Entities;

public sealed class BudgetAccessTests
{
    private const Permission Unknown = (Permission)(1 << 8);

    [Theory]
    [InlineData(Permission.None)]
    [InlineData(Unknown)]
    [InlineData(Permission.View | Unknown)]
    public void Create_MemberRequiresValidNonEmptyPermissions(Permission permissions)
    {
        Assert.Throws<ArgumentException>("permissions", () =>
            BudgetAccess.Create(Guid.NewGuid(), Guid.NewGuid(), false, permissions));
    }

    [Theory]
    [InlineData(Permission.None)]
    [InlineData(Unknown)]
    [InlineData(Permission.View | Unknown)]
    public void Owner_ImplicitRightsDoNotBypassPermissionMaskValidation(Permission permissions)
    {
        var owner = BudgetAccess.Create(Guid.NewGuid(), Guid.NewGuid(), true, Permission.None);

        Assert.Throws<ArgumentException>("permissions", () => owner.HasAnyPermission(permissions));
        Assert.Throws<ArgumentException>("permissions", () => owner.HasAllPermissions(permissions));
    }

    [Fact]
    public void SetPermissions_UnknownFlagCannotReplaceExistingRights()
    {
        var member = BudgetAccess.Create(Guid.NewGuid(), Guid.NewGuid(), false, Permission.View);

        Assert.Throws<ArgumentException>("permissions", () => member.SetPermissions(Permission.Edit | Unknown));

        Assert.Equal([Permission.View], member.GetPermissions());
    }

    [Theory]
    [InlineData(Permission.None, "None")]
    [InlineData(Permission.View | Permission.Edit, "single")]
    public void Grant_RequiresOnePermissionAndPreservesCurrentRights(Permission permission, string diagnostic)
    {
        var member = BudgetAccess.Create(Guid.NewGuid(), Guid.NewGuid(), false, Permission.View);

        var error = Assert.Throws<ArgumentException>("permission", () => member.Grant(permission));
        Assert.Contains(diagnostic, error.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal([Permission.View], member.GetPermissions());
    }

    [Theory]
    [InlineData(Permission.None, "None")]
    [InlineData(Permission.View | Permission.Edit, "single")]
    public void Revoke_RequiresOnePermissionAndPreservesCurrentRights(Permission permission, string diagnostic)
    {
        var member = BudgetAccess.Create(Guid.NewGuid(), Guid.NewGuid(), false, Permission.View | Permission.Edit);

        var error = Assert.Throws<ArgumentException>("permission", () => member.Revoke(permission));
        Assert.Contains(diagnostic, error.Message, StringComparison.OrdinalIgnoreCase);

        Assert.True(member.HasAllPermissions(Permission.View | Permission.Edit));
    }
}
