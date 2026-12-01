using System.Data;
using Application.Discord;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Discord;

/// <summary>Dapper store for the Discord channel/message mapping (ADR 0010).</summary>
public sealed class DiscordMappingRepository(IDbConnectionFactory connectionFactory) : IDiscordMappingRepository
{
    // BIGINT UNSIGNED -> UInt64. channel_id / message_id are Discord snowflakes (kept unsigned).
    private sealed record ChannelRow(ulong Id, ulong GameVersionId, string Kind, ulong? CompId, ulong ChannelId);
    private sealed record MessageRow(ulong Id, ulong ChannelId, ulong MessageId, ulong? CompId);

    private const string ChannelSelect =
        "SELECT id AS Id, game_version_id AS GameVersionId, kind AS Kind, comp_id AS CompId, channel_id AS ChannelId FROM discord_channel_map";

    public async Task<IReadOnlyList<ChannelMapDto>> ListChannelMapsAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ChannelRow>(
            $"{ChannelSelect} WHERE game_version_id = @gameVersionId;", new { gameVersionId });
        return rows.Select(ToDto).ToList();
    }

    public async Task<ChannelMapDto> UpsertChannelMapAsync(ChannelMapWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        // UNIQUE(game_version_id, kind, comp_key) — comp_key is generated (COALESCE(comp_id, 0)).
        await conn.ExecuteAsync(
            """
            INSERT INTO discord_channel_map (game_version_id, kind, comp_id, channel_id)
            VALUES (@GameVersionId, @Kind, @CompId, @ChannelId)
            ON DUPLICATE KEY UPDATE channel_id = VALUES(channel_id);
            """,
            new { dto.GameVersionId, dto.Kind, dto.CompId, dto.ChannelId });

        ChannelRow row = await conn.QuerySingleAsync<ChannelRow>(
            $"{ChannelSelect} WHERE game_version_id = @GameVersionId AND kind = @Kind AND comp_key = COALESCE(@CompId, 0);",
            new { dto.GameVersionId, dto.Kind, dto.CompId });
        return ToDto(row);
    }

    public async Task<bool> DeleteChannelMapAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM discord_channel_map WHERE id = @id;", new { id });
        return affected > 0;
    }

    public async Task<IReadOnlyList<PublishedMessageDto>> ListPublishedMessagesAsync(ulong channelId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MessageRow>(
            """
            SELECT id AS Id, channel_id AS ChannelId, message_id AS MessageId, comp_id AS CompId
            FROM discord_published_message WHERE channel_id = @channelId ORDER BY posted_at, id;
            """,
            new { channelId });
        return rows.Select(r => new PublishedMessageDto((long)r.Id, r.ChannelId, r.MessageId,
            r.CompId is null ? null : (long)r.CompId)).ToList();
    }

    public async Task<PublishedMessageDto> AddPublishedMessageAsync(PublishedMessageWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        long id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO discord_published_message (channel_id, message_id, comp_id)
            VALUES (@ChannelId, @MessageId, @CompId);
            SELECT LAST_INSERT_ID();
            """,
            new { dto.ChannelId, dto.MessageId, dto.CompId });
        return new PublishedMessageDto(id, dto.ChannelId, dto.MessageId, dto.CompId);
    }

    public async Task DeletePublishedMessagesByChannelAsync(ulong channelId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("DELETE FROM discord_published_message WHERE channel_id = @channelId;", new { channelId });
    }

    private static ChannelMapDto ToDto(ChannelRow r) =>
        new((long)r.Id, (long)r.GameVersionId, r.Kind, r.CompId is null ? null : (long)r.CompId, r.ChannelId);
}
