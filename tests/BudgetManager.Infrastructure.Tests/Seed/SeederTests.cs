using BudgetManager.Application.Common;
using BudgetManager.Application.Exceptions;
using BudgetManager.Infrastructure.Configuration;
using BudgetManager.Infrastructure.Identity;
using BudgetManager.Infrastructure.Persistence.Seed;
using BudgetManager.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Seed;

public sealed class SeederTests
{
    private const string SeedEmail = "seed@example.test";
    private const string SeedPassword = "ValidPassword!123";

    [Fact]
    public async Task RoleSeeder_WhenRoleCreationFails_ThrowsWithIdentityError()
    {
        using var roleManager = IdentityManagerSubstitute.CreateRoleManager();
        roleManager.RoleExistsAsync(Arg.Any<string>()).Returns(false);
        roleManager.CreateAsync(Arg.Any<ApplicationRole>()).Returns(
            IdentityResult.Failed(new IdentityError
            {
                Code = "role_error",
                Description = "Role creation failed"
            }));

        var seeder = new RoleSeeder(
            roleManager,
            NullLogger<RoleSeeder>.Instance);

        var action = () => seeder.SeedAsync(TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(action);

        Assert.Contains("Role creation failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains(ApplicationRoles.Administrator, exception.Message);
    }

    [Fact]
    public async Task UsersSeeder_WhenRoleAssignmentFails_ThrowsWithIdentityError()
    {
        using var userManager = IdentityManagerSubstitute.Create();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "admin@example.test",
            Email = "admin@example.test",
            EmailConfirmed = true,
            FirstName = "Admin",
            LastName = "User"
        };

        userManager.FindByEmailAsync("admin@example.test").Returns(user);
        userManager
            .GetUsersInRoleAsync(ApplicationRoles.Administrator)
            .Returns(Array.Empty<ApplicationUser>());
        userManager.IsInRoleAsync(user, ApplicationRoles.Administrator).Returns(false);
        userManager.AddToRoleAsync(user, ApplicationRoles.Administrator).Returns(
            IdentityResult.Failed(new IdentityError
            {
                Code = "role_assignment_error",
                Description = "Role assignment failed"
            }));

        var options = Options.Create(
            new UsersSeedOptions
            {
                Enabled = true,
                Users = new Dictionary<string, UserSeedOptions>
                {
                    ["Admin"] = new()
                    {
                        Enabled = true,
                        Role = ApplicationRoles.Administrator,
                        Email = "admin@example.test",
                        Password = "ValidPassword!123",
                        FirstName = "Admin",
                        LastName = "User"
                    }
                }
            });

        var seeder = new UsersSeeder(
            userManager,
            options,
            NullLogger<UsersSeeder>.Instance);

        var action = () => seeder.SeedAsync(TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<UpdateException>(action);

        var innerException =
            Assert.IsType<InvalidOperationException>(
                exception.InnerException);

        Assert.Contains(
            "Role assignment failed",
            innerException.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task UsersSeeder_WhenSeedingIsDisabled_SkipsIdentity(bool usersEnabled, bool userEnabled)
    {
        using var users = IdentityManagerSubstitute.Create();
        var logger = new RecordingLogger<UsersSeeder>();
        var seeder = CreateUsersSeeder(users, ApplicationRoles.User, usersEnabled, userEnabled, logger: logger);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        Assert.Empty(users.ReceivedCalls());
        var skipped = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Debug, skipped.Level);
        Assert.Contains(usersEnabled ? "User Seed seeding is disabled" : "Users seeding is disabled", skipped.Message);
    }

    [Theory]
    [InlineData(ApplicationRoles.User, false)]
    [InlineData(ApplicationRoles.Administrator, false)]
    [InlineData(ApplicationRoles.Administrator, true)]
    public async Task UsersSeeder_CreatesConfiguredAccountUnlessAnotherActivatedAdminExists(string role, bool anotherActivatedAdmin)
    {
        using var users = IdentityManagerSubstitute.Create();
        users.FindByEmailAsync(SeedEmail).Returns((ApplicationUser?)null);
        users.GetUsersInRoleAsync(ApplicationRoles.Administrator).Returns(
            new[] { new ApplicationUser { Id = Guid.NewGuid(), EmailConfirmed = anotherActivatedAdmin } });
        users.CreateAsync(Arg.Any<ApplicationUser>(), SeedPassword).Returns(IdentityResult.Success);
        users.AddToRoleAsync(Arg.Any<ApplicationUser>(), role).Returns(IdentityResult.Success);
        var logger = new RecordingLogger<UsersSeeder>();
        var seeder = CreateUsersSeeder(users, role, logger: logger);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        if (anotherActivatedAdmin)
        {
            await users.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            await users.DidNotReceive().AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
            Assert.Contains("Another activated administrator already exists", Assert.Single(logger.Entries).Message);
            return;
        }

        await users.Received(1).CreateAsync(Arg.Is<ApplicationUser>(user =>
            user.Email == SeedEmail && user.UserName == SeedEmail && user.EmailConfirmed &&
            user.FirstName == "Seed" && user.LastName == "User"), SeedPassword);
        await users.Received(1).AddToRoleAsync(Arg.Is<ApplicationUser>(user => user.Email == SeedEmail), role);
        Assert.Collection(logger.Entries,
            creating => Assert.Contains("Creating user Seed", creating.Message),
            created => Assert.Contains("User Seed created", created.Message),
            beforeRole => Assert.Contains($"{role} role is not assigned to user Seed", beforeRole.Message),
            afterRole => Assert.Contains($"{role} role has been assigned to user Seed", afterRole.Message));
        if (role == ApplicationRoles.User)
            await users.DidNotReceive().GetUsersInRoleAsync(Arg.Any<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UsersSeeder_WhenConfiguredAdminExists_OnlyActivatesIfNeeded(bool alreadyActivated)
    {
        using var users = IdentityManagerSubstitute.Create();
        var admin = new ApplicationUser { Id = Guid.NewGuid(), Email = SeedEmail, EmailConfirmed = alreadyActivated };
        users.FindByEmailAsync(SeedEmail).Returns(admin);
        users.GetUsersInRoleAsync(ApplicationRoles.Administrator).Returns(new[] { admin });
        users.IsInRoleAsync(admin, ApplicationRoles.Administrator).Returns(true);
        users.UpdateAsync(admin).Returns(IdentityResult.Success);
        var logger = new RecordingLogger<UsersSeeder>();
        var seeder = CreateUsersSeeder(users, ApplicationRoles.Administrator, logger: logger);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        Assert.True(admin.EmailConfirmed);
        await users.Received(alreadyActivated ? 0 : 1).UpdateAsync(admin);
        await users.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
        await users.DidNotReceive().AddToRoleAsync(admin, Arg.Any<string>());
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("User Seed already exists", StringComparison.Ordinal));
        Assert.Equal(!alreadyActivated, logger.Entries.Any(entry => entry.Message.Contains("Seed has been activated", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task UsersSeeder_WhenCreationFails_DoesNotAssignARole()
    {
        using var users = IdentityManagerSubstitute.Create();
        users.FindByEmailAsync(SeedEmail).Returns((ApplicationUser?)null);
        users.CreateAsync(Arg.Any<ApplicationUser>(), SeedPassword).Returns(
            IdentityResult.Failed(new IdentityError { Code = "InvalidSeed", Description = "Seed account rejected" }));
        var seeder = CreateUsersSeeder(users, ApplicationRoles.User);

        var error = await Assert.ThrowsAsync<UpdateException>(() => seeder.SeedAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Unable to create user Seed", error.InnerException?.Message);
        Assert.Contains("Seed account rejected", error.InnerException?.Message);
        await users.DidNotReceive().AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task RoleSeeder_CreatesMissingRolesAndLeavesExistingRolesAlone()
    {
        using var roles = IdentityManagerSubstitute.CreateRoleManager();
        roles.RoleExistsAsync(ApplicationRoles.Administrator).Returns(true);
        roles.RoleExistsAsync(ApplicationRoles.User).Returns(false);
        roles.CreateAsync(Arg.Any<ApplicationRole>()).Returns(IdentityResult.Success);
        var logger = new RecordingLogger<RoleSeeder>();
        var seeder = new RoleSeeder(roles, logger);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        await roles.Received(1).CreateAsync(Arg.Is<ApplicationRole>(role => role.Name == ApplicationRoles.User));
        await roles.DidNotReceive().CreateAsync(Arg.Is<ApplicationRole>(role => role.Name == ApplicationRoles.Administrator));
        Assert.Collection(logger.Entries,
            exists => Assert.Contains($"Role '{ApplicationRoles.Administrator}' already exists", exists.Message),
            created => Assert.Contains($"Role '{ApplicationRoles.User}' created", created.Message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(nameof(UserManager<ApplicationUser>.FindByEmailAsync))]
    [InlineData(nameof(UserManager<ApplicationUser>.GetUsersInRoleAsync))]
    [InlineData(nameof(UserManager<ApplicationUser>.CreateAsync))]
    public async Task UsersSeeder_WhenCancelled_StopsBeforeTheNextIdentityOperation(string? cancelAfter)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var users = IdentityManagerSubstitute.Create();
        users.FindByEmailAsync(SeedEmail).Returns(_ =>
        {
            CancelAfter(nameof(UserManager<ApplicationUser>.FindByEmailAsync));
            return (ApplicationUser?)null;
        });
        users.GetUsersInRoleAsync(ApplicationRoles.Administrator).Returns(_ =>
        {
            CancelAfter(nameof(UserManager<ApplicationUser>.GetUsersInRoleAsync));
            return Array.Empty<ApplicationUser>();
        });
        users.CreateAsync(Arg.Any<ApplicationUser>(), SeedPassword).Returns(_ =>
        {
            CancelAfter(nameof(UserManager<ApplicationUser>.CreateAsync));
            return IdentityResult.Success;
        });
        var seeder = CreateUsersSeeder(users, ApplicationRoles.Administrator, firstName: cancelAfter is null ? null : "Seed");
        if (cancelAfter is null)
            cancellation.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => seeder.SeedAsync(cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        if (cancelAfter is null)
            Assert.Empty(users.ReceivedCalls());
        else
            Assert.Equal(cancelAfter, users.ReceivedCalls().Last().GetMethodInfo().Name);

        void CancelAfter(string operation)
        {
            if (operation == cancelAfter)
                cancellation.Cancel();
        }
    }

    [Fact]
    public async Task UsersSeeder_WhenAnEnabledAccountIsMisconfigured_DoesNotCallIdentity()
    {
        using var users = IdentityManagerSubstitute.Create();
        var seeder = CreateUsersSeeder(users, ApplicationRoles.User, firstName: null);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(TestContext.Current.CancellationToken));

        Assert.Contains("first name", error.Message);
        Assert.Empty(users.ReceivedCalls());
    }

    [Fact]
    public async Task UsersSeeder_WhenAdminActivationIsRejected_StopsBeforeAssigningTheRole()
    {
        using var users = IdentityManagerSubstitute.Create();
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = SeedEmail, EmailConfirmed = false };
        users.FindByEmailAsync(SeedEmail).Returns(user);
        users.GetUsersInRoleAsync(ApplicationRoles.Administrator).Returns(Array.Empty<ApplicationUser>());
        users.UpdateAsync(user).Returns(IdentityResult.Failed(new IdentityError
        {
            Code = "ActivationRejected", Description = "The store refused to activate the administrator."
        }));
        var seeder = CreateUsersSeeder(users, ApplicationRoles.Administrator);

        var error = await Assert.ThrowsAsync<UpdateException>(() => seeder.SeedAsync(TestContext.Current.CancellationToken));

        Assert.Contains("activate administrator user Seed", error.InnerException?.Message);
        Assert.Contains("ActivationRejected", error.InnerException?.Message);
        await users.DidNotReceive().IsInRoleAsync(user, Arg.Any<string>());
        await users.DidNotReceive().AddToRoleAsync(user, Arg.Any<string>());
    }

    [Fact]
    public async Task UsersSeeder_WhenAnotherActivatedAdminExists_LeavesTheConfiguredAdminInactive()
    {
        using var users = IdentityManagerSubstitute.Create();
        var configuredAdmin = new ApplicationUser { Id = Guid.NewGuid(), Email = SeedEmail, EmailConfirmed = false };
        var activeAdmin = new ApplicationUser { Id = Guid.NewGuid(), EmailConfirmed = true };
        users.FindByEmailAsync(SeedEmail).Returns(configuredAdmin);
        users.GetUsersInRoleAsync(ApplicationRoles.Administrator).Returns(new[] { configuredAdmin, activeAdmin });
        var seeder = CreateUsersSeeder(users, ApplicationRoles.Administrator);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        Assert.False(configuredAdmin.EmailConfirmed);
        await users.DidNotReceive().UpdateAsync(configuredAdmin);
        await users.DidNotReceive().AddToRoleAsync(configuredAdmin, Arg.Any<string>());
    }

    private static UsersSeeder CreateUsersSeeder(
        UserManager<ApplicationUser> users, string role, bool usersEnabled = true, bool userEnabled = true,
        string? firstName = "Seed", ILogger<UsersSeeder>? logger = null)
    {
        var options = new UsersSeedOptions
        {
            Enabled = usersEnabled,
            Users = new()
            {
                ["Seed"] = new UserSeedOptions
                {
                    Enabled = userEnabled,
                    Role = role,
                    Email = SeedEmail,
                    Password = SeedPassword,
                    FirstName = firstName,
                    LastName = "User"
                }
            }
        };
        return new UsersSeeder(users, Options.Create(options), logger ?? NullLogger<UsersSeeder>.Instance);
    }

}
