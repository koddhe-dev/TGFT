using System.Data;
using Application.Tierlists;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Tierlists;

/// <summary>Dapper store for the augment tierlist (ADR 0009). Rarity is read from augment.tier.</summary>
public sealed class AugmentTierRepository(IDbConnectionFactory connectionFactory) : IAugmentTierRepository
{
    // augment.tier (rarity) is TINYINT UNSIGNED -> Byte; widened to int? in the DTO.
    private sealed record Row(ulong AugmentId, string DdragonId, string Name, string? ImagePath, byte? Rarity, string Tier, int SortOrder, string? Note);

    public async Task<IReadOnlyList<AugmentTierDto>> ListAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Row>(
            """
            SELECT at.augment_id AS AugmentId, a.ddragon_id AS DdragonId, a.name AS Name, a.image_path AS ImagePath,
                   a.tier AS Rarity, at.tier AS Tier, at.sort_order AS SortOrder, at.note AS Note
            FROM augment_tier at JOIN augment a ON at.augment_id = a.id
            WHERE at.game_version_id = @gameVersionId
            ORDER BY at.tier, at.sort_order, a.name;
            """,
            new { gameVersionId });
        return rows.Select(r => new AugmentTierDto((long)r.AugmentId, r.DdragonId, r.Name, r.ImagePath, r.Rarity, r.Tier, r.SortOrder, r.Note)).ToList();
    }

    public async Task ReplaceAsync(AugmentTiersWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        // Replace the whole augment tierlist for this game version (UNIQUE(game_version_id, augment_id)).
        await conn.ExecuteAsync("DELETE FROM augment_tier WHERE game_version_id = @GameVersionId;", new { dto.GameVersionId }, tx);
        if (dto.Augments.Count > 0)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO augment_tier (game_version_id, augment_id, tier, sort_order, note)
                VALUES (@GameVersionId, @AugmentId, @Tier, @SortOrder, @Note);
                """,
                dto.Augments.Select(a => new { dto.GameVersionId, a.AugmentId, a.Tier, a.SortOrder, a.Note }), tx);
        }
        tx.Commit();
    }
}
