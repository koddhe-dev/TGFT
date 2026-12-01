using Domain.Users;

namespace Application.Discord;

/// <summary>Persisted Discord channel/message mapping (ADR 0010). Dapper impl in Infrastructure.
/// The bot reaches this only through the API — it never touches the DB.</summary>
public interface IDiscordMappingRepository
{
    Task<IReadOnlyList<ChannelMapDto>> ListChannelMapsAsync(long gameVersionId, CancellationToken ct = default);

    /// <summary>Insert or update the channel bound to (game version, kind, comp) — idempotent.</summary>
    Task<ChannelMapDto> UpsertChannelMapAsync(ChannelMapWriteDto dto, CancellationToken ct = default);

    Task<bool> DeleteChannelMapAsync(long id, CancellationToken ct = default);

    Task<IReadOnlyList<PublishedMessageDto>> ListPublishedMessagesAsync(ulong channelId, CancellationToken ct = default);

    Task<PublishedMessageDto> AddPublishedMessageAsync(PublishedMessageWriteDto dto, CancellationToken ct = default);

    /// <summary>Forget every message the bot recorded for a channel (after it deleted them on Discord).</summary>
    Task DeletePublishedMessagesByChannelAsync(ulong channelId, CancellationToken ct = default);
}

/// <summary>Lightweight bot-facing reads (role resolution, current version, ranked augments/items).</summary>
public interface IBotDataRepository
{
    /// <summary>Applicative role for a Discord id, or null when the user never signed in.</summary>
    Task<Role?> GetRoleByDiscordIdAsync(ulong discordId, CancellationToken ct = default);

    Task<BotVersionDto?> GetCurrentVersionAsync(CancellationToken ct = default);

    /// <summary>Resolve a game version: the given id, or the current one when it is 0 (0 = "current").</summary>
    async Task<long> ResolveVersionAsync(long gameVersionId, CancellationToken ct = default)
    {
        if (gameVersionId > 0) return gameVersionId;
        BotVersionDto? current = await GetCurrentVersionAsync(ct);
        return current?.GameVersionId ?? 0;
    }

    /// <summary>All augments of a game version, left-joined with their manual tier rank.</summary>
    Task<IReadOnlyList<BotAugmentDto>> ListAugmentsAsync(long gameVersionId, CancellationToken ct = default);

    /// <summary>All items of a game version, left-joined with their manual tier rank.</summary>
    Task<IReadOnlyList<BotItemDto>> ListItemsAsync(long gameVersionId, CancellationToken ct = default);
}
