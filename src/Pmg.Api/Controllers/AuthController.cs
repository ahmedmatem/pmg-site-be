using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pmg.Application;

namespace Pmg.Api.Controllers;

[ApiController, Route("api/v1/auth")]
public sealed class AuthController(IAccounts accounts, IAntiforgery csrf, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        var tokens = csrf.GetAndStoreTokens(HttpContext);
        Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, Path = "/", SameSite = SameSiteMode.Strict,
            Secure = !environment.IsDevelopment() || Request.IsHttps
        });
        return NoContent();
    }

    [HttpPost("login"), EnableRateLimiting("Login")]
    public async Task<IActionResult> SignIn(Login input)
    {
        await accounts.LoginAsync(input);
        return NoContent();
    }

    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout()
    {
        await accounts.LogoutAsync();
        return NoContent();
    }

    [HttpGet("me"), Authorize]
    public Task<CurrentUser> Me() => accounts.MeAsync(User);
}
