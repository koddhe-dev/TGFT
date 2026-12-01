using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Application.GameData;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.GameData;

/// <summary>
/// <see cref="IGameDataSource"/> backed by CommunityDragon's lightweight per-unit teamplanner file
/// (ADR 0012). The file is a JSON object keyed by set ("TFTSet17", "TFTSet18", …) and CDragon serves
/// both live and PBE from the same path shape, differing only by patchline — so switching PBE -> live
/// is a config change (<see cref="GameDataSourceOptions.Patchline"/>), never a code change.
///
/// Scope: units + the distinct traits they carry. Items, augments and trait breakpoints are NOT in
/// this feed and are intentionally left for a later source (ADR 0012 §4).
/// </summary>
public sealed partial class CDragonTeamplannerSource(
    HttpClient http,
    IOptions<GameDataSourceOptions> options,
    ILogger<CDragonTeamplannerSource> logger) : IGameDataSource
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly GameDataSourceOptions _opt = options.Value;

    /// <summary>Path shape is fixed across patchlines; only the patchline segment varies (ADR 0012).</summary>
    private static string TeamplannerUrl(string patchline) =>
        $"https://raw.communitydragon.org/{patchline}/plugins/rcp-be-lol-game-data/global/default/v1/tftchampions-teamplanner.json";

    /// <summary>Base under which "/lol-game-data/assets/…" icon paths resolve, for the same patchline.</summary>
    private static string AssetBase(string patchline) =>
        $"https://raw.communitydragon.org/{patchline}/plugins/rcp-be-lol-game-data/global/default";

    public async Task<GameDataSourceResult> FetchAsync(CancellationToken ct = default)
    {
        Dictionary<string, List<TeamplannerUnit>>? root;
        string url = TeamplannerUrl(_opt.Patchline);
        try
        {
            await using Stream s = await http.GetStreamAsync(url, ct);
            root = await JsonSerializer.DeserializeAsync<Dictionary<string, List<TeamplannerUnit>>>(s, Json, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            root = TryLoadFallback()
                ?? throw new InvalidOperationException(
                    $"Could not read the teamplanner feed at {url}: {ex.Message}", ex);
        }

        if (root is null || root.Count == 0)
            root = TryLoadFallback()
                ?? throw new InvalidOperationException($"Teamplanner feed at {url} was empty.");

        return Normalize(root, _opt, logger);
    }

    /// <summary>
    /// Pure normalisation from the raw teamplanner map to <see cref="GameDataSourceResult"/>. Kept
    /// static and network-free so the same code path can be exercised against saved PBE and live
    /// samples in tests (ADR 0012 acceptance).
    /// </summary>
    internal static GameDataSourceResult Normalize(
        Dictionary<string, List<TeamplannerUnit>> root, GameDataSourceOptions opt, ILogger logger)
    {
        if (!root.TryGetValue(opt.SetKey, out List<TeamplannerUnit>? raw) || raw is null)
        {
            // Fail loudly: a missing key means a misconfigured set OR the source has not regenerated
            // the file for this set yet. Never fall through to another set's roster.
            throw new InvalidOperationException(
                $"Set key '{opt.SetKey}' not found in the teamplanner feed. " +
                $"Available keys: {string.Join(", ", root.Keys)}. " +
                "Check GameDataSource:SetKey / :Patchline, or wait for the PBE file to regenerate.");
        }

        string assetBase = AssetBase(opt.Patchline);
        List<SourceUnit> units = raw
            .Where(u => !string.IsNullOrWhiteSpace(u.CharacterId))
            .Select(u => new SourceUnit(
                u.CharacterId,
                string.IsNullOrWhiteSpace(u.DisplayName) ? u.CharacterId : u.DisplayName,
                u.Tier,
                u.Traits.Select(t => t.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList(),
                ResolveIconUrl(assetBase, u.SquareIconPath),
                ResolveIconUrl(assetBase, u.SquareSplashIconPath)))
            .ToList();

        // Distinct traits carried by these units (by trait id). No icons/thresholds in this feed.
        List<SourceTrait> traits = raw
            .SelectMany(u => u.Traits)
            .Where(t => !string.IsNullOrWhiteSpace(t.Id) && !string.IsNullOrWhiteSpace(t.Name))
            .GroupBy(t => t.Id)
            .Select(g => new SourceTrait(g.Key, g.First().Name))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        // Config guard: the PBE roster uses obfuscated codenames (DA_18_Xayah) but its ASSET paths
        // still carry the real prefix (TFT18_). If none of the icon paths contain SetPrefix, the
        // config almost certainly points at the wrong set/patchline — surface it rather than sync junk.
        if (!string.IsNullOrEmpty(opt.SetPrefix) &&
            !raw.Any(u => (u.SquareIconPath ?? "").Contains(opt.SetPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogWarning(
                "No icon path in set {SetKey} contains the expected prefix {Prefix}; " +
                "GameDataSource config may be pointing at the wrong set or patchline.",
                opt.SetKey, opt.SetPrefix);
        }

        int setNumber = ParseSetNumber(opt.SetKey);
        bool provisional = !string.Equals(opt.Status, "live", StringComparison.OrdinalIgnoreCase);

        logger.LogInformation(
            "Teamplanner normalise: {SetKey} @ {Patchline} -> {Units} units, {Traits} traits (status {Status}).",
            opt.SetKey, opt.Patchline, units.Count, traits.Count, opt.Status);

        return new GameDataSourceResult(
            opt.Patchline, opt.SetKey, opt.SetPrefix, opt.Status, provisional, setNumber, units, traits);
    }

    /// <summary>
    /// "/lol-game-data/assets/ASSETS/Characters/X/…jpg" -> lowercased CDN URL under the patchline base.
    /// Verified against the live service (ADR 0012); the leading "/lol-game-data/assets/" maps to
    /// "…/global/default/".
    /// </summary>
    private static string? ResolveIconUrl(string assetBase, string? assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return null;
        string rel = assetPath.ToLowerInvariant();
        const string marker = "/lol-game-data/assets/";
        int i = rel.IndexOf(marker, StringComparison.Ordinal);
        rel = i >= 0 ? rel[(i + marker.Length)..] : rel.TrimStart('/');
        return $"{assetBase}/{rel}";
    }

    private static int ParseSetNumber(string setKey)
    {
        Match m = SetNumberRegex().Match(setKey);
        return m.Success ? int.Parse(m.Value) : 0;
    }

    private Dictionary<string, List<TeamplannerUnit>>? TryLoadFallback()
    {
        if (string.IsNullOrWhiteSpace(_opt.FallbackFile) || !File.Exists(_opt.FallbackFile))
            return null;
        logger.LogWarning("Loading game data from fallback file {File} (source unavailable).", _opt.FallbackFile);
        string text = File.ReadAllText(_opt.FallbackFile);
        return JsonSerializer.Deserialize<Dictionary<string, List<TeamplannerUnit>>>(text, Json);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex SetNumberRegex();

    // --- Raw teamplanner DTOs (snake_case) ---------------------------------------------------------

    internal sealed class TeamplannerUnit
    {
        [JsonPropertyName("character_id")] public string CharacterId { get; set; } = "";
        [JsonPropertyName("display_name")] public string? DisplayName { get; set; }
        [JsonPropertyName("tier")] public int Tier { get; set; }
        [JsonPropertyName("traits")] public List<TeamplannerTrait> Traits { get; set; } = [];
        [JsonPropertyName("squareIconPath")] public string? SquareIconPath { get; set; }
        [JsonPropertyName("squareSplashIconPath")] public string? SquareSplashIconPath { get; set; }
    }

    internal sealed class TeamplannerTrait
    {
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("amount")] public int Amount { get; set; }
    }
}
