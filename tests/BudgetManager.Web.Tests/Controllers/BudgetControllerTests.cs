using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.AssociateCategories;
using BudgetManager.Application.Features.Budget.Create;
using BudgetManager.Application.Features.Budget.Delete;
using BudgetManager.Application.Features.Budget.GetById;
using BudgetManager.Application.Features.Budget.Lock;
using BudgetManager.Application.Features.Budget.Unlock;
using BudgetManager.Application.Features.BudgetCategory.GetAll;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.Budget;
using BudgetManager.Web.Services;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Xunit;
using AvailableCategory = BudgetManager.Application.Features.BudgetCategory.GetAll.BudgetCategoryDto;
using AssociatedCategory = BudgetManager.Application.Features.Budget.GetById.BudgetCategoryDto;

namespace BudgetManager.Web.Tests.Controllers;

public sealed class BudgetControllerTests
{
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

        Assert.Null(Assert.IsType<BudgetFormModel>(result.Model).Id);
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
