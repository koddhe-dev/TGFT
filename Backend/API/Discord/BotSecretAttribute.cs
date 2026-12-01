using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Discord;

/// <summary>
/// Guards the bot-facing gateway (ADR 0010). The bot has no user session, so it authenticates with
/// the shared <c>BOT_INTERNAL_SECRET</c> in the <c>X-Bot-Secret</c> header (same secret as the
/// site→Discord export). Compose-internal traffic only.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class BotSecretAttribute : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Bot-Secret";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        string expected = config["BOT_INTERNAL_SECRET"] ?? "";
        string provided = context.HttpContext.Request.Headers[HeaderName].ToString();

        // Empty secret = misconfiguration; never authorize by an empty match.
        if (expected.Length == 0 || !string.Equals(provided, expected, StringComparison.Ordinal))
            context.Result = new UnauthorizedResult();
    }
}
