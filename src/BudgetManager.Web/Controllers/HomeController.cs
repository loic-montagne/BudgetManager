using BudgetManager.Application.Exceptions;
using BudgetManager.Application.Features.Budget.Dashboard;
using BudgetManager.Application.Features.Budget.UpdateDashboardPreferences;
using BudgetManager.Web.Models.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace BudgetManager.Web.Controllers;

public class HomeController(ILogger<HomeController> logger) : Controller()
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromServices] ISender sender)
    {
        return View(await sender.Send(new GetDashboardQuery(), HttpContext.RequestAborted));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDashboardPreferences([FromBody] IReadOnlyList<DashboardCardSettings> cards,
        [FromServices] ISender sender)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        try
        {
            var versions = await sender.Send(new UpdateDashboardPreferencesCommand(cards), HttpContext.RequestAborted);
            return Json(versions);
        }
        catch (BadRequestException)
        {
            return BadRequest();
        }
        catch (ConcurrencyException)
        {
            return Conflict();
        }
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        var statusCode =
            exceptionFeature?.Error switch
            {
                BadRequestException =>
                    StatusCodes.Status400BadRequest,

                UnauthenticatedException =>
                    StatusCodes.Status401Unauthorized,

                ForbiddenAccessException =>
                    StatusCodes.Status403Forbidden,

                NotFoundException =>
                    StatusCodes.Status404NotFound,

                ConcurrencyException =>
                    StatusCodes.Status409Conflict,

                _ =>
                    StatusCodes.Status500InternalServerError
            };

        if (exceptionFeature?.Error is Exception exception)
        {
            if (statusCode >= 500)
                logger.LogError(exception, "Unhandled exception while processing {Path}.", exceptionFeature.Path);
            else
                logger.LogWarning(exception, "Request failed with status code {StatusCode} on {Path}.", statusCode, exceptionFeature.Path);
        }

        Response.StatusCode = statusCode;

        return View(new ErrorModel(Activity.Current?.Id ?? HttpContext.TraceIdentifier, statusCode));
    }
}
