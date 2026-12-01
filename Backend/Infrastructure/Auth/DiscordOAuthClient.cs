using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Web;
using Application.Auth;
using Microsoft.Extensions.Options;

namespace Infrastructure.Auth;

/// <summary>Discord OAuth2 web flow over HttpClient: authorize URL, code exchange, identify fetch.</summary>
public sealed class DiscordOAuthClient(HttpClient http, IOptions<DiscordOAuthOptions> options) : IDiscordOAuthClient
{
    private const string Authorize = "https://discord.com/oauth2/authorize";
    private const string TokenEndpoint = "https://discord.com/api/oauth2/token";
    private const string MeEndpoint = "https://discord.com/api/users/@me";

    private readonly DiscordOAuthOptions _opt = options.Value;

    public string BuildAuthorizeUrl(string state)
    {
        var q = HttpUtility.ParseQueryString(string.Empty);
        q["client_id"] = _opt.ClientId;
        q["redirect_uri"] = _opt.RedirectUri;
        q["response_type"] = "code";
        q["scope"] = "identify";
        q["state"] = state;
        q["prompt"] = "none";
        return $"{Authorize}?{q}";
    }

    public async Task<DiscordUserInfo> ExchangeCodeAsync(string code, CancellationToken ct = default)
    {
        using var tokenReq = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _opt.ClientId,
                ["client_secret"] = _opt.ClientSecret,
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _opt.RedirectUri,
            }),
        };
        using HttpResponseMessage tokenRes = await http.SendAsync(tokenReq, ct);
        tokenRes.EnsureSuccessStatusCode();
        TokenResponse? token = await tokenRes.Content.ReadFromJsonAsync<TokenResponse>(ct);
        if (token?.AccessToken is null)
            throw new InvalidOperationException("Discord token exchange returned no access_token.");

        using var meReq = new HttpRequestMessage(HttpMethod.Get, MeEndpoint);
        meReq.Headers.Authorization = new AuthenticationHeaderValue(token.TokenType ?? "Bearer", token.AccessToken);
        using HttpResponseMessage meRes = await http.SendAsync(meReq, ct);
        meRes.EnsureSuccessStatusCode();
        DiscordMe? me = await meRes.Content.ReadFromJsonAsync<DiscordMe>(ct);
        if (me is null || !ulong.TryParse(me.Id, out ulong discordId))
            throw new InvalidOperationException("Discord /users/@me returned an invalid payload.");

        // global_name (display name) when set, else the legacy username.
        string username = !string.IsNullOrWhiteSpace(me.GlobalName) ? me.GlobalName! : me.Username ?? me.Id;
        return new DiscordUserInfo(discordId, username, me.Avatar);
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("token_type")] string? TokenType);

    private sealed record DiscordMe(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("username")] string? Username,
        [property: JsonPropertyName("global_name")] string? GlobalName,
        [property: JsonPropertyName("avatar")] string? Avatar);
}
