namespace Application.Comps;

// ---- Comp guide (the single source of truth) --------------------------------

/// <summary>A comp as shown in the tierlist (lightweight). Tags feed the (future) filtering.</summary>
public sealed record CompListItemDto(
    long Id, string Name, string Tier, int SortOrder,
    string? IconDdragonId, string? IconName, string? IconImagePath, int UnitCount,
    IReadOnlyList<string> Tags);

/// <summary>The full guide: board, items per carry, in-guide item/augment tierlists, tags, texts.</summary>
public sealed record CompDetailDto(
    long Id, long GameVersionId, string Name, string Tier, int SortOrder,
    long? IconUnitId, string? IconDdragonId, string? IconImagePath,
    string? Rationale, string? Notes, string? Tips,
    IReadOnlyList<string> Tags,
    IReadOnlyList<CompUnitDto> Units,
    IReadOnlyList<CompItemTierDto> ItemTiers,
    IReadOnlyList<CompAugmentDto> Augments);

public sealed record CompUnitDto(
    long Id, long UnitId, string DdragonId, string Name, int? Cost, string? ImagePath,
    int StarLevel, bool IsCarry, string? BoardPos, IReadOnlyList<CompItemDto> Items);

public sealed record CompItemDto(long ItemId, string DdragonId, string Name, string? ImagePath, int Priority);

/// <summary>One item classed in the comp's own item tierlist (independent from BiS per carry).</summary>
public sealed record CompItemTierDto(
    long ItemId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);

/// <summary>One augment classed in the comp's augment tierlist (the only augment input, ADR 0008).</summary>
public sealed record CompAugmentDto(
    long AugmentId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);

// ---- Write payloads ---------------------------------------------------------

public sealed record CompWriteDto(
    long GameVersionId, string Name, string Tier, long? IconUnitId,
    string? Rationale, string? Notes, string? Tips,
    IReadOnlyList<string> Tags,
    IReadOnlyList<CompUnitWriteDto> Units,
    IReadOnlyList<CompItemTierWriteDto> ItemTiers,
    IReadOnlyList<CompAugmentWriteDto> Augments);

public sealed record CompUnitWriteDto(
    long UnitId, int StarLevel, bool IsCarry, string? BoardPos, IReadOnlyList<CompItemWriteDto> Items);

public sealed record CompItemWriteDto(long ItemId, int Priority);

public sealed record CompItemTierWriteDto(long ItemId, string Tier, int SortOrder);

public sealed record CompAugmentWriteDto(long AugmentId, string Tier, int SortOrder);

/// <summary>One row of a drag-and-drop reorder (tier + position within the tier).</summary>
public sealed record CompOrderDto(long Id, string Tier, int SortOrder);

// ---- Conditions view --------------------------------------------------------

/// <summary>Conditions grouped by trigger item (one flowchart column per item).</summary>
public sealed record ConditionGroupDto(
    long TriggerItemId, string TriggerDdragonId, string TriggerName, string? TriggerImagePath,
    IReadOnlyList<ConditionEntryDto> Comps);

public sealed record ConditionEntryDto(
    long Id, long CompId, string CompName, string? CompIconImagePath,
    string ContextualTier, string? Note, int SortOrder);

public sealed record ConditionWriteDto(
    long GameVersionId, long TriggerItemId, long CompId, string ContextualTier, string? Note, int SortOrder);

// ---- Early game view --------------------------------------------------------

public sealed record EarlyBoardDto(
    long Id, long GameVersionId, string Name, string Tier, string? Note, int SortOrder,
    IReadOnlyList<EarlyUnitDto> Units, IReadOnlyList<EarlyCompLinkDto> Comps);

public sealed record EarlyUnitDto(
    long UnitId, string DdragonId, string Name, string? ImagePath, int StarLevel, string? BoardPos);

public sealed record EarlyCompLinkDto(
    long CompId, string CompName, string? CompIconImagePath, string CompTier, int ImportanceOrder);

public sealed record EarlyBoardWriteDto(
    long GameVersionId, string Name, string Tier, string? Note,
    IReadOnlyList<EarlyUnitWriteDto> Units, IReadOnlyList<EarlyCompLinkWriteDto> Comps);

public sealed record EarlyUnitWriteDto(long UnitId, int StarLevel, string? BoardPos);

public sealed record EarlyCompLinkWriteDto(long CompId, int ImportanceOrder);

// ---- Holdings tierlist ------------------------------------------------------

public sealed record HoldingDto(
    long UnitId, string DdragonId, string Name, string? ImagePath, int? Cost,
    string Tier, int SortOrder, string? Note);

public sealed record HoldingsWriteDto(long GameVersionId, IReadOnlyList<HoldingWriteDto> Holdings);

public sealed record HoldingWriteDto(long UnitId, string Tier, int SortOrder, string? Note);
