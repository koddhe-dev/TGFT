namespace Infrastructure.Auth;

/// <summary>
/// Discord OAuth2 config, one app per instance (mono-tenant). Bound from flat env vars
/// DISCORD_CLIENT_ID / DISCORD_CLIENT_SECRET / DISCORD_REDIRECT_URI. Never hard-coded (CLAUDE.md).
/// </summary>
public sealed class DiscordOAuthOptions
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    /// <summary>Absolute URL of GET /api/auth/callback, must match the Discord app config exactly.</summary>
    public string RedirectUri { get; set; } = "";
}
