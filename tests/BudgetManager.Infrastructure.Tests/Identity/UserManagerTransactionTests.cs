using System.Data;
using BudgetManager.Application.Common;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Domain.Entities;
using BudgetManager.Domain.Enums;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;
using InfrastructureUserManager = BudgetManager.Infrastructure.Identity.UserManager;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class UserManagerTransactionTests
{
    private const string Email = "alex@example.test";
    private const string Password = "temporary-password";
    private const string ActivationToken = "activation-token";
    private const string NewEmail = "new-address@example.test";
    private const string ChangeToken = "email-change-token";
    private static readonly UserProfileData Profile = new("Martin", "Alex", "+33612345678", "fr-FR", "dark");
    private static readonly DateTimeOffset SentOn = new(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateAsync_CommitsTheUserWithRolesAndOptionalPicture(bool hasPicture)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var manager = new InfrastructureUserManager(context, users, null!);
        var roles = new[] { ApplicationRoles.Administrator, ApplicationRoles.User };
        UserProfilePicture? picture = hasPicture ? new([15, 23], "image/webp") : null;
        ApplicationUser? created = null;
        users.CreateAsync(Arg.Do<ApplicationUser>(user => created = user), Password).Returns(IdentityResult.Success);
        users.AddToRolesAsync(Arg.Any<ApplicationUser>(), Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        var token = TestContext.Current.CancellationToken;

        var id = await manager.CreateAsync(Email, Profile, picture, Password, roles, token);

        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(id, created.Id);
        Assert.Equal((Email, Email, Profile.FirstName, Profile.LastName, Profile.PhoneNumberE164, Profile.PreferredCulture, Profile.PreferredTheme),
            (created.Email, created.UserName, created.FirstName, created.LastName, created.PhoneNumber, created.PreferredCulture, created.PreferredTheme));
        Received.InOrder(() =>
        {
            _ = users.CreateAsync(created, Password);
            _ = users.AddToRolesAsync(created, Arg.Is<IEnumerable<string>>(actual => actual.SequenceEqual(roles)));
        });
        if (picture is null)
        {
            Assert.Empty(saves.Calls);
        }
        else
        {
            var save = Assert.Single(saves.Calls);
            Assert.True(save.IsInTransaction);
            Assert.Equal(token, save.CancellationToken);
            var entry = Assert.Single(save.Entries);
            var savedPicture = Assert.IsType<ApplicationUserProfilePicture>(entry.Entity);
            Assert.Equal(EntityState.Added, entry.State);
            Assert.Equal(id, savedPicture.UserId);
            Assert.Equal(picture.Content, savedPicture.Content);
            Assert.Equal(picture.ContentType, savedPicture.ContentType);
        }
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateAsync_WhenIdentityRejectsTheUserOrRoles_RollsBack(bool rejectCreation)
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var manager = new InfrastructureUserManager(context, users, null!);
        users.CreateAsync(Arg.Any<ApplicationUser>(), Password).Returns(rejectCreation ? Rejected() : IdentityResult.Success);
        users.AddToRolesAsync(Arg.Any<ApplicationUser>(), Arg.Any<IEnumerable<string>>()).Returns(Rejected());

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.CreateAsync(
            Email, Profile, new UserProfilePicture([15, 23], "image/webp"), Password,
            [ApplicationRoles.Administrator, ApplicationRoles.User], TestContext.Current.CancellationToken));

        Assert.Contains(rejectCreation ? "create user" : "affect role(s)", error.InnerException?.Message);
        if (rejectCreation)
        {
            Assert.Empty(saves.Calls);
            await users.DidNotReceive().AddToRolesAsync(Arg.Any<ApplicationUser>(), Arg.Any<IEnumerable<string>>());
        }
        else
        {
            Assert.Contains($"{ApplicationRoles.Administrator}, {ApplicationRoles.User}", error.InnerException?.Message);
            Assert.True(Assert.Single(saves.Calls).IsInTransaction);
        }
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Fact]
    public async Task ActivateAsync_ReplacesTheTemporaryPasswordAndClearsActivationDatesBeforeCommit()
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        context.Attach(user);
        users.ConfirmEmailAsync(user, ActivationToken).Returns(IdentityResult.Success);
        users.RemovePasswordAsync(user).Returns(IdentityResult.Success);
        users.AddPasswordAsync(user, Password).Returns(IdentityResult.Success);
        var manager = new InfrastructureUserManager(context, users, null!);

        await manager.ActivateAsync(user.Id, ActivationToken, Password, TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _ = users.ConfirmEmailAsync(user, ActivationToken);
            _ = users.RemovePasswordAsync(user);
            _ = users.AddPasswordAsync(user, Password);
        });
        Assert.Null(user.ActivationEmailSentOn);
        Assert.Null(user.ActivationEmailExpiresOn);
        var save = Assert.Single(saves.Calls);
        Assert.True(save.IsInTransaction);
        Assert.Equal((user, EntityState.Modified), Assert.Single(save.Entries));
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(nameof(UserManager<ApplicationUser>.ConfirmEmailAsync), "confirm email")]
    [InlineData(nameof(UserManager<ApplicationUser>.RemovePasswordAsync), "remove temporary password")]
    [InlineData(nameof(UserManager<ApplicationUser>.AddPasswordAsync), "save user password")]
    public async Task ActivateAsync_WhenIdentityRejectsAStep_StopsAtThatStepAndRollsBack(string rejectedStep, string message)
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        users.ConfirmEmailAsync(user, ActivationToken).Returns(ResultFor(nameof(UserManager<ApplicationUser>.ConfirmEmailAsync)));
        users.RemovePasswordAsync(user).Returns(ResultFor(nameof(UserManager<ApplicationUser>.RemovePasswordAsync)));
        users.AddPasswordAsync(user, Password).Returns(ResultFor(nameof(UserManager<ApplicationUser>.AddPasswordAsync)));
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.ActivateAsync(
            user.Id, ActivationToken, Password, TestContext.Current.CancellationToken));

        Assert.Contains(message, error.InnerException?.Message);
        Assert.Equal(rejectedStep, users.ReceivedCalls().Last().GetMethodInfo().Name);
        Assert.Equal((SentOn, SentOn.AddHours(1)), (user.ActivationEmailSentOn, user.ActivationEmailExpiresOn));
        Assert.Empty(saves.Calls);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));

        IdentityResult ResultFor(string step) => step == rejectedStep ? Rejected() : IdentityResult.Success;
    }

    [Fact]
    public async Task ConfirmEmailChangeAsync_UpdatesTheUserNameBeforeCommit()
    {
        using var users = IdentityManagerSubstitute.Create();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(transactions);
        var user = FindableUser(users);
        users.ChangeEmailAsync(user, NewEmail, ChangeToken).Returns(IdentityResult.Success);
        users.SetUserNameAsync(user, NewEmail).Returns(IdentityResult.Success);
        var manager = new InfrastructureUserManager(context, users, null!);

        await manager.ConfirmEmailChangeAsync(user.Id, NewEmail, ChangeToken, TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _ = users.ChangeEmailAsync(user, NewEmail, ChangeToken);
            _ = users.SetUserNameAsync(user, NewEmail);
        });
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmEmailChangeAsync_WhenIdentityRejectsTheEmailOrUserName_RollsBack(bool rejectEmail)
    {
        using var users = IdentityManagerSubstitute.Create();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(transactions);
        var user = FindableUser(users);
        users.ChangeEmailAsync(user, NewEmail, ChangeToken).Returns(rejectEmail ? Rejected() : IdentityResult.Success);
        users.SetUserNameAsync(user, NewEmail).Returns(Rejected());
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.ConfirmEmailChangeAsync(
            user.Id, NewEmail, ChangeToken, TestContext.Current.CancellationToken));

        Assert.Contains(rejectEmail ? "confirm email change" : "change user name", error.InnerException?.Message);
        await users.Received(rejectEmail ? 0 : 1).SetUserNameAsync(user, NewEmail);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateProfileAsync_PreservesTheEmailAndOnlyWritesAChangedPhoneNumber(bool changePhone)
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        user.PhoneNumber = changePhone ? "+33611223344" : Profile.PhoneNumberE164;
        context.Attach(user);
        users.SetPhoneNumberAsync(user, Profile.PhoneNumberE164).Returns(IdentityResult.Success);
        var manager = new InfrastructureUserManager(context, users, null!);

        await manager.UpdateProfileAsync(user.Id, Profile, TestContext.Current.CancellationToken);

        await users.Received(changePhone ? 1 : 0).SetPhoneNumberAsync(user, Profile.PhoneNumberE164);
        Assert.Equal((Profile.FirstName, Profile.LastName, Profile.PreferredCulture, Profile.PreferredTheme),
            (user.FirstName, user.LastName, user.PreferredCulture, user.PreferredTheme));
        Assert.Equal((Email, Email), (user.Email, user.UserName));
        Assert.True(Assert.Single(saves.Calls).IsInTransaction);
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenIdentityRejectsThePhoneNumber_RollsBackBeforeSavingTheProfile()
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        users.SetPhoneNumberAsync(user, Profile.PhoneNumberE164).Returns(Rejected());
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.UpdateProfileAsync(
            user.Id, Profile, TestContext.Current.CancellationToken));

        Assert.Contains("update phone number", error.InnerException?.Message);
        Assert.Empty(saves.Calls);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateAsync_OnlyAppliesRoleChangesInASerializableTransaction(bool changeRoles)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var user = FindableUser(users);
        user.PhoneNumber = changeRoles ? null : Profile.PhoneNumberE164;
        context.Attach(user);
        users.GetRolesAsync(user).Returns(new List<string> { ApplicationRoles.User });
        users.SetPhoneNumberAsync(user, Profile.PhoneNumberE164).Returns(IdentityResult.Success);
        users.AddToRolesAsync(user, Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        users.RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        var roles = changeRoles ? new[] { ApplicationRoles.Administrator } : ["USER"];
        var manager = new InfrastructureUserManager(context, users, null!);
        var token = TestContext.Current.CancellationToken;

        await manager.UpdateAsync(user.Id, Profile, roles, token);

        await users.Received(changeRoles ? 1 : 0).SetPhoneNumberAsync(user, Profile.PhoneNumberE164);
        if (changeRoles)
        {
            Received.InOrder(() =>
            {
                _ = users.AddToRolesAsync(user, Arg.Is<IEnumerable<string>>(actual => actual.SequenceEqual(roles)));
                _ = users.RemoveFromRolesAsync(user, Arg.Is<IEnumerable<string>>(actual => actual.SequenceEqual(new[] { ApplicationRoles.User })));
            });
        }
        else
        {
            await users.DidNotReceive().AddToRolesAsync(user, Arg.Any<IEnumerable<string>>());
            await users.DidNotReceive().RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>());
        }
        Assert.Equal((Profile.FirstName, Profile.LastName, Profile.PreferredCulture, Profile.PreferredTheme, Email),
            (user.FirstName, user.LastName, user.PreferredCulture, user.PreferredTheme, user.Email));
        Assert.Empty(commands.Calls);
        Assert.True(Assert.Single(saves.Calls).IsInTransaction);
        Assert.Equal((IsolationLevel.Serializable, token), Assert.Single(transactions.Starts));
        Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateAsync_WhenRemovingAnAdministrator_RequiresAnotherActivatedAdministrator(bool anotherAdministrator)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        AddAdministratorLookup(commands, userIsActivatedAdministrator: true, anotherAdministrator);
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var user = FindableUser(users);
        user.PhoneNumber = Profile.PhoneNumberE164;
        context.Attach(user);
        users.GetRolesAsync(user).Returns(new List<string> { ApplicationRoles.User, "ADMINISTRATOR" });
        users.RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        var manager = new InfrastructureUserManager(context, users, null!);

        var update = () => manager.UpdateAsync(user.Id, Profile, [ApplicationRoles.User], TestContext.Current.CancellationToken);

        if (anotherAdministrator)
        {
            await update();
            await users.Received(1).RemoveFromRolesAsync(user,
                Arg.Is<IEnumerable<string>>(actual => actual.SequenceEqual(new[] { "ADMINISTRATOR" })));
            Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
        }
        else
        {
            var error = await Assert.ThrowsAsync<BadRequestException>(update);
            AssertLastAdministratorError(error);
            await users.DidNotReceive().RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>());
            Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
        }
        await users.DidNotReceive().AddToRolesAsync(user, Arg.Any<IEnumerable<string>>());
        Assert.Equal(3, commands.Calls.Count);
        Assert.True(Assert.Single(saves.Calls).IsInTransaction);
    }

    [Theory]
    [InlineData(true, "affect new role(s)")]
    [InlineData(false, "remove older role(s)")]
    public async Task UpdateAsync_WhenIdentityRejectsARoleChange_RollsBack(bool rejectAddition, string message)
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        user.PhoneNumber = Profile.PhoneNumberE164;
        users.GetRolesAsync(user).Returns(new List<string> { ApplicationRoles.User });
        users.AddToRolesAsync(user, Arg.Any<IEnumerable<string>>()).Returns(rejectAddition ? Rejected() : IdentityResult.Success);
        users.RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>()).Returns(Rejected());
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.UpdateAsync(
            user.Id, Profile, [ApplicationRoles.Administrator], TestContext.Current.CancellationToken));

        Assert.Contains(message, error.InnerException?.Message);
        await users.Received(rejectAddition ? 0 : 1).RemoveFromRolesAsync(user, Arg.Any<IEnumerable<string>>());
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Fact]
    public async Task UpdateAsync_WhenIdentityRejectsThePhoneNumber_DoesNotSaveOrApplyRoles()
    {
        using var users = IdentityManagerSubstitute.Create();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(saves, transactions);
        var user = FindableUser(users);
        users.SetPhoneNumberAsync(user, Profile.PhoneNumberE164).Returns(Rejected());
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<UpdateException>(() => manager.UpdateAsync(
            user.Id, Profile, [ApplicationRoles.User], TestContext.Current.CancellationToken));

        Assert.Contains($"update phone number of user {Email}", error.InnerException?.Message);
        Assert.Empty(saves.Calls);
        await users.DidNotReceive().GetRolesAsync(user);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(nameof(InfrastructureUserManager.CreateAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateProfileAsync))]
    [InlineData(nameof(InfrastructureUserManager.UpdateProfilePictureAsync))]
    public async Task Writes_WithMissingProfileData_StopBeforeStartingATransactionOrLookingUpTheUser(string operation)
    {
        using var users = IdentityManagerSubstitute.Create();
        var transactions = new InterceptedTransactions();
        await using var context = new InterceptedQueries().CreateContext(transactions);
        var manager = new InfrastructureUserManager(context, users, null!);
        var id = Guid.NewGuid();
        var token = TestContext.Current.CancellationToken;
        Func<Task> write = operation switch
        {
            nameof(InfrastructureUserManager.CreateAsync) => () => manager.CreateAsync(Email, null!, null, Password, [], token),
            nameof(InfrastructureUserManager.UpdateAsync) => () => manager.UpdateAsync(id, null!, [], token),
            nameof(InfrastructureUserManager.UpdateProfileAsync) => () => manager.UpdateProfileAsync(id, null!, token),
            nameof(InfrastructureUserManager.UpdateProfilePictureAsync) => () => manager.UpdateProfilePictureAsync(id, null!, token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        await Assert.ThrowsAsync<ArgumentNullException>(
            operation == nameof(InfrastructureUserManager.UpdateProfilePictureAsync) ? "picture" : "data", write);

        Assert.Empty(transactions.Starts);
        Assert.Empty(users.ReceivedCalls());
    }

    [Fact]
    public async Task DeleteAsync_WhenTheUserIsTheLastActivatedAdministrator_StopsBeforeDeletingAnything()
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        AddAdministratorLookup(commands, userIsActivatedAdministrator: true, anotherAdministrator: false);
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var user = FindableUser(users);
        var manager = new InfrastructureUserManager(context, users, null!);

        var error = await Assert.ThrowsAsync<BadRequestException>(() =>
            manager.DeleteAsync(user.Id, TestContext.Current.CancellationToken));

        AssertLastAdministratorError(error);
        await users.DidNotReceive().DeleteAsync(user);
        Assert.Empty(saves.Calls);
        Assert.Equal(3, commands.Calls.Count);
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeleteAsync_RemovesOnlyNonOwnerAccessesAndRollsBackIfIdentityRejectsTheDeletion(bool rejectDeletion)
    {
        using var users = IdentityManagerSubstitute.Create();
        var user = FindableUser(users);
        var budgetId = Guid.NewGuid();
        var commands = new InterceptedQueries();
        AddAdministratorLookup(commands, userIsActivatedAdministrator: false);
        commands.AddRows(BudgetAccessRows(user.Id, budgetId));
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        users.DeleteAsync(user).Returns(rejectDeletion ? Rejected() : IdentityResult.Success);
        var manager = new InfrastructureUserManager(context, users, null!);
        var token = TestContext.Current.CancellationToken;

        if (rejectDeletion)
        {
            var error = await Assert.ThrowsAsync<UpdateException>(() => manager.DeleteAsync(user.Id, token));
            Assert.Contains("delete user", error.InnerException?.Message);
            Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
        }
        else
        {
            await manager.DeleteAsync(user.Id, token);
            Assert.Equal((1, 0), (transactions.Commits, transactions.Rollbacks));
        }

        await users.Received(1).DeleteAsync(user);
        Assert.Equal((IsolationLevel.Serializable, token), Assert.Single(transactions.Starts));
        Assert.Equal(3, commands.Calls.Count);
        var accessQuery = commands.Calls[2];
        Assert.True(accessQuery.IsInTransaction);
        Assert.Matches(@"WHERE \[\w+\]\.\[UserId\] = @\w+ AND \[\w+\]\.\[IsOwner\] = CAST\(0 AS bit\)", accessQuery.Sql);
        Assert.Contains(user.Id, accessQuery.Parameters.Values);
        var save = Assert.Single(saves.Calls);
        Assert.True(save.IsInTransaction);
        var entry = Assert.Single(save.Entries);
        var access = Assert.IsType<BudgetAccess>(entry.Entity);
        Assert.Equal((user.Id, budgetId, EntityState.Deleted), (access.UserId, access.BudgetId, entry.State));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UserAdministration_WhenTheUserIsMissing_RollsBackBeforeWriting(bool delete)
    {
        using var users = IdentityManagerSubstitute.Create();
        var commands = new InterceptedQueries();
        var saves = new InterceptedSaves();
        var transactions = new InterceptedTransactions();
        await using var context = commands.CreateContext(saves, transactions);
        var id = Guid.NewGuid();
        users.FindByIdAsync(id.ToString()).Returns((ApplicationUser?)null);
        var manager = new InfrastructureUserManager(context, users, null!);
        var token = TestContext.Current.CancellationToken;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => delete
            ? manager.DeleteAsync(id, token)
            : manager.UpdateAsync(id, Profile, [ApplicationRoles.User], token));

        Assert.Contains(id.ToString(), error.Message);
        Assert.Empty(commands.Calls);
        Assert.Empty(saves.Calls);
        Assert.Equal((IsolationLevel.Serializable, token), Assert.Single(transactions.Starts));
        Assert.Equal((0, 1), (transactions.Commits, transactions.Rollbacks));
    }

    private static void AddAdministratorLookup(InterceptedQueries commands,
        bool userIsActivatedAdministrator, bool anotherAdministrator = false)
    {
        commands.AddScalar(Guid.NewGuid());
        commands.AddScalar(userIsActivatedAdministrator);
        if (userIsActivatedAdministrator)
            commands.AddScalar(anotherAdministrator);
    }

    private static DataTable BudgetAccessRows(Guid userId, Guid budgetId)
    {
        var rows = new DataTable();
        rows.Columns.Add("UserId", typeof(Guid));
        rows.Columns.Add("BudgetId", typeof(Guid));
        rows.Columns.Add("CreatedBy", typeof(Guid));
        rows.Columns.Add("CreatedOn", typeof(DateTimeOffset));
        rows.Columns.Add("IsOwner", typeof(bool));
        rows.Columns.Add("IsFollowed", typeof(bool));
        rows.Columns.Add("Permissions", typeof(int));
        rows.Columns.Add("UpdatedBy", typeof(Guid));
        rows.Columns.Add("UpdatedOn", typeof(DateTimeOffset));
        rows.Rows.Add(userId, budgetId, userId, SentOn, false, false, (int)Permission.View, userId, SentOn);
        return rows;
    }

    private static void AssertLastAdministratorError(BadRequestException error)
    {
        var validationError = Assert.Single(error.ValidationErrors);
        Assert.Equal(ErrorCodes.UserIsLastActivatedAdministrator, validationError.ErrorCode);
        Assert.Contains("last activated administrator", validationError.ErrorMessage);
        Assert.Empty(validationError.PropertyName);
        Assert.Equal("Request is invalid.", error.Message);
    }

    private static ApplicationUser FindableUser(UserManager<ApplicationUser> users)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), Email = Email, UserName = Email,
            ActivationEmailSentOn = SentOn, ActivationEmailExpiresOn = SentOn.AddHours(1)
        };
        users.FindByIdAsync(user.Id.ToString()).Returns(user);
        return user;
    }

    private static IdentityResult Rejected() => IdentityResult.Failed(new IdentityError
    {
        Code = "Rejected", Description = "The Identity store rejected the operation."
    });
}
