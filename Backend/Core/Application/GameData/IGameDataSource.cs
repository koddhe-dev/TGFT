namespace Application.GameData;

/// <summary>
/// Source-agnostic provider of raw TFT roster data (units + the traits they carry) for one set.
/// The concrete adapter (CommunityDragon teamplanner, a future source, or a local fallback file)
/// lives in Infrastructure; the sync service depends only on this port. See ADR 0012.
/// </summary>
public interface IGameDataSource
{
    /// <summary>
    /// Fetches and normalises the configured set. Fails loudly (throws) if the set cannot be
    /// resolved — e.g. the source has not published the target set key yet — so a CLI sync exits
    /// non-zero rather than silently wiping the cache.
    /// </summary>
    Task<GameDataSourceResult> FetchAsync(CancellationToken ct = default);
}

/// <summary>
/// One set's normalised roster plus the provenance that produced it. Provenance is persisted on
/// <c>game_version</c> so the DB records which patchline/status the current rows came from.
/// </summary>
/// <param name="Patchline">CommunityDragon patchline the data was read from (preview vs. live).</param>
/// <param name="SetKey">Set key selected from the source (from config).</param>
/// <param name="SetPrefix">Canonical asset prefix for the set (from config), for diagnostics/labelling.</param>
/// <param name="Status">Lifecycle of this data (preview vs. live).</param>
/// <param name="Provisional">True when the data is a pre-release preview (status != "live").</param>
/// <param name="SetNumber">Numeric set number parsed from the set key (18), for the set label.</param>
public sealed record GameDataSourceResult(
    string Patchline,
    string SetKey,
    string SetPrefix,
    string Status,
    bool Provisional,
    int SetNumber,
    IReadOnlyList<SourceUnit> Units,
    IReadOnlyList<SourceTrait> Traits);

/// <param name="CanonicalId">Source identity (character_id). On preview it is an obfuscated codename;
/// at launch it becomes the released id. Upserts key on it (ADR 0012).</param>
/// <param name="Cost">Champion cost/tier 1..5.</param>
/// <param name="TraitNames">Display names of the traits this unit carries.</param>
/// <param name="SquareIconUrl">Fully-resolved CDN URL of the square icon, or null.</param>
/// <param name="SplashUrl">Fully-resolved CDN URL of the splash art, or null.</param>
public sealed record SourceUnit(
    string CanonicalId,
    string Name,
    int Cost,
    IReadOnlyList<string> TraitNames,
    string? SquareIconUrl,
    string? SplashUrl);

/// <param name="CanonicalId">Source trait id (used as ddragon_id).</param>
/// <param name="Name">Trait display name (unit→trait links resolve by name).</param>
public sealed record SourceTrait(string CanonicalId, string Name);
