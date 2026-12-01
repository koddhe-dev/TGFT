namespace Infrastructure.GameData;

/// <summary>
/// THE single switch between a PBE preview and the live set (ADR 0012). Bound from config section
/// "GameDataSource"; every value is overridable by an env var (GameDataSource__Patchline, …).
///
/// No set number, source URL, set key, or prefix is hard-coded anywhere else in the codebase:
/// launching Set 18 on live is a config-only change (patchline pbe -> latest, status pbe_preview
/// -> live). See the launch runbook in ADR 0012.
/// </summary>
public sealed class GameDataSourceOptions
{
    /// <summary>CommunityDragon patchline. "pbe" during preview, "latest" once the set is live.</summary>
    public string Patchline { get; set; } = "pbe";

    /// <summary>Set key to select from the (multi-set) teamplanner file, e.g. "TFTSet18".</summary>
    public string SetKey { get; set; } = "TFTSet18";

    /// <summary>Canonical asset prefix for the set, e.g. "TFT18_". Used for labelling + a config guard.</summary>
    public string SetPrefix { get; set; } = "TFT18_";

    /// <summary>Data lifecycle marker persisted on game_version: "pbe_preview" -> later "live".</summary>
    public string Status { get; set; } = "pbe_preview";

    /// <summary>
    /// Optional path to a hand-made fallback dataset used ONLY if the source lacks <see cref="SetKey"/>
    /// (e.g. the PBE file has not been regenerated yet). Empty = no fallback, fail loudly. See ADR 0012 §6.
    /// </summary>
    public string FallbackFile { get; set; } = "";
}
