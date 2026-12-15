using BudgetManager.Domain.Entities.Interfaces;
using BudgetManager.Infrastructure.Extensions;
using BudgetManager.Infrastructure.Identity;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class IdentityAuditTests
{
    [Theory]
    [InlineData("user@example.test", "user@example.test")]
    [InlineData(null, "")]
    [InlineData(" ", "")]
    public void DisplayName_WithoutPersonalNames_UsesEmailThenActorId(string? email, string expected)
    {
        var user = new ApplicationUser { Email = email };
        var id = Guid.NewGuid();

        Assert.Equal(expected, user.GetDisplayName(Guid.Empty));
        Assert.Equal(expected.Length == 0 ? id.ToString() : expected, user.GetDisplayName(id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarkUpdated_WhenUpdatePredatesLastChange_PreservesActorAndTimestamp(bool picture)
    {
        IAuditable entity = picture ? new ApplicationUserProfilePicture() : new ApplicationUser();
        var actor = Guid.NewGuid();
        var created = DateTimeOffset.UnixEpoch;
        var updated = created.AddHours(2);
        Assert.Contains("has not been created", Assert.Throws<InvalidOperationException>(() => entity.MarkUpdated(created, actor)).Message);
        entity.MarkCreated(created, null);
        entity.MarkUpdated(updated, actor);

        Assert.Throws<ArgumentOutOfRangeException>(() => entity.MarkUpdated(created, Guid.NewGuid()));
        Assert.Contains("already marked as created", Assert.Throws<InvalidOperationException>(() => entity.MarkCreated(updated, actor)).Message);

        Assert.Equal(Guid.Empty, entity.CreatedBy);
        Assert.Equal(created, entity.CreatedOn);
        Assert.Equal(updated, entity.UpdatedOn);
        Assert.Equal(actor, entity.UpdatedBy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarkUpdated_WhenNoActorIsSupplied_KeepsPreviousUpdater(bool picture)
    {
        IAuditable entity = picture ? new ApplicationUserProfilePicture() : new ApplicationUser();
        var actor = Guid.NewGuid();
        var created = DateTimeOffset.UnixEpoch;
        entity.MarkCreated(created, actor);
        Assert.Equal((actor, actor), (entity.CreatedBy, entity.UpdatedBy));

        entity.MarkUpdated(created.AddHours(1), null);

        Assert.Equal(actor, entity.UpdatedBy);
        Assert.Equal(created.AddHours(1), entity.UpdatedOn);
    }
}
