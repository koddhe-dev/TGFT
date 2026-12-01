using Application.Auth;
using Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Auth;

/// <summary>Discord OAuth2 web flow + session management (see Prompt n°1). No bot involvement.</summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IDiscordOAuthClient oauth,
    LoginWithDiscord loginWithDiscord,
    IUserRepository users,
    SessionTokenService tokens) : ControllerBase
{
    private const string StateCookie = "tgft_oauth_state";

    /// <summary>Redirect the browser to Discord's authorize page (anti-CSRF state in a cookie).</summary>
    [HttpGet("login")]
    public IActionResult Login()
    {
        string state = Guid.NewGuid().ToString("N");
        Response.Cookies.Append(StateCookie, state, StateCookieOptions());
        return Redirect(oauth.BuildAuthorizeUrl(state));
    }

    /// <summary>OAuth2 redirect target: verify state, upsert the user, issue the session, back to the SPA.</summary>
    [HttpGet("callback")]
    public async Task<IActionResult> Callback([FromQuery] string? code, [FromQuery] string? state, CancellationToken ct)
    {
        string? expected = Request.Cookies[StateCookie];
        Response.Cookies.Delete(StateCookie, StateCookieOptions());
        if (string.IsNullOrEmpty(code))
            return BadRequest("Missing authorization code.");
        if (string.IsNullOrEmpty(state) || state != expected)
            return BadRequest("Invalid OAuth state.");

        User user;
        try
        {
            user = await loginWithDiscord.ExecuteAsync(code, ct);
        }
        catch (UserBlockedException)
        {
            // Refused access: no session, back to the login page with a flag it can show.
            return Redirect("/login?error=blocked");
        }
        IssueSession(user);
        return Redirect("/");
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(SessionTokenService.CookieName, SessionCookieOptions());
        return Ok();
    }

    /// <summary>The signed-in user, or 401 when the session is missing/expired.</summary>
    [Authorize(Policy = AuthPolicies.Member)]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        long? id = User.UserId();
        if (id is null) return Unauthorized();
        User? user = await users.GetByIdAsync(id.Value, ct);
        return user is null ? Unauthorized() : Ok(user.ToCurrentDto());
    }

    private void IssueSession(User user) =>
        Response.Cookies.Append(SessionTokenService.CookieName, tokens.Issue(user), SessionCookieOptions());

    // Secure is bound to the request scheme: cookies become Secure automatically behind HTTPS
    // (prod) while still working over plain HTTP in local dev / TLS-less docker.
    private CookieOptions SessionCookieOptions() => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = Request.IsHttps,
        Path = "/",
        Expires = DateTimeOffset.UtcNow.Add(SessionTokenService.Lifetime),
    };

    private CookieOptions StateCookieOptions() => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = Request.IsHttps,
        Path = "/api/auth",
        Expires = DateTimeOffset.UtcNow.AddMinutes(10),
    };
}
