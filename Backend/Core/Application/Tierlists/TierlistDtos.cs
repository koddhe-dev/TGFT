namespace Application.Tierlists;

// ---- Augment tierlist -------------------------------------------------------

/// <summary>One augment ranked in the group's S/A/B/C/X tierlist. `Rarity` (1 silver, 2 gold,
/// 3 prismatic) comes from augment.tier and only drives the front rarity filter — it is not the rank.</summary>
public sealed record AugmentTierDto(
    long AugmentId, string DdragonId, string Name, string? ImagePath, int? Rarity,
    string Tier, int SortOrder, string? Note);

public sealed record AugmentTiersWriteDto(long GameVersionId, IReadOnlyList<AugmentTierRowDto> Augments);

public sealed record AugmentTierRowDto(long AugmentId, string Tier, int SortOrder, string? Note);

// ---- Item tierlist ----------------------------------------------------------

/// <summary>One item ranked in a category's S/A/B/C/X tierlist. `Category` comes from item.category
/// (craftable / emblem / artifact) and routes the item to its sub-tab.</summary>
public sealed record ItemTierDto(
    long ItemId, string DdragonId, string Name, string? ImagePath, string? Category,
    string Tier, int SortOrder, string? Note);

/// <summary>Replaces the ranking of a single item category (the other categories stay untouched).</summary>
public sealed record ItemTiersWriteDto(long GameVersionId, string Category, IReadOnlyList<ItemTierRowDto> Items);

public sealed record ItemTierRowDto(long ItemId, string Tier, int SortOrder, string? Note);
