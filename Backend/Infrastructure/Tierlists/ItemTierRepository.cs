using System.Data;
using Application.Tierlists;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Tierlists;

/// <summary>Dapper store for the item tierlists (ADR 0009). The three sub-tabs (craftable / emblem /
/// artifact) are disjoint slices of item_tier, filtered by item.category. Writes are scoped to one
/// category so saving one sub-tab never wipes the others.</summary>
public sealed class ItemTierRepository(IDbConnectionFactory connectionFactory) : IItemTierRepository
{
    private sealed record Row(ulong ItemId, string DdragonId, string Name, string? ImagePath, string? Category, string Tier, int SortOrder, string? Note);

    public async Task<IReadOnlyList<ItemTierDto>> ListAsync(long gameVersionId, string? category, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Row>(
            """
            SELECT it.item_id AS ItemId, i.ddragon_id AS DdragonId, i.name AS Name, i.image_path AS ImagePath,
                   i.category AS Category, it.tier AS Tier, it.sort_order AS SortOrder, it.note AS Note
            FROM item_tier it JOIN item i ON it.item_id = i.id
            WHERE it.game_version_id = @gameVersionId
              AND (@category IS NULL OR i.category = @category)
            ORDER BY it.tier, it.sort_order, i.name;
            """,
            new { gameVersionId, category });
        return rows.Select(r => new ItemTierDto((long)r.ItemId, r.DdragonId, r.Name, r.ImagePath, r.Category, r.Tier, r.SortOrder, r.Note)).ToList();
    }

    public async Task ReplaceAsync(ItemTiersWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        // Scope the replace to one category: join item so the other categories' rankings stay intact.
        await conn.ExecuteAsync(
            """
            DELETE it FROM item_tier it JOIN item i ON it.item_id = i.id
            WHERE it.game_version_id = @GameVersionId AND i.category = @Category;
            """,
            new { dto.GameVersionId, dto.Category }, tx);
        if (dto.Items.Count > 0)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO item_tier (game_version_id, item_id, tier, sort_order, note)
                VALUES (@GameVersionId, @ItemId, @Tier, @SortOrder, @Note);
                """,
                dto.Items.Select(i => new { dto.GameVersionId, i.ItemId, i.Tier, i.SortOrder, i.Note }), tx);
        }
        tx.Commit();
    }
}
