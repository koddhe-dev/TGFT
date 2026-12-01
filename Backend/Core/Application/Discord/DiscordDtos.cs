namespace Application.Discord;

// ---- Channel mapping (idempotent structure, ADR 0010) -----------------------

/// <summary>A Discord channel the bot manages: a tierlist channel or a per-comp guide channel.</summary>
public sealed record ChannelMapDto(long Id, long GameVersionId, string Kind, long? CompId, ulong ChannelId);

public sealed record ChannelMapWriteDto(long GameVersionId, string Kind, long? CompId, ulong ChannelId);

// ---- Published messages (targeted update/delete, ADR 0010) ------------------

/// <summary>A message the bot itself posted — tracked so a rebuild deletes only its own messages.</summary>
public sealed record PublishedMessageDto(long Id, ulong ChannelId, ulong MessageId, long? CompId);

public sealed record PublishedMessageWriteDto(ulong ChannelId, ulong MessageId, long? CompId);

// ---- Bot-facing reference data (autocomplete + /augment, /item) -------------

/// <summary>An augment with its manual tierlist rank (null when unranked). `Rarity` = augment.tier
/// (1 silver, 2 gold, 3 prismatic); `Tier` = the S/A/B/C/X theorycraft rank.</summary>
public sealed record BotAugmentDto(long AugmentId, string DdragonId, string Name, string? ImagePath, int? Rarity, string? Tier);

/// <summary>An item with its manual tierlist rank (null when unranked) and its category.</summary>
public sealed record BotItemDto(long ItemId, string DdragonId, string Name, string? ImagePath, string? Category, string? Tier);

/// <summary>The current game version, so the bot can default to <c>is_current</c>.</summary>
public sealed record BotVersionDto(long GameVersionId, string SetLabel);
