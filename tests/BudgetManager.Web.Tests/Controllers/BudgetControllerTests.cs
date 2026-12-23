using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Abstractions.Messaging;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.AssociateCategories;
using BudgetManager.Application.Features.Budget.Create;
using BudgetManager.Application.Features.Budget.Delete;
using BudgetManager.Application.Features.Budget.GetById;
using BudgetManager.Application.Features.Budget.GetAccesses;
using BudgetManager.Application.Features.Budget.Lock;
using BudgetManager.Application.Features.Budget.SetFollowed;
using BudgetManager.Application.Features.Budget.Unlock;
using BudgetManager.Application.Features.Budget.UpdateAccesses;
using BudgetManager.Application.Features.Budget.TransferOwnership;
using BudgetManager.Application.Features.Budget.DissociateCategory;
using BudgetManager.Application.Features.Budget.ReorderCategories;
using BudgetManager.Application.Features.Account.GetAll;
using BudgetManager.Application.Features.Transaction.Create;
using BudgetManager.Application.Features.Transaction.Delete;
using BudgetManager.Application.Features.Transaction.GetById;
using BudgetManager.Application.Features.Transaction.Reorder;
using BudgetManager.Application.Features.Transaction.Update;
using BudgetManager.Application.Features.BudgetCategory.GetAll;
using BudgetManager.Application.Features.User.FindForBudgetSharing;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.Budget;
using BudgetManager.Web.Services;
using BudgetManager.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Security.Claims;
using NSubstitute;
using Xunit;
using AvailableCategory = BudgetManager.Application.Features.BudgetCategory.GetAll.BudgetCategoryDto;
using AssociatedCategory = BudgetManager.Application.Features.Budget.GetById.BudgetCategoryDto;
using BudgetDto = BudgetManager.Application.Features.Budget.GetById.BudgetDto;
using BudgetAccessesBudgetDto = BudgetManager.Application.Features.Budget.GetAccesses.BudgetDto;
using AccountSummaryDto = BudgetManager.Application.Features.Account.GetAll.AccountDto;

namespace BudgetManager.Web.Tests.Controllers;

public sealed class BudgetControllerTests
{
    [Fact]
    public async Task FindShareUser_WhenRecipientDoesNotExist_ReturnsNotFound()
    {
        const string email = "missing@example.test";
        var token = TestContext.Current.CancellationToken;
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View, Permission.Share] };
        sender.Send(new GetBudgetByIdQuery(budget.Id), token).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), token).Returns((IReadOnlyList<BudgetAccessDto>)[]);
        sender.Send(new FindUserForBudgetSharingByEmailQuery(email), token).Returns((BudgetShareUserDto?)null);

        var result = await CreateController(sender).FindShareUser(email, budget.Id);

        Assert.IsType<NotFoundResult>(result);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("10000000000000000")]
    public async Task UpdateTransaction_WhenAmountIsInvalid_ReturnsFieldErrorWithoutSendingCommand(string amount)
    {
        var sender = Substitute.For<ISender>();
        var localizer = Substitute.For<IStringLocalizer<SharedResource>>();
        const string key = "Error.TransactionAmountFormat";
        localizer[key].Returns(new LocalizedString(key, "Invalid amount"));
        var controller = CreateController(sender, localizer);

        var result = await controller.UpdateTransaction(new BudgetTransactionFormModel { Amount = amount });

        var response = System.Text.Json.JsonSerializer.SerializeToElement(result.Value);
        Assert.False(response.GetProperty("Success").GetBoolean());
        var error = Assert.Single(response.GetProperty("InvalidControls").EnumerateArray());
        Assert.Equal("Amount", error.GetProperty("Name").GetString());
        Assert.Equal("Invalid amount", error.GetProperty("Text").GetString());
        Assert.Empty(sender.ReceivedCalls());
    }

    [Fact]
    public async Task SetFollowed_RejectsMissingStateAndEmptyBudgetId()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);

        await controller.SetFollowed(Guid.NewGuid(), null);
        await controller.SetFollowed(Guid.Empty, true);

        Assert.Empty(sender.ReceivedCalls());
    }

    [Fact]
    public async Task SetFollowed_ForwardsRequestedState()
    {
        var sender = Substitute.For<ISender>();
        var id = Guid.NewGuid();

        await CreateController(sender).SetFollowed(id, false);

        await sender.Received(1).Send(new SetBudgetFollowedCommand(id, false), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdateAccesses_GrantsShareWithoutEditOrLock()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var member = Guid.NewGuid();
        var model = new UpdateBudgetAccessesFormModel
        {
            Id = Guid.NewGuid(),
            Accesses = [new() { UserId = member, Share = true }]
        };

        await controller.UpdateAccesses(model);

        await sender.Received(1).Send(Arg.Is<UpdateBudgetAccessesCommand>(command =>
            command.BudgetId == model.Id && command.Accesses.SequenceEqual(
                new[] { new BudgetAccessUpdate(member, Permission.View | Permission.Share) })),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdateAccesses_MapsFormPermissionsToApplicationCommand()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var userId = Guid.NewGuid();
        var model = new UpdateBudgetAccessesFormModel
        {
            RowVersion = [1, 2, 3],
            Id = Guid.NewGuid(),
            Accesses =
            [
                new BudgetAccessChange { UserId = userId, Edit = true, Lock = true }
            ]
        };

        await controller.UpdateAccesses(model);

        await sender.Received(1).Send(Arg.Is<UpdateBudgetAccessesCommand>(command =>
            command.BudgetId == model.Id
            && command.RowVersion.SequenceEqual(model.RowVersion)
            && command.Accesses.SequenceEqual(new[] { new BudgetAccessUpdate(userId, Permission.View | Permission.Edit | Permission.Lock) })),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdateAccesses_MapsRemovalToNoPermissions()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var removableUserId = Guid.NewGuid();
        var model = new UpdateBudgetAccessesFormModel
        {
            Id = Guid.NewGuid(),
            Accesses = [new() { UserId = removableUserId, IsRemoved = true }]
        };

        await controller.UpdateAccesses(model);

        await sender.Received(1).Send(Arg.Is<UpdateBudgetAccessesCommand>(command =>
            command.BudgetId == model.Id
            && command.Accesses.SequenceEqual(new[] { new BudgetAccessUpdate(removableUserId, Permission.None) })),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetTransferOwnershipPartial_OnlyListsConfirmedMembersAndPreservesVersion()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { RowVersion = [1, 2, 3] };
        var ct = TestContext.Current.CancellationToken;
        var summary = new BudgetAccessesBudgetDto(budget.Id, budget.Name);
        var member = new UserDto(Guid.NewGuid(), "member@example.test", "Test", "Member");
        sender.Send(new GetBudgetByIdQuery(budget.Id), ct).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), ct).Returns((IReadOnlyList<BudgetAccessDto>)[
            new(summary, member with { Id = Guid.NewGuid() }, true, []) { EmailConfirmed = true },
            new(summary, member with { Id = Guid.NewGuid() }, false, [Permission.View]) { EmailConfirmed = false },
            new(summary, member, false, [Permission.View]) { EmailConfirmed = true }
        ]);
        var controller = CreateController(sender);

        var result = Assert.IsType<PartialViewResult>(await controller.GetTransferOwnershipPartial(budget.Id));

        var model = Assert.IsType<BudgetTransferOwnershipFormModel>(result.Model);
        Assert.Equal("_TransferOwnershipPartial", result.ViewName);
        var recipient = Assert.Single(model.Members);
        Assert.Equal(member.Id, recipient.Id);
        Assert.Equal("Member Test", recipient.DisplayName);
        Assert.Equal(member.UserName, recipient.Email);
        Assert.Equal(budget.RowVersion, model.RowVersion);
    }

    [Fact]
    public async Task FindTransferOwnershipUser_WhenCurrentUserIsNotOwner_ReturnsForbidWithoutSearching()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { IsCurrentUserOwner = false };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        var result = Assert.IsType<ForbidResult>(
            await controller.FindTransferOwnershipUser("recipient@example.test", budget.Id));

        await sender.DidNotReceive().Send(
            new FindUserForBudgetSharingByEmailQuery("recipient@example.test"),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FindTransferOwnershipUser_WhenRecipientIsConfirmedUserOutsideBudget_ReturnsUser()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget();
        var currentUserId = Guid.NewGuid();
        var recipient = new BudgetShareUserDto(Guid.NewGuid(), "recipient@example.test", "Member", "Budget");
        var token = TestContext.Current.CancellationToken;
        sender.Send(new GetBudgetByIdQuery(budget.Id), token).Returns(budget);
        sender.Send(new FindUserForBudgetSharingByEmailQuery(recipient.Email), token).Returns(recipient);
        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, currentUserId.ToString())], "test"));

        var result = Assert.IsType<JsonResult>(
            await controller.FindTransferOwnershipUser(recipient.Email, budget.Id));

        Assert.Same(recipient, result.Value);
    }

    [Fact]
    public async Task FindTransferOwnershipUser_WhenRecipientIsCurrentOwner_ReturnsConflict()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget();
        var currentUserId = Guid.NewGuid();
        var email = "owner@example.test";
        var token = TestContext.Current.CancellationToken;
        sender.Send(new GetBudgetByIdQuery(budget.Id), token).Returns(budget);
        sender.Send(new FindUserForBudgetSharingByEmailQuery(email), token)
            .Returns(new BudgetShareUserDto(currentUserId, email, "Owner", "Current"));
        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, currentUserId.ToString())], "test"));

        Assert.IsType<ConflictResult>(await controller.FindTransferOwnershipUser(email, budget.Id));
    }

    [Fact]
    public async Task FindTransferOwnershipUser_WhenRecipientDoesNotExist_ReturnsNotFound()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget();
        var email = "missing@example.test";
        var token = TestContext.Current.CancellationToken;
        sender.Send(new GetBudgetByIdQuery(budget.Id), token).Returns(budget);
        sender.Send(new FindUserForBudgetSharingByEmailQuery(email), token)
            .Returns((BudgetShareUserDto?)null);
        var controller = CreateController(sender);

        Assert.IsType<NotFoundResult>(await controller.FindTransferOwnershipUser(email, budget.Id));
    }

    [Fact]
    public async Task TransferOwnership_ForwardsSelectedUserAndRowVersionOrEmptyVersion()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var budgetId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        byte[] rowVersion = [1, 2, 3];

        await controller.TransferOwnership(budgetId, userId, rowVersion);
        await controller.TransferOwnership(budgetId, userId, null);

        await sender.Received(1).Send(
            Arg.Is<TransferBudgetOwnershipCommand>(command =>
                command.BudgetId == budgetId
                && command.UserId == userId
                && command.RowVersion.SequenceEqual(rowVersion)),
            TestContext.Current.CancellationToken);
        await sender.Received(1).Send(
            Arg.Is<TransferBudgetOwnershipCommand>(command =>
                command.BudgetId == budgetId
                && command.UserId == userId
                && command.RowVersion.Length == 0),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetAccessesPartial_WhenCurrentUserCanShare_RendersAccessManagementModel()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View, Permission.Share] };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken)
            .Returns((IReadOnlyList<BudgetAccessDto>)[]);
        var controller = CreateController(sender);

        var result = Assert.IsType<PartialViewResult>(await controller.GetAccessesPartial(budget.Id));

        Assert.Equal("_AccessesPartial", result.ViewName);
        var model = Assert.IsType<BudgetAccessesFormModel>(result.Model);
        Assert.Equal(budget.Id, model.Id);
        Assert.Equal(budget.Name, model.Name);
        Assert.Equal(Permission.View | Permission.Share, model.CurrentUserPermissions);
        Assert.Empty(model.Accesses);
    }

    [Fact]
    public async Task GetAccessesPartial_MapsCurrentUserAndLimitsDelegatedManagementToGrantedPermissions()
    {
        var sender = Substitute.For<ISender>();
        var currentUserId = Guid.NewGuid();
        var manageableId = Guid.NewGuid();
        var unmanageableId = Guid.NewGuid();
        var sharedId = Guid.NewGuid();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View, Permission.Share] };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken)
            .Returns((IReadOnlyList<BudgetAccessDto>)
            [
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(currentUserId, "owner@example.test", "Owner", "Current"), false, [Permission.View, Permission.Share]),
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(unmanageableId, "unmanageable@example.test", "Cannot", "Manage"), false, [Permission.View, Permission.Lock]),
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(manageableId, "manageable@example.test", "Able", "Manage"), false, [Permission.View]),
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(sharedId, "shared@example.test", "Can", "Share"), false, [Permission.View, Permission.Share])
            ]);
        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, currentUserId.ToString())], "test"));

        var result = Assert.IsType<PartialViewResult>(await controller.GetAccessesPartial(budget.Id));

        var model = Assert.IsType<BudgetAccessesFormModel>(result.Model);
        Assert.False(model.CurrentUserIsOwner);
        Assert.Equal(Permission.View | Permission.Share, model.CurrentUserPermissions);
        Assert.Equal(4, model.Accesses.Count);
        Assert.Equal(["Current Owner", "Manage Able", "Manage Cannot", "Share Can"],
            model.Accesses.Select(access => access.DisplayName));
        var reader = model.Accesses.Single(access => access.UserId == manageableId);
        Assert.Equal((true, false, false, false), (reader.View, reader.Edit, reader.Share, reader.Lock));
        Assert.False(model.Accesses.Single(access => access.UserId == currentUserId).CanManage);
        Assert.True(model.Accesses.Single(access => access.UserId == manageableId).CanManage);
        Assert.False(model.Accesses.Single(access => access.UserId == unmanageableId).CanManage);
        Assert.False(model.Accesses.Single(access => access.UserId == sharedId).CanManage);
    }

    [Fact]
    public async Task GetAccessesPartial_AllowsOwnerToManageAnyNonOwnerAccess()
    {
        var sender = Substitute.For<ISender>();
        var ownerId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var budget = CreateBudget() with
        {
            CurrentUserPermissions = [Permission.View, Permission.Edit, Permission.Share, Permission.Lock]
        };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken)
            .Returns((IReadOnlyList<BudgetAccessDto>)[
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(ownerId, "owner@example.test", "Owner", "Zoe"), true, budget.CurrentUserPermissions),
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(recipientId, "recipient@example.test", "Recipient", "Other"), false, [Permission.View, Permission.Share, Permission.Lock])]);
        var controller = CreateController(sender);
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, ownerId.ToString())], "test"));

        var result = Assert.IsType<PartialViewResult>(await controller.GetAccessesPartial(budget.Id));

        var model = Assert.IsType<BudgetAccessesFormModel>(result.Model);
        Assert.True(model.CurrentUserIsOwner);
        Assert.Equal(ownerId, model.Accesses.First().UserId);
        var recipient = model.Accesses.Single(access => access.UserId == recipientId);
        Assert.Equal((true, false, true, true), (recipient.View, recipient.Edit, recipient.Share, recipient.Lock));
        Assert.True(model.Accesses.Single(access => access.UserId == recipientId).CanManage);
        Assert.False(model.Accesses.Single(access => access.UserId == ownerId).CanManage);
    }

    [Fact]
    public async Task GetAccessesPartial_WhenCurrentUserCannotShare_ReturnsForbidWithoutLoadingAccesses()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View] };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        var result = Assert.IsType<ForbidResult>(await controller.GetAccessesPartial(budget.Id));

        await sender.DidNotReceive().Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FindShareUser_WhenCurrentUserCannotShare_ReturnsForbidWithoutSearchingForRecipient()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View] };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        var result = Assert.IsType<ForbidResult>(await controller.FindShareUser("person@example.test", budget.Id));

        await sender.DidNotReceive().Send(new FindUserForBudgetSharingByEmailQuery("person@example.test"), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FindShareUser_WhenRecipientIsNotAlreadyShared_ReturnsUser()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View, Permission.Share] };
        var recipient = new BudgetShareUserDto(Guid.NewGuid(), "person@example.test", "Example", "Person");
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken)
            .Returns((IReadOnlyList<BudgetAccessDto>)[]);
        sender.Send(new FindUserForBudgetSharingByEmailQuery("person@example.test"), TestContext.Current.CancellationToken)
            .Returns(recipient);
        var controller = CreateController(sender);

        var result = Assert.IsType<JsonResult>(await controller.FindShareUser("person@example.test", budget.Id));

        Assert.Same(recipient, result.Value);
    }

    [Fact]
    public async Task FindShareUser_WhenRecipientAlreadyHasAccess_ReturnsConflict()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CurrentUserPermissions = [Permission.View, Permission.Share] };
        var recipient = new BudgetShareUserDto(Guid.NewGuid(), "person@example.test", "Example", "Person");
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetBudgetAccessesQuery(budget.Id), TestContext.Current.CancellationToken)
            .Returns((IReadOnlyList<BudgetAccessDto>)[
                new(new BudgetAccessesBudgetDto(budget.Id, budget.Name), new UserDto(recipient.Id, recipient.Email, recipient.LastName, recipient.FirstName), false, [Permission.View])]);
        sender.Send(new FindUserForBudgetSharingByEmailQuery(recipient.Email), TestContext.Current.CancellationToken).Returns(recipient);
        var controller = CreateController(sender);

        Assert.IsType<ConflictResult>(await controller.FindShareUser(recipient.Email, budget.Id));
    }

    [Fact]
    public async Task Index_ReturnsTheRequestedBudget()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget();
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        var result = Assert.IsType<ViewResult>(await controller.Index(budget.Id));

        Assert.Same(budget, result.Model);
    }

    [Fact]
    public void Create_DisplaysANewBudgetForm()
    {
        var controller = CreateController(Substitute.For<ISender>());

        var result = Assert.IsType<ViewResult>(controller.Create());

        var model = Assert.IsType<BudgetFormModel>(result.Model);
        Assert.Null(model.Id);
        Assert.Empty(model.Name);
        Assert.Empty(model.CreatedBy);
        Assert.Empty(model.UpdatedBy);
    }

    [Fact]
    public async Task Create_WithValidInput_RedirectsToCreatedBudget()
    {
        var sender = Substitute.For<ISender>();
        var id = Guid.NewGuid();
        sender.Send(new CreateBudgetCommand("Household"), TestContext.Current.CancellationToken).Returns(id);
        var controller = CreateController(sender);

        var result = Assert.IsType<RedirectToActionResult>(await controller.Create(new BudgetFormModel { Name = "Household" }));

        Assert.Equal(nameof(BudgetController.Index), result.ActionName);
        Assert.Equal(id, result.RouteValues!["id"]);
    }

    [Fact]
    public async Task Create_WithValidationError_RendersSubmittedFormWithLocalizedError()
    {
        var sender = Substitute.For<ISender>();
        var model = new BudgetFormModel { Name = "Existing" };
        var error = new ValidationError(nameof(BudgetFormModel.Name), "Name is taken", "Budget.Name.AlreadyUsed");
        sender.Send(new CreateBudgetCommand(model.Name), TestContext.Current.CancellationToken)
            .Returns(Task.FromException<Guid>(new BadRequestException("Invalid budget", [error])));
        var localizer = Substitute.For<IBusinessErrorLocalizer>();
        localizer.Localize(error).Returns("Choose another name");
        var controller = CreateController(sender, errors: localizer);

        var result = Assert.IsType<ViewResult>(await controller.Create(model));

        Assert.Same(model, result.Model);
        var validation = Assert.Single(controller.ModelState[nameof(BudgetFormModel.Name)]!.Errors);
        Assert.Equal("Choose another name", validation.ErrorMessage);
    }

    [Fact]
    public async Task EditPartial_RendersExistingBudgetWithEditableFields()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget();
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        var result = Assert.IsType<PartialViewResult>(await controller.GetEditPartial(budget.Id));

        Assert.Equal("_BudgetPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(result.ViewData["Edit"]));
        Assert.False(Assert.IsType<bool>(result.ViewData["ShowDetails"]));
        var model = Assert.IsType<BudgetFormModel>(result.Model);
        Assert.Equal(budget.Id, model.Id);
        Assert.Equal(budget.Name, model.Name);
    }

    [Theory]
    [InlineData("Alice", "Bob", "Alice", "Bob")]
    [InlineData("", " ", "System", "System")]
    [InlineData(" ", "", "System", "System")]
    public async Task DetailsPartial_RendersAuditNamesOrLocalizedSystemFallback(
        string creator, string updater, string expectedCreator, string expectedUpdater)
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with { CreatedByName = creator, UpdatedByName = updater };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var localizer = Substitute.For<IStringLocalizer<SharedResource>>();
        localizer["Value.User.System"].Returns(new LocalizedString("Value.User.System", "System"));
        var controller = CreateController(sender, localizer);

        var result = Assert.IsType<PartialViewResult>(await controller.GetDetailsPartial(budget.Id));

        Assert.Equal("_BudgetPartial", result.ViewName);
        Assert.True(Assert.IsType<bool>(result.ViewData["Edit"]));
        Assert.True(Assert.IsType<bool>(result.ViewData["ShowDetails"]));
        var model = Assert.IsType<BudgetFormModel>(result.Model);
        Assert.Equal(budget.Id, model.Id);
        Assert.Equal(budget.Name, model.Name);
        Assert.Equal(expectedCreator, model.CreatedBy);
        Assert.Equal(budget.CreatedOn, model.CreatedOn);
        Assert.Equal(expectedUpdater, model.UpdatedBy);
        Assert.Equal(budget.UpdatedOn, model.UpdatedOn);
    }

    [Fact]
    public async Task CategoriesPartial_SortsOptionsAndMarksExistingAssociationsById()
    {
        var sender = Substitute.For<ISender>();
        var token = TestContext.Current.CancellationToken;
        var travelId = Guid.NewGuid();
        var foodId = Guid.NewGuid();
        var budget = CreateBudget() with
        {
            Categories =
            [
                new AssociatedCategory(travelId, "Trips", null, 0, 0, 0, 0),
                new AssociatedCategory(Guid.NewGuid(), "Books", null, 1, 0, 0, 0)
            ]
        };
        sender.Send(new GetBudgetByIdQuery(budget.Id), token).Returns(budget);
        sender.Send(new GetAllBudgetCategoriesQuery(), token)
            .Returns([new AvailableCategory(travelId, "Travel", null, 1), new AvailableCategory(foodId, "Food", null, 0)]);
        var controller = CreateController(sender);

        var result = Assert.IsType<PartialViewResult>(await controller.GetCategoriesPartial(budget.Id));

        Assert.Equal("_CategoriesPartial", result.ViewName);
        var model = Assert.IsType<BudgetCategoriesFormModel>(result.Model);
        Assert.Equal(budget.Id, model.Id);
        Assert.Collection(model.Categories,
            food => Assert.Equal((foodId, "Food", false), (food.Id, food.Name, food.IsAssociated)),
            travel => Assert.Equal((travelId, "Travel", true), (travel.Id, travel.Name, travel.IsAssociated)));
    }

    [Fact]
    public async Task AssociateCategories_ForwardsSubmittedSelection()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var model = new BudgetCategoriesFormModel { Id = Guid.NewGuid(), CategoriesIds = [Guid.NewGuid(), Guid.NewGuid()] };

        await controller.AssociateCategories(model);

        await sender.Received(1).Send(Arg.Is<AssociateCategoriesCommand>(command =>
            command.BudgetId == model.Id && command.CategoriesIds.SequenceEqual(model.CategoriesIds)), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Delete_ForwardsRequestedBudgetId()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var id = Guid.NewGuid();

        await controller.Delete(id);

        await sender.Received(1).Send(new DeleteBudgetCommand(id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Lock_ForwardsRequestedBudgetId()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var id = Guid.NewGuid();

        await controller.Lock(id);

        await sender.Received(1).Send(new LockBudgetCommand(id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Unlock_ForwardsRequestedBudgetId()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var id = Guid.NewGuid();

        await controller.Unlock(id);

        await sender.Received(1).Send(new UnlockBudgetCommand(id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetCreateTransactionPartial_RequiresEditableBudgetAndAssociatedCategory()
    {
        var sender = Substitute.For<ISender>();
        var budget = CreateBudget() with
        {
            Categories = [new AssociatedCategory(Guid.NewGuid(), "Food", null, 0, 0, 0, 0)],
            CurrentUserPermissions = [Permission.Edit]
        };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var controller = CreateController(sender);

        Assert.IsType<NotFoundResult>(await controller.GetCreateTransactionPartial(budget.Id, Guid.NewGuid()));
        await sender.DidNotReceive().Send(new GetAllAccountsQuery(), TestContext.Current.CancellationToken);

        var lockedController = CreateController(sender);
        var lockedBudget = budget with { IsLocked = true };
        sender.Send(new GetBudgetByIdQuery(lockedBudget.Id), TestContext.Current.CancellationToken).Returns(lockedBudget);
        Assert.IsType<ForbidResult>(await lockedController.GetCreateTransactionPartial(lockedBudget.Id, budget.Categories[0].Id));
    }

    [Fact]
    public async Task GetCreateTransactionPartial_FiltersClosedAccountsAndSortsOpenAccounts()
    {
        var sender = Substitute.For<ISender>();
        var category = new AssociatedCategory(Guid.NewGuid(), "Food", null, 0, 0, 0, 0);
        var budget = CreateBudget() with { Categories = [category], CurrentUserPermissions = [Permission.Edit] };
        var first = new AccountSummaryDto(Guid.NewGuid(), "Alpha", false, "FR1", "ZBank", "Z");
        var second = new AccountSummaryDto(Guid.NewGuid(), "Alpha", false, "FR2", "ABank", "A");
        var third = new AccountSummaryDto(Guid.NewGuid(), "Zulu", false, "FR5", "ABank", "A");
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        sender.Send(new GetAllAccountsQuery(), TestContext.Current.CancellationToken)
            .Returns([new AccountSummaryDto(Guid.NewGuid(), "Closed", true, "FR3", "Bank", "B"), first, second, third]);
        var controller = CreateController(sender);

        var result = Assert.IsType<PartialViewResult>(await controller.GetCreateTransactionPartial(budget.Id, category.Id));

        var model = Assert.IsType<BudgetTransactionFormModel>(result.Model);
        Assert.Equal("_TransactionPartial", result.ViewName);
        Assert.Equal([second.Id, first.Id, third.Id], model.Accounts.Select(account => account.Id));
        Assert.Empty(model.AccountLabel);
        Assert.Equal(category.Name, model.CategoryName);
        Assert.Equal(TransactionType.Expense, model.Type);
    }

    [Fact]
    public async Task TransactionPartials_RespectEditAndReadOnlyStateAndRenderTransaction()
    {
        var sender = Substitute.For<ISender>();
        var transactionId = Guid.NewGuid();
        var budget = CreateBudget() with
        {
            CurrentUserPermissions = [Permission.Edit],
            Transactions =
            [
                new BudgetManager.Application.Features.Budget.GetById.TransactionDto(
                    transactionId, "Lunch", new AssociatedCategory(Guid.NewGuid(), "Food", null, 0, 0, 0, 0),
                    TransactionType.Expense, 12.50m, -12.50m, PaymentMethod.Cash,
                    new BudgetManager.Application.Features.Budget.GetById.AccountDto(Guid.NewGuid(), "Checking", false, "FR1",
                        new BudgetManager.Application.Features.Budget.GetById.BankDto(Guid.NewGuid(), "Bank", "BIC")), null),
                new BudgetManager.Application.Features.Budget.GetById.TransactionDto(
                    Guid.NewGuid(), "Second", new AssociatedCategory(Guid.NewGuid(), "Food", null, 0, 0, 0, 0),
                    TransactionType.Expense, 3m, -3m, PaymentMethod.Cash,
                    new BudgetManager.Application.Features.Budget.GetById.AccountDto(Guid.NewGuid(), "Checking", false, "FR1",
                        new BudgetManager.Application.Features.Budget.GetById.BankDto(Guid.NewGuid(), "Bank", "BIC")), null)
            ]
        };
        sender.Send(new GetBudgetByIdQuery(budget.Id), TestContext.Current.CancellationToken).Returns(budget);
        var transferAccountId = Guid.NewGuid();
        var openFirstId = Guid.NewGuid();
        var openSecondId = Guid.NewGuid();
        var detail = CreateTransaction(transactionId) with
        {
            TransferAccount = new BudgetManager.Application.Features.Transaction.GetById.AccountDto(transferAccountId, "Savings", true, "FR2", "Bank Two", "BIC2"),
            CreatedByName = " ",
            UpdatedByName = ""
        };
        var shared = Substitute.For<IStringLocalizer<SharedResource>>();
        shared["Value.User.System"].Returns(new LocalizedString("Value.User.System", "System"));
        sender.Send(new GetTransactionByIdQuery(transactionId), TestContext.Current.CancellationToken).Returns(detail);
        sender.Send(new GetAllAccountsQuery(), TestContext.Current.CancellationToken).Returns([
            new AccountSummaryDto(Guid.NewGuid(), "Closed", true, "FR3", "Bank", "B"),
            new AccountSummaryDto(transferAccountId, "Savings", true, "FR2", "Bank Two", "BIC2"),
            new AccountSummaryDto(openFirstId, "Open", false, "FR4", "ZBank", "Z"),
            new AccountSummaryDto(openSecondId, "Open", false, "FR5", "ABank", "A")]);
        var controller = CreateController(sender, shared);

        Assert.IsType<NotFoundResult>(await controller.GetEditTransactionPartial(budget.Id, Guid.NewGuid()));
        var edit = Assert.IsType<PartialViewResult>(await controller.GetEditTransactionPartial(budget.Id, transactionId));
        var editModel = Assert.IsType<BudgetTransactionFormModel>(edit.Model);
        Assert.Equal("_TransactionPartial", edit.ViewName);
        Assert.True(Assert.IsType<bool>(edit.ViewData["Edit"]));
        Assert.False(editModel.IsReadOnly);
        Assert.Equal(transactionId, editModel.TransactionId);
        Assert.Equal("Checking (Bank)", editModel.AccountLabel);
        Assert.Equal(12.50m.ToString("F2", System.Globalization.CultureInfo.CurrentCulture), editModel.Amount);
        Assert.Equal("Savings (Bank Two)", editModel.TransferAccountLabel);
        Assert.Equal("System", editModel.CreatedBy);
        Assert.Equal("System", editModel.UpdatedBy);
        Assert.Equal([openSecondId, openFirstId, transferAccountId], editModel.Accounts.Select(account => account.Id));
        Assert.Contains(editModel.Accounts, account => account.Id == transferAccountId);
        Assert.IsType<ForbidResult>(await controller.GetTransactionDetailsPartial(budget.Id, transactionId));

        var lockedBudget = budget with { IsLocked = true };
        sender.Send(new GetBudgetByIdQuery(lockedBudget.Id), TestContext.Current.CancellationToken).Returns(lockedBudget);
        Assert.IsType<ForbidResult>(await controller.GetEditTransactionPartial(lockedBudget.Id, transactionId));
        sender.Send(new GetTransactionByIdQuery(transactionId), TestContext.Current.CancellationToken)
            .Returns(detail with { CreatedByName = "Alice", UpdatedByName = "Bob" });
        var details = Assert.IsType<PartialViewResult>(await controller.GetTransactionDetailsPartial(lockedBudget.Id, transactionId));
        var detailsModel = Assert.IsType<BudgetTransactionFormModel>(details.Model);
        Assert.Equal("Alice", detailsModel.CreatedBy);
        Assert.Equal("Bob", detailsModel.UpdatedBy);
        Assert.True(detailsModel.IsReadOnly);
        Assert.Empty(detailsModel.Accounts);
    }

    [Fact]
    public async Task ReorderActions_ReturnBadRequestForInvalidModelOrMismatchedCounts()
    {
        var controller = CreateController(Substitute.For<ISender>());
        controller.ModelState.AddModelError("invalid", "invalid");
        Assert.IsType<BadRequestResult>(await controller.ReorderCategories(Guid.NewGuid(), [], []));
        Assert.IsType<BadRequestResult>(await controller.ReorderTransactions(Guid.NewGuid(), Guid.NewGuid(), [], []));
        controller.ModelState.Clear();
        Assert.IsType<BadRequestResult>(await controller.ReorderCategories(Guid.NewGuid(), [Guid.NewGuid()], []));
        Assert.IsType<BadRequestResult>(await controller.ReorderTransactions(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], []));
    }

    [Fact]
    public async Task ReorderActions_ForwardOrdersAndExpectedOrders()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var budgetId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.IsType<JsonResult>(await controller.ReorderCategories(budgetId, [second, first], [first, second]));
        Assert.IsType<JsonResult>(await controller.ReorderTransactions(budgetId, categoryId, [second, first], [first, second]));

        await sender.Received(1).Send(Arg.Is<ReorderCategoriesCommand>(command =>
            command.BudgetId == budgetId && command.CategoriesIds.SequenceEqual(new[] { second, first })
            && command.ExpectedCategoriesIds!.SequenceEqual(new[] { first, second })), TestContext.Current.CancellationToken);
        await sender.Received(1).Send(Arg.Is<ICommand>(request => ((ReorderTransactionsCommand)request).BudgetId == budgetId
            && ((ReorderTransactionsCommand)request).CategoryId == categoryId
            && ((ReorderTransactionsCommand)request).TransactionsIds.SequenceEqual(new[] { second, first })
            && ((ReorderTransactionsCommand)request).ExpectedTransactionsIds.SequenceEqual(new[] { first, second })), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TransactionPostActions_ParseAmountsForwardCommandsAndReturnFieldErrors()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var budgetId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var transactionId = Guid.NewGuid();
        var create = new BudgetTransactionFormModel
        {
            BudgetId = budgetId, CategoryId = categoryId, AccountId = accountId, Name = "Lunch",
            Amount = 12.50m.ToString(System.Globalization.CultureInfo.CurrentCulture), Type = TransactionType.Expense, Method = PaymentMethod.Cash
        };

        Assert.IsType<JsonResult>(await controller.CreateTransaction(create));
        await sender.Received(1).Send(new CreateTransactionCommand(budgetId, categoryId, accountId, "Lunch", TransactionType.Expense, 12.50m, PaymentMethod.Cash, null), TestContext.Current.CancellationToken);

        var update = new BudgetTransactionFormModel
        {
            BudgetId = budgetId, TransactionId = transactionId, Name = "Dinner", Amount = 8.25m.ToString(System.Globalization.CultureInfo.CurrentCulture), Method = PaymentMethod.Cash
        };
        Assert.IsType<JsonResult>(await controller.UpdateTransaction(update));
        await sender.Received(1).Send(new UpdateTransactionCommand(budgetId, transactionId, "Dinner", 8.25m, PaymentMethod.Cash, null), TestContext.Current.CancellationToken);

        var formLocalizer = Substitute.For<IStringLocalizer<SharedResource>>();
        formLocalizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var invalid = CreateController(Substitute.For<ISender>(), formLocalizer);
        invalid.ModelState.AddModelError(nameof(BudgetTransactionFormModel.Amount), "Invalid amount");
        invalid.ModelState.AddModelError(nameof(BudgetTransactionFormModel.BudgetId), "Invalid budget");
        invalid.ModelState.AddModelError(nameof(BudgetTransactionFormModel.CategoryId), "Invalid category");
        invalid.ModelState.AddModelError(nameof(BudgetTransactionFormModel.TransactionId), "Invalid transaction");
        var invalidResult = await invalid.CreateTransaction(new BudgetTransactionFormModel());
        Assert.False((bool)invalidResult.Value!.GetType().GetProperty("Success")!.GetValue(invalidResult.Value)!);
        Assert.Contains(nameof(BudgetTransactionFormModel.Amount), invalid.ModelState.Keys);
        var invalidControls = ((System.Collections.IEnumerable)invalidResult.Value.GetType().GetProperty("InvalidControls")!.GetValue(invalidResult.Value)!)
            .Cast<object>()
            .ToArray();
        var invalidNames = invalidControls.Select(control => (string)control.GetType().GetProperty("Name")!.GetValue(control)!).ToArray();
        Assert.Contains(string.Empty, invalidNames);
        Assert.Contains(nameof(BudgetTransactionFormModel.Amount), invalidNames);
        var amountError = invalidControls.Single(control => (string)control.GetType().GetProperty("Name")!.GetValue(control)! == nameof(BudgetTransactionFormModel.Amount));
        Assert.Equal("Error.TransactionAmountFormat", amountError.GetType().GetProperty("Text")!.GetValue(amountError));
        Assert.All(invalidControls.Except([amountError]), control =>
            Assert.Equal("Error.InvalidValue", control.GetType().GetProperty("Text")!.GetValue(control)));
        var mappedControlNames = invalidControls.Select(control => (string)control.GetType().GetProperty("Name")!.GetValue(control)!).ToArray();
        Assert.Equal(3, mappedControlNames.Count(string.IsNullOrEmpty));

        var amountLocalizer = Substitute.For<IStringLocalizer<SharedResource>>();
        amountLocalizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var invalidAmountController = CreateController(Substitute.For<ISender>(), amountLocalizer);
        var invalidAmountResult = await invalidAmountController.CreateTransaction(new BudgetTransactionFormModel
        {
            Amount = 12.345m.ToString(System.Globalization.CultureInfo.CurrentCulture)
        });
        Assert.Equal("Error.TransactionAmountFormat", Assert.Single(invalidAmountController.ModelState["Amount"]!.Errors).ErrorMessage);
        Assert.False((bool)invalidAmountResult.Value!.GetType().GetProperty("Success")!.GetValue(invalidAmountResult.Value)!);
        Assert.Contains(nameof(BudgetTransactionFormModel.Amount), invalidAmountController.ModelState.Keys);
        var amountControls = ((System.Collections.IEnumerable)invalidAmountResult.Value.GetType().GetProperty("InvalidControls")!.GetValue(invalidAmountResult.Value)!)
            .Cast<object>()
            .ToArray();
        Assert.Equal(nameof(BudgetTransactionFormModel.Amount), amountControls.Single().GetType().GetProperty("Name")!.GetValue(amountControls.Single()));
        Assert.Equal("Error.TransactionAmountFormat", amountControls.Single().GetType().GetProperty("Text")!.GetValue(amountControls.Single()));

        var optionalFields = CreateController(sender);
        await optionalFields.CreateTransaction(new BudgetTransactionFormModel { BudgetId = budgetId, CategoryId = categoryId, AccountId = accountId });
        await sender.Received(1).Send(Arg.Is<ICommand>(request => ((CreateTransactionCommand)request).Name == string.Empty
            && (int)((CreateTransactionCommand)request).Method == -1), TestContext.Current.CancellationToken);
        await optionalFields.UpdateTransaction(new BudgetTransactionFormModel { BudgetId = budgetId });
        await sender.Received(1).Send(Arg.Is<ICommand>(request => ((UpdateTransactionCommand)request).Name == string.Empty
            && ((UpdateTransactionCommand)request).TransactionId == Guid.Empty
            && (int)((UpdateTransactionCommand)request).Method == -1), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TransactionDeleteAndCategoryDissociation_ValidateModelStateAndForwardCommands()
    {
        var sender = Substitute.For<ISender>();
        var controller = CreateController(sender);
        var budgetId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        controller.ModelState.AddModelError("invalid", "invalid");
        Assert.IsType<BadRequestResult>(await controller.DeleteTransaction(budgetId, itemId));
        Assert.IsType<BadRequestResult>(await controller.DissociateCategory(budgetId, itemId));
        controller.ModelState.Clear();

        Assert.IsType<JsonResult>(await controller.DeleteTransaction(budgetId, itemId));
        Assert.IsType<JsonResult>(await controller.DissociateCategory(budgetId, itemId));
        await sender.Received(1).Send(new DeleteTransactionCommand(budgetId, itemId), TestContext.Current.CancellationToken);
        await sender.Received(1).Send(new DissociateCategoryCommand(budgetId, itemId), TestContext.Current.CancellationToken);
    }

    private static BudgetManager.Application.Features.Transaction.GetById.TransactionDto CreateTransaction(Guid id)
    {
        var budgetId = Guid.NewGuid();
        var account = new BudgetManager.Application.Features.Transaction.GetById.AccountDto(Guid.NewGuid(), "Checking", false, "FR761", "Bank", "BIC");
        return new BudgetManager.Application.Features.Transaction.GetById.TransactionDto(id, "Lunch", TransactionType.Expense, 12.50m, -12.50m, PaymentMethod.Cash,
            new BudgetManager.Application.Features.Transaction.GetById.BudgetDto(budgetId, "Budget"),
            new BudgetManager.Application.Features.Transaction.GetById.BudgetCategoryDto(Guid.NewGuid(), "Food", null),
            account, null, Guid.NewGuid(), "Alice", DateTimeOffset.UtcNow, Guid.NewGuid(), "Bob", DateTimeOffset.UtcNow);
    }

    private static BudgetDto CreateBudget()
        => new(Guid.NewGuid(), "Household", false, 0, 0, 0, [], [], [], true, [],
            Guid.NewGuid(), "Alice", new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), "Bob", new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero));

    private static BudgetController CreateController(ISender sender,
        IStringLocalizer<SharedResource>? shared = null, IBusinessErrorLocalizer? errors = null)
        => new(sender, shared ?? Substitute.For<IStringLocalizer<SharedResource>>(), errors ?? Substitute.For<IBusinessErrorLocalizer>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestAborted = TestContext.Current.CancellationToken }
            }
        };
}
