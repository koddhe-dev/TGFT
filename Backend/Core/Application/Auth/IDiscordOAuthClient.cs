namespace Application.Auth;

/// <summary>Port for the Discord OAuth2 web flow (HttpClient impl in Infrastructure).</summary>
public interface IDiscordOAuthClient
{
    /// <summary>URL to redirect the browser to (authorize endpoint) for the given anti-CSRF state.</summary>
    string BuildAuthorizeUrl(string state);

    /// <summary>Exchange the authorization code for a token and fetch the Discord user (identify scope).</summary>
    Task<DiscordUserInfo> ExchangeCodeAsync(string code, CancellationToken ct = default);
}
