using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BudgetManager.Web.Tests.Startup;

[AllowAnonymous]
public sealed class StartupProbeController : Controller
{
    [HttpGet]
    [EnableRateLimiting("login")]
    public IActionResult Login() => Ok();

    [HttpGet]
    [EnableRateLimiting("email-security")]
    public IActionResult EmailSecurity() => Ok();

    [HttpGet]
    public IActionResult Fail() => throw new InvalidOperationException("Controlled request failure.");
}
