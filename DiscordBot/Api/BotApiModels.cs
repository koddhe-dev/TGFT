namespace Bot.Api;

// Mirrors of the API's bot-facing DTOs (ADR 0010). camelCase JSON via web defaults. The bot only
// ever consumes the API — these are read models, never DB rows.

public sealed record BotVersion(long GameVersionId, string SetLabel);

public sealed record BotAugment(long AugmentId, string DdragonId, string Name, string? ImagePath, int? Rarity, string? Tier);

public sealed record BotItem(long ItemId, string DdragonId, string Name, string? ImagePath, string? Category, string? Tier);

public sealed record BotRole(string? Role);

public sealed record CompListItem(
    long Id, string Name, string Tier, int SortOrder,
    string? IconDdragonId, string? IconName, string? IconImagePath, int UnitCount,
    IReadOnlyList<string> Tags);

public sealed record CompDetail(
    long Id, long GameVersionId, string Name, string Tier, int SortOrder,
    long? IconUnitId, string? IconDdragonId, string? IconImagePath,
    string? Rationale, string? Notes, string? Tips,
    IReadOnlyList<string> Tags,
    IReadOnlyList<CompUnit> Units,
    IReadOnlyList<CompItemTier> ItemTiers,
    IReadOnlyList<CompAugment> Augments);

public sealed record CompUnit(
    long Id, long UnitId, string DdragonId, string Name, int? Cost, string? ImagePath,
    int StarLevel, bool IsCarry, string? BoardPos, IReadOnlyList<CompItem> Items);

public sealed record CompItem(long ItemId, string DdragonId, string Name, string? ImagePath, int Priority);

public sealed record CompItemTier(long ItemId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);

public sealed record CompAugment(long AugmentId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);

// ----- Spotcheck (augment choice mini-game, ADR 0011) -----------------------
// Extra fields on the API DTO (createdAt, played) are ignored on deserialize.

public sealed record BotSpotcheckAugment(
    long AugmentId, string DdragonId, string Name, string? EffectText, string? ImagePath, int? Rarity);

public sealed record BotSpotcheckSlot(int SlotIndex, BotSpotcheckAugment First, BotSpotcheckAugment? Second);

public sealed record BotSpotcheckDetail(
    long Id, long GameVersionId, string Stage, string? Title, string? Prompt,
    IReadOnlyList<string> Images, IReadOnlyList<BotSpotcheckSlot> Slots, string? CreatedByName);

public sealed record ChannelMap(long Id, long GameVersionId, string Kind, long? CompId, ulong ChannelId);

public sealed record ChannelMapWrite(long GameVersionId, string Kind, long? CompId, ulong ChannelId);

public sealed record PublishedMessage(long Id, ulong ChannelId, ulong MessageId, long? CompId);

public sealed record PublishedMessageWrite(ulong ChannelId, ulong MessageId, long? CompId);
