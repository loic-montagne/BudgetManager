using BudgetManager.Application.Features.Budget.GetAll;
using BudgetManager.Web.ViewComponents;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.ViewComponents;

public sealed class BudgetMenuViewComponentTests
{
    [Fact]
    public async Task InvokeAsync_PassesAvailableBudgetsToMenuView()
    {
        var sender = Substitute.For<ISender>();
        var token = TestContext.Current.CancellationToken;
        IReadOnlyCollection<BudgetDto> budgets =
        [
            new(Guid.NewGuid(), "Household", false),
            new(Guid.NewGuid(), "Travel", true)
        ];
        sender.Send(new GetAllBudgetsQuery(), token).Returns(budgets);
        var component = new BudgetMenuViewComponent(sender)
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext { RequestAborted = token },
                    ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
                }
            }
        };

        var result = Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync());

        Assert.NotNull(result.ViewData);
        Assert.Same(budgets, result.ViewData.Model);
    }
}
