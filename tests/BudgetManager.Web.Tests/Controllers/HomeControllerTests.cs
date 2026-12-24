using BudgetManager.Application.Abstractions.Authentication;
using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;
using BudgetManager.Web.Controllers;
using BudgetManager.Web.Models.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace BudgetManager.Web.Tests.Controllers;

public sealed class HomeControllerTests
{
    [Fact]
    public void Error_WithinActivity_UsesDistributedTraceIdentifier()
    {
        using var activity = new System.Diagnostics.Activity("request").Start();
        var controller = Create();

        var result = Assert.IsType<ViewResult>(controller.Error());

        Assert.Equal(activity.Id, Assert.IsType<ErrorModel>(result.Model).RequestId);
    }

    [Fact]
    public async Task Index_ReturnsTheCurrentDashboard()
    {
        var sender = Substitute.For<MediatR.ISender>();
        var dashboard = new DashboardDto([], []);
        sender.Send(Arg.Any<GetDashboardQuery>(), Arg.Any<CancellationToken>()).Returns(dashboard);
        Assert.Same(dashboard, Assert.IsType<ViewResult>(await Create().Index(sender)).Model);
    }

    [Fact]
    public async Task UpdateDashboardPreferences_ReturnsTheNewVersions()
    {
        var sender = Substitute.For<MediatR.ISender>();
        var controller = Create();
        DashboardCardSettings[] cards = [new(Guid.NewGuid(), DashboardWidget.Savings, true, null)];
        var versions = new Dictionary<Guid, byte[]> { [cards[0].BudgetId] = new byte[8] };
        sender.Send(Arg.Is<UpdateDashboardPreferencesCommand>(x => x.Cards == cards), controller.HttpContext.RequestAborted)
            .Returns(versions);

        var result = await controller.UpdateDashboardPreferences(cards, sender);

        Assert.Same(versions, Assert.IsType<JsonResult>(result).Value);
    }

    [Fact]
    public async Task UpdateDashboardPreferences_RejectsInvalidJsonBeforeDispatch()
    {
        var controller = Create();
        var sender = Substitute.For<MediatR.ISender>();
        controller.ModelState.AddModelError("cards", "Invalid");

        Assert.IsType<BadRequestResult>(await controller.UpdateDashboardPreferences([], sender));
        Assert.Empty(sender.ReceivedCalls());
    }

    [Theory]
    [InlineData(true, 409)]
    [InlineData(false, 400)]
    public async Task UpdateDashboardPreferences_ReportsConflictsAndInvalidSettings(bool conflict, int status)
    {
        var sender = Substitute.For<MediatR.ISender>();
        Exception error = conflict ? new ConcurrencyException("Stale", new Exception()) : new BadRequestException("Invalid");
        sender.Send(Arg.Any<UpdateDashboardPreferencesCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyDictionary<Guid, byte[]>>(error));

        var result = await Create().UpdateDashboardPreferences([], sender);

        Assert.Equal(status, Assert.IsAssignableFrom<StatusCodeResult>(result).StatusCode);
    }

    [Fact]
    public void Error_WithUnexpectedException_Returns500() => AssertStatus(new Exception("error"), 500);

    [Theory]
    [InlineData(true, LogLevel.Error, "Unhandled exception while processing /budgets.")]
    [InlineData(false, LogLevel.Warning, "Request failed with status code 400 on /budgets.")]
    public void Error_LogsExceptionWithTheRequestPathAndExpectedSeverity(bool unexpected, LogLevel level, string message)
    {
        var exception = unexpected ? new Exception("Unexpected failure") : new BadRequestException("Invalid input");
        var logger = Substitute.For<ILogger<HomeController>>();
        var controller = Create(logger);
        controller.HttpContext.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature
        {
            Error = exception,
            Path = "/budgets"
        });

        controller.Error();

        var log = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        var arguments = log.GetArguments();
        Assert.Equal(level, arguments[0]);
        Assert.Equal(message, arguments[2]?.ToString());
        Assert.Same(exception, arguments[3]);
    }

    [Fact]
    public void Error_WithoutExceptionFeature_UsesRequestIdentifier()
    {
        var controller = Create();
        controller.HttpContext.TraceIdentifier = "request-id";

        var result = Assert.IsType<ViewResult>(controller.Error());

        var model = Assert.IsType<ErrorModel>(result.Model);
        Assert.Equal(500, controller.Response.StatusCode);
        Assert.Equal(System.Diagnostics.Activity.Current?.Id ?? "request-id", model.RequestId);
    }

    [Fact]
    public void Error_WithBadRequest_Returns400() => AssertStatus(new BadRequestException("error"), 400);

    [Fact]
    public void Error_WithUnauthenticated_Returns401()
    {
        var user = Substitute.For<ICurrentUser>();
        AssertStatus(new UnauthenticatedException(user), 401);
    }

    [Fact]
    public void Error_WithForbidden_Returns403()
    {
        var user = Substitute.For<ICurrentUser>();
        AssertStatus(new ForbiddenAccessException(user, "Administrator"), 403);
    }

    [Fact]
    public void Error_WithNotFound_Returns404() => AssertStatus(new NotFoundException<object>(Guid.NewGuid()), 404);

    [Fact]
    public void Error_WithConcurrency_Returns409() => AssertStatus(new ConcurrencyException("error", new Exception("inner")), 409);

    private static void AssertStatus(Exception exception, int expected)
    {
        var controller = Create();
        var feature = Substitute.For<IExceptionHandlerPathFeature>();
        feature.Error.Returns(exception);
        feature.Path.Returns("/path");
        controller.HttpContext.Features.Set(feature);
        var result = Assert.IsType<ViewResult>(controller.Error());
        var model = Assert.IsType<ErrorModel>(result.Model);
        Assert.Equal(expected, model.StatusCode);
        Assert.Equal(expected, controller.Response.StatusCode);
    }

    private static HomeController Create(ILogger<HomeController>? logger = null)
    {
        var controller = new HomeController(logger ?? Substitute.For<ILogger<HomeController>>());
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        return controller;
    }
}
