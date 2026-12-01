using System.Data;
using Application.Comps;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Comps;

/// <summary>Dapper store for the Conditions view (ADR 0007). Grouped by trigger item.</summary>
public sealed class ConditionRepository(IDbConnectionFactory connectionFactory) : IConditionRepository
{
    private sealed record Row(ulong Id, ulong TriggerItemId, string TriggerDd, string TriggerName, string? TriggerImg,
        ulong CompId, string CompName, string? CompIconImg, string ContextualTier, string? Note, int SortOrder);

    public async Task<IReadOnlyList<ConditionGroupDto>> ListAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Row>(
            """
            SELECT cc.id AS Id, cc.trigger_item_id AS TriggerItemId, it.ddragon_id AS TriggerDd,
                   it.name AS TriggerName, it.image_path AS TriggerImg,
                   cc.comp_id AS CompId, c.name AS CompName, ci.image_path AS CompIconImg,
                   cc.contextual_tier AS ContextualTier, cc.note AS Note, cc.sort_order AS SortOrder
            FROM comp_condition cc
            JOIN item it ON cc.trigger_item_id = it.id
            JOIN comp c ON cc.comp_id = c.id
            LEFT JOIN unit ci ON c.icon_unit_id = ci.id
            WHERE cc.game_version_id = @gameVersionId
            ORDER BY it.name, cc.sort_order, cc.id;
            """,
            new { gameVersionId });

        return rows
            .GroupBy(r => (r.TriggerItemId, r.TriggerDd, r.TriggerName, r.TriggerImg))
            .Select(g => new ConditionGroupDto(
                (long)g.Key.TriggerItemId, g.Key.TriggerDd, g.Key.TriggerName, g.Key.TriggerImg,
                g.Select(r => new ConditionEntryDto(
                    (long)r.Id, (long)r.CompId, r.CompName, r.CompIconImg, r.ContextualTier, r.Note, r.SortOrder)).ToList()))
            .ToList();
    }

    public async Task<long> CreateAsync(ConditionWriteDto dto, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        long nextOrder = await conn.ExecuteScalarAsync<long>(
            "SELECT COALESCE(MAX(sort_order), -1) + 1 FROM comp_condition WHERE game_version_id = @GameVersionId AND trigger_item_id = @TriggerItemId;",
            new { dto.GameVersionId, dto.TriggerItemId });

        return await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO comp_condition (game_version_id, trigger_type, trigger_item_id, comp_id, contextual_tier, note, sort_order, created_by)
            VALUES (@GameVersionId, 'item', @TriggerItemId, @CompId, @ContextualTier, @Note, @SortOrder, @CreatedBy);
            SELECT LAST_INSERT_ID();
            """,
            new { dto.GameVersionId, dto.TriggerItemId, dto.CompId, dto.ContextualTier, dto.Note, SortOrder = nextOrder, CreatedBy = userId });
    }

    public async Task<bool> UpdateAsync(long id, ConditionWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        int affected = await conn.ExecuteAsync(
            """
            UPDATE comp_condition SET trigger_item_id = @TriggerItemId, comp_id = @CompId,
                                      contextual_tier = @ContextualTier, note = @Note, sort_order = @SortOrder
            WHERE id = @id;
            """,
            new { id, dto.TriggerItemId, dto.CompId, dto.ContextualTier, dto.Note, dto.SortOrder });
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync("DELETE FROM comp_condition WHERE id = @id;", new { id }) > 0;
    }
}
