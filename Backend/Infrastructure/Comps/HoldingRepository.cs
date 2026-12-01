using System.Data;
using Application.Comps;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Comps;

/// <summary>Dapper store for the early-game champion holdings tierlist (ADR 0007).</summary>
public sealed class HoldingRepository(IDbConnectionFactory connectionFactory) : IHoldingRepository
{
    private sealed record Row(ulong UnitId, string DdragonId, string Name, string? ImagePath, byte? Cost, string Tier, int SortOrder, string? Note);

    public async Task<IReadOnlyList<HoldingDto>> ListAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Row>(
            """
            SELECT h.unit_id AS UnitId, u.ddragon_id AS DdragonId, u.name AS Name, u.image_path AS ImagePath,
                   u.cost AS Cost, h.tier AS Tier, h.sort_order AS SortOrder, h.note AS Note
            FROM unit_holding_tier h JOIN unit u ON h.unit_id = u.id
            WHERE h.game_version_id = @gameVersionId
            ORDER BY h.tier, h.sort_order, u.name;
            """,
            new { gameVersionId });
        return rows.Select(r => new HoldingDto((long)r.UnitId, r.DdragonId, r.Name, r.ImagePath, r.Cost, r.Tier, r.SortOrder, r.Note)).ToList();
    }

    public async Task ReplaceAsync(HoldingsWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        // Replace the whole tierlist for this game version (UNIQUE(game_version_id, unit_id)).
        await conn.ExecuteAsync("DELETE FROM unit_holding_tier WHERE game_version_id = @GameVersionId;", new { dto.GameVersionId }, tx);
        if (dto.Holdings.Count > 0)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO unit_holding_tier (game_version_id, unit_id, tier, sort_order, note)
                VALUES (@GameVersionId, @UnitId, @Tier, @SortOrder, @Note);
                """,
                dto.Holdings.Select(h => new { dto.GameVersionId, h.UnitId, h.Tier, h.SortOrder, h.Note }), tx);
        }
        tx.Commit();
    }
}
