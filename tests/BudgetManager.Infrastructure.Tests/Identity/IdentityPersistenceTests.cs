using System.Data;
using BudgetManager.Application.Common;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class IdentityPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RoleExists_ReturnsTheIdentityResultForTheRequestedRole(bool exists)
    {
        using var roles = IdentityManagerSubstitute.CreateRoleManager();
        roles.RoleExistsAsync(ApplicationRoles.Administrator).Returns(exists);
        await using var context = new InterceptedQueries().CreateContext();
        var manager = new UserManager(context, null!, roles);

        Assert.Equal(exists, await manager.RoleExistsAsync(ApplicationRoles.Administrator, TestContext.Current.CancellationToken));
        await roles.Received(1).RoleExistsAsync(ApplicationRoles.Administrator);
    }

    [Theory]
    [InlineData(nameof(UserManager.ExistsAsync), "AspNetUsers", @"\[Id\] = @\w+")]
    [InlineData(nameof(UserManager.ProfilePictureExistsAsync), "UserProfilePictures", @"\[UserId\] = @\w+")]
    [InlineData(nameof(UserManager.EmailIsCurrentAsync), "AspNetUsers", @"\[Id\] = @\w+ AND \[\w+\]\.\[Email\] = @\w+")]
    [InlineData(nameof(UserManager.IsBudgetOwnerAsync), "BudgetAccesses", @"\[UserId\] = @\w+ AND \[\w+\]\.\[IsOwner\] = CAST\(1 AS bit\)")]
    public async Task IdentityLookup_RestrictsTheQueryToTheRequestedUser(string method, string table, string predicate)
    {
        const string email = "current@example.test";
        var id = Guid.NewGuid();
        var commands = new InterceptedQueries();
        commands.AddScalar(true);
        commands.AddScalar(false);
        await using var context = commands.CreateContext();
        var manager = new UserManager(context, null!, null!);
        var token = TestContext.Current.CancellationToken;

        Assert.True(await Lookup());
        Assert.False(await Lookup());

        Assert.Equal(2, commands.Calls.Count);
        Assert.All(commands.Calls, command =>
        {
            Assert.Contains($"FROM [{table}]", command.Sql);
            Assert.Matches(predicate, command.Sql);
            Assert.Contains(id, command.Parameters.Values);
            if (method == nameof(UserManager.EmailIsCurrentAsync))
                Assert.Contains(email, command.Parameters.Values);
        });

        Task<bool> Lookup() => method switch
        {
            nameof(UserManager.ExistsAsync) => manager.ExistsAsync(id, token),
            nameof(UserManager.ProfilePictureExistsAsync) => manager.ProfilePictureExistsAsync(id, token),
            nameof(UserManager.EmailIsCurrentAsync) => manager.EmailIsCurrentAsync(id, email, token),
            nameof(UserManager.IsBudgetOwnerAsync) => manager.IsBudgetOwnerAsync(id, token),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateProfilePicture_AddsOrReplacesThePictureForTheRequestedUser(bool existingPicture)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        var saves = new InterceptedSaves();
        await using var context = commands.CreateContext(saves);
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        if (existingPicture)
            context.Attach(new ApplicationUserProfilePicture { UserId = user.Id, Content = [1], ContentType = "image/png" });
        else
            commands.AddRows(new DataTable());
        var manager = new UserManager(context, users, null!);
        var picture = new UserProfilePicture([4, 5], "image/webp");

        await manager.UpdateProfilePictureAsync(user.Id, picture, TestContext.Current.CancellationToken);

        var entry = Assert.Single(Assert.Single(saves.Calls).Entries);
        var saved = Assert.IsType<ApplicationUserProfilePicture>(entry.Entity);
        Assert.Equal(existingPicture ? EntityState.Modified : EntityState.Added, entry.State);
        Assert.Equal((user.Id, picture.ContentType), (saved.UserId, saved.ContentType));
        Assert.Equal(picture.Content, saved.Content);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteProfilePicture_DeletesTheExistingPictureOrReportsItsAbsence(bool existingPicture)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        var saves = new InterceptedSaves();
        await using var context = commands.CreateContext(saves);
        var user = new ApplicationUser { Id = Guid.NewGuid() };
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        var picture = new ApplicationUserProfilePicture { UserId = user.Id, Content = [1], ContentType = "image/png" };
        if (existingPicture)
            context.Attach(picture);
        else
            commands.AddRows(new DataTable());
        var manager = new UserManager(context, users, null!);
        var delete = () => manager.DeleteProfilePictureAsync(user.Id, TestContext.Current.CancellationToken);

        if (existingPicture)
        {
            await delete();
            Assert.Equal((picture, EntityState.Deleted), Assert.Single(Assert.Single(saves.Calls).Entries));
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(delete);
            Assert.Contains(user.Id.ToString(), error.Message);
            Assert.Empty(saves.Calls);
        }
    }
}
