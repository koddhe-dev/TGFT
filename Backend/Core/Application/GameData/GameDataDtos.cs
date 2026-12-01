namespace Application.GameData;

/// <summary>A cached game entity exposed to clients (unit / trait / item / augment).</summary>
/// <param name="DdragonId">Canonical Riot apiName, e.g. "TFT17_Xayah" (ADR 0003).</param>
/// <param name="Cost">Champion cost (units only), else null.</param>
/// <param name="ImagePath">Path relative to /images (served statically), or null if no icon.</param>
/// <param name="Traits">Trait names this unit belongs to (units only), else null.</param>
/// <param name="Thresholds">Synergy breakpoints (traits only), lowest first; else null.</param>
/// <param name="Category">Item bucket (component/craftable/radiant/artifact/emblem/support/other); items only.</param>
/// <param name="Tier">Augment tier (1 silver, 2 gold, 3 prismatic); augments only.</param>
public sealed record GameEntityDto(
    string DdragonId,
    string Name,
    int? Cost,
    string? ImagePath,
    IReadOnlyList<string>? Traits,
    IReadOnlyList<TraitThresholdDto>? Thresholds = null,
    string? Category = null,
    int? Tier = null,
    string? AbilityName = null,
    string? AbilityDesc = null,
    string? Description = null,
    // Local DB id — needed by the comps hub to reference units/items/augments (ADR 0007).
    long Id = 0);

/// <summary>A synergy breakpoint: units needed and the tier style (1 bronze…5 prismatic, 6 unique).</summary>
public sealed record TraitThresholdDto(int MinUnits, int Style);

/// <summary>Current-set game data for the builder.</summary>
/// <param name="Status">Data lifecycle: "live" or "pbe_preview" (ADR 0012); null for legacy rows.</param>
/// <param name="Provisional">True for a pre-release preview — the UI can badge it accordingly.</param>
public sealed record GameDataDto(
    long GameVersionId,
    string Version,
    string SetLabel,
    IReadOnlyList<GameEntityDto> Units,
    IReadOnlyList<GameEntityDto> Traits,
    IReadOnlyList<GameEntityDto> Items,
    IReadOnlyList<GameEntityDto> Augments,
    string? Status = null,
    bool Provisional = false);
