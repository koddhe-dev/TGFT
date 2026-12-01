using System.Data;
using Application.Discord;
using Dapper;
using Domain.Users;
using Infrastructure.Persistence;

namespace Infrastructure.Discord;

/// <summary>Lightweight bot-facing reads (ADR 0010): role resolution, current version, ranked
/// augments/items. Read-only; the bot consumes these via /api/bot/**.</summary>
public sealed class BotDataRepository(IDbConnectionFactory connectionFactory) : IBotDataRepository
{
    private sealed record VersionRow(ulong Id, string SetLabel);
    // augment.tier (rarity) is TINYINT UNSIGNED -> Byte; the manual rank is an ENUM string (nullable).
    private sealed record AugmentRow(ulong AugmentId, string DdragonId, string Name, string? ImagePath, byte? Rarity, string? Tier);
    private sealed record ItemRow(ulong ItemId, string DdragonId, string Name, string? ImagePath, string? Category, string? Tier);

    public async Task<Role?> GetRoleByDiscordIdAsync(ulong discordId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        string? role = await conn.QuerySingleOrDefaultAsync<string?>(
            "SELECT role FROM `user` WHERE discord_id = @discordId LIMIT 1;", new { discordId });
        return role is not null && Enum.TryParse(role, out Role parsed) ? parsed : null;
    }

    public async Task<BotVersionDto?> GetCurrentVersionAsync(CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        VersionRow? row = await conn.QuerySingleOrDefaultAsync<VersionRow>(
            "SELECT id AS Id, set_label AS SetLabel FROM game_version WHERE is_current = 1 LIMIT 1;");
        return row is null ? null : new BotVersionDto((long)row.Id, row.SetLabel);
    }

    public async Task<IReadOnlyList<BotAugmentDto>> ListAugmentsAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<AugmentRow>(
            """
            SELECT a.id AS AugmentId, a.ddragon_id AS DdragonId, a.name AS Name, a.image_path AS ImagePath,
                   a.tier AS Rarity, at.tier AS Tier
            FROM augment a
            LEFT JOIN augment_tier at ON at.augment_id = a.id AND at.game_version_id = a.game_version_id
            WHERE a.game_version_id = @gameVersionId
            ORDER BY a.name;
            """,
            new { gameVersionId });
        return rows.Select(r => new BotAugmentDto((long)r.AugmentId, r.DdragonId, r.Name, r.ImagePath, r.Rarity, r.Tier)).ToList();
    }

    public async Task<IReadOnlyList<BotItemDto>> ListItemsAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ItemRow>(
            """
            SELECT i.id AS ItemId, i.ddragon_id AS DdragonId, i.name AS Name, i.image_path AS ImagePath,
                   i.category AS Category, it.tier AS Tier
            FROM item i
            LEFT JOIN item_tier it ON it.item_id = i.id AND it.game_version_id = i.game_version_id
            WHERE i.game_version_id = @gameVersionId
            ORDER BY i.name;
            """,
            new { gameVersionId });
        return rows.Select(r => new BotItemDto((long)r.ItemId, r.DdragonId, r.Name, r.ImagePath, r.Category, r.Tier)).ToList();
    }
}
