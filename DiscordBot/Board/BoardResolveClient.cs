using System.Net.Http.Json;
using System.Text.Json;
using System.Web;

namespace Bot.Board;

/// <summary>
/// Asks the API to decode a scenario URL into drawable boards (Prompt n°2 annexe). The bot only
/// renders; the codec + game data live in the API (single source of truth).
/// </summary>
public sealed class BoardResolveClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ResolvedScenario?> ResolveAsync(string scenarioUrl, CancellationToken ct = default)
    {
        string query = ExtractBoardQuery(scenarioUrl);
        if (query.Length == 0) return null;
        return await http.GetFromJsonAsync<ResolvedScenario>($"/api/board/resolve?{query}", Json, ct);
    }

    /// <summary>Keep only the board params (b/a/eb/ea) from the URL's query string.</summary>
    private static string ExtractBoardQuery(string url)
    {
        int q = url.IndexOf('?');
        string queryString = q >= 0 ? url[(q + 1)..] : url;
        var parsed = HttpUtility.ParseQueryString(queryString);

        var kept = new List<string>();
        foreach (string key in new[] { "b", "a", "eb", "ea" })
        {
            string? value = parsed[key];
            if (!string.IsNullOrEmpty(value)) kept.Add($"{key}={HttpUtility.UrlEncode(value)}");
        }
        return string.Join('&', kept);
    }
}
