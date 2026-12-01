using System.Data;
using Application.Comps;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Comps;

/// <summary>Dapper implementation of the comp guide store (ADR 0007 + 0008).</summary>
public sealed class CompRepository(IDbConnectionFactory connectionFactory) : ICompRepository
{
    // BIGINT UNSIGNED -> UInt64; TINYINT UNSIGNED -> Byte. Row records must match then widen in DTOs.
    private sealed record ListRow(ulong Id, string Name, string Tier, int SortOrder,
        string? IconDd, string? IconName, string? IconImg, long UnitCount);
    private sealed record TagRow(ulong CompId, string Tag);
    private sealed record CompRow(ulong Id, ulong GameVersionId, string Name, string Tier, int SortOrder,
        ulong? IconUnitId, string? IconDd, string? IconImg, string? Rationale, string? Notes, string? Tips);
    private sealed record UnitRow(ulong Id, ulong UnitId, string DdragonId, string Name, byte? Cost,
        string? ImagePath, byte StarLevel, bool IsCarry, string? BoardPos);
    private sealed record ItemRow(ulong CompUnitId, ulong ItemId, string DdragonId, string Name, string? ImagePath, byte Priority);
    private sealed record ItemTierRow(ulong ItemId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);
    private sealed record AugmentRow(ulong AugmentId, string DdragonId, string Name, string? ImagePath, string Tier, int SortOrder);

    public async Task<IReadOnlyList<CompListItemDto>> ListAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<ListRow>(
            """
            SELECT c.id AS Id, c.name AS Name, c.tier AS Tier, c.sort_order AS SortOrder,
                   iu.ddragon_id AS IconDd, iu.name AS IconName, iu.image_path AS IconImg,
                   (SELECT COUNT(*) FROM comp_unit cu WHERE cu.comp_id = c.id) AS UnitCount
            FROM comp c
            LEFT JOIN unit iu ON c.icon_unit_id = iu.id
            WHERE c.game_version_id = @gameVersionId
            ORDER BY c.tier, c.sort_order, c.id;
            """,
            new { gameVersionId })).ToList();

        ILookup<ulong, string> tags = (await conn.QueryAsync<TagRow>(
            """
            SELECT ct.comp_id AS CompId, ct.tag AS Tag FROM comp_tag ct
            JOIN comp c ON ct.comp_id = c.id
            WHERE c.game_version_id = @gameVersionId ORDER BY ct.tag;
            """,
            new { gameVersionId })).ToLookup(r => r.CompId, r => r.Tag);

        return rows.Select(r => new CompListItemDto(
            (long)r.Id, r.Name, r.Tier, r.SortOrder, r.IconDd, r.IconName, r.IconImg, (int)r.UnitCount,
            tags[r.Id].ToList())).ToList();
    }

    public async Task<CompDetailDto?> GetAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        CompRow? comp = await conn.QuerySingleOrDefaultAsync<CompRow>(
            """
            SELECT c.id AS Id, c.game_version_id AS GameVersionId, c.name AS Name, c.tier AS Tier,
                   c.sort_order AS SortOrder, c.icon_unit_id AS IconUnitId,
                   iu.ddragon_id AS IconDd, iu.image_path AS IconImg,
                   c.rationale AS Rationale, c.notes AS Notes, c.tips AS Tips
            FROM comp c
            LEFT JOIN unit iu ON c.icon_unit_id = iu.id
            WHERE c.id = @id;
            """,
            new { id });
        if (comp is null) return null;

        var units = (await conn.QueryAsync<UnitRow>(
            """
            SELECT cu.id AS Id, cu.unit_id AS UnitId, u.ddragon_id AS DdragonId, u.name AS Name, u.cost AS Cost,
                   u.image_path AS ImagePath, cu.star_level AS StarLevel, cu.is_carry AS IsCarry, cu.board_pos AS BoardPos
            FROM comp_unit cu JOIN unit u ON cu.unit_id = u.id
            WHERE cu.comp_id = @id ORDER BY cu.id;
            """,
            new { id })).ToList();

        var items = (await conn.QueryAsync<ItemRow>(
            """
            SELECT cui.comp_unit_id AS CompUnitId, cui.item_id AS ItemId, i.ddragon_id AS DdragonId,
                   i.name AS Name, i.image_path AS ImagePath, cui.priority AS Priority
            FROM comp_unit_item cui JOIN item i ON cui.item_id = i.id
            WHERE cui.comp_unit_id IN (SELECT id FROM comp_unit WHERE comp_id = @id)
            ORDER BY cui.priority, cui.id;
            """,
            new { id })).ToLookup(r => r.CompUnitId);

        var itemTiers = (await conn.QueryAsync<ItemTierRow>(
            """
            SELECT cit.item_id AS ItemId, i.ddragon_id AS DdragonId, i.name AS Name, i.image_path AS ImagePath,
                   cit.tier AS Tier, cit.sort_order AS SortOrder
            FROM comp_item_tier cit JOIN item i ON cit.item_id = i.id
            WHERE cit.comp_id = @id ORDER BY cit.tier, cit.sort_order, cit.id;
            """,
            new { id })).ToList();

        var augments = (await conn.QueryAsync<AugmentRow>(
            """
            SELECT ca.augment_id AS AugmentId, a.ddragon_id AS DdragonId, a.name AS Name,
                   a.image_path AS ImagePath, ca.tier AS Tier, ca.sort_order AS SortOrder
            FROM comp_augment ca JOIN augment a ON ca.augment_id = a.id
            WHERE ca.comp_id = @id ORDER BY ca.tier, ca.sort_order, ca.id;
            """,
            new { id })).ToList();

        var tags = (await conn.QueryAsync<string>(
            "SELECT tag FROM comp_tag WHERE comp_id = @id ORDER BY tag;", new { id })).ToList();

        var unitDtos = units.Select(u => new CompUnitDto(
            (long)u.Id, (long)u.UnitId, u.DdragonId, u.Name, u.Cost, u.ImagePath, u.StarLevel, u.IsCarry, u.BoardPos,
            items[u.Id].Select(i => new CompItemDto((long)i.ItemId, i.DdragonId, i.Name, i.ImagePath, i.Priority)).ToList()))
            .ToList();

        var itemTierDtos = itemTiers
            .Select(i => new CompItemTierDto((long)i.ItemId, i.DdragonId, i.Name, i.ImagePath, i.Tier, i.SortOrder)).ToList();

        var augmentDtos = augments
            .Select(a => new CompAugmentDto((long)a.AugmentId, a.DdragonId, a.Name, a.ImagePath, a.Tier, a.SortOrder)).ToList();

        return new CompDetailDto(
            (long)comp.Id, (long)comp.GameVersionId, comp.Name, comp.Tier, comp.SortOrder,
            comp.IconUnitId is null ? null : (long)comp.IconUnitId, comp.IconDd, comp.IconImg,
            comp.Rationale, comp.Notes, comp.Tips, tags, unitDtos, itemTierDtos, augmentDtos);
    }

    public async Task<long> CreateAsync(CompWriteDto dto, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        long nextOrder = await conn.ExecuteScalarAsync<long>(
            "SELECT COALESCE(MAX(sort_order), -1) + 1 FROM comp WHERE game_version_id = @GameVersionId AND tier = @Tier;",
            new { dto.GameVersionId, dto.Tier }, tx);

        long id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO comp (game_version_id, name, tier, icon_unit_id, rationale, notes, tips, sort_order, created_by)
            VALUES (@GameVersionId, @Name, @Tier, @IconUnitId, @Rationale, @Notes, @Tips, @SortOrder, @CreatedBy);
            SELECT LAST_INSERT_ID();
            """,
            new { dto.GameVersionId, dto.Name, dto.Tier, dto.IconUnitId, dto.Rationale, dto.Notes, dto.Tips, SortOrder = nextOrder, CreatedBy = userId }, tx);

        await InsertChildrenAsync(conn, tx, id, dto);
        tx.Commit();
        return id;
    }

    public async Task<bool> UpdateAsync(long id, CompWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        // Keep sort_order (managed by reorder). tier may change here; reorder can fix collisions.
        int affected = await conn.ExecuteAsync(
            """
            UPDATE comp SET name = @Name, tier = @Tier, icon_unit_id = @IconUnitId,
                            rationale = @Rationale, notes = @Notes, tips = @Tips
            WHERE id = @id;
            """,
            new { id, dto.Name, dto.Tier, dto.IconUnitId, dto.Rationale, dto.Notes, dto.Tips }, tx);
        if (affected == 0)
        {
            tx.Rollback();
            return false;
        }

        // comp_unit cascade-deletes comp_unit_item; the other children are cleared then re-inserted.
        await conn.ExecuteAsync("DELETE FROM comp_unit WHERE comp_id = @id;", new { id }, tx);
        await conn.ExecuteAsync("DELETE FROM comp_item_tier WHERE comp_id = @id;", new { id }, tx);
        await conn.ExecuteAsync("DELETE FROM comp_augment WHERE comp_id = @id;", new { id }, tx);
        await conn.ExecuteAsync("DELETE FROM comp_tag WHERE comp_id = @id;", new { id }, tx);
        await InsertChildrenAsync(conn, tx, id, dto);

        tx.Commit();
        return true;
    }

    private static async Task InsertChildrenAsync(IDbConnection conn, IDbTransaction tx, long compId, CompWriteDto dto)
    {
        foreach (CompUnitWriteDto u in dto.Units)
        {
            long compUnitId = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO comp_unit (comp_id, unit_id, star_level, is_carry, board_pos)
                VALUES (@compId, @UnitId, @StarLevel, @IsCarry, @BoardPos);
                SELECT LAST_INSERT_ID();
                """,
                new { compId, u.UnitId, u.StarLevel, u.IsCarry, u.BoardPos }, tx);

            if (u.Items.Count > 0)
            {
                await conn.ExecuteAsync(
                    "INSERT INTO comp_unit_item (comp_unit_id, item_id, priority) VALUES (@compUnitId, @ItemId, @Priority);",
                    u.Items.Select(i => new { compUnitId, i.ItemId, i.Priority }), tx);
            }
        }

        if (dto.ItemTiers.Count > 0)
        {
            await conn.ExecuteAsync(
                "INSERT INTO comp_item_tier (comp_id, item_id, tier, sort_order) VALUES (@compId, @ItemId, @Tier, @SortOrder);",
                dto.ItemTiers.Select(i => new { compId, i.ItemId, i.Tier, i.SortOrder }), tx);
        }

        if (dto.Augments.Count > 0)
        {
            await conn.ExecuteAsync(
                "INSERT INTO comp_augment (comp_id, augment_id, tier, sort_order) VALUES (@compId, @AugmentId, @Tier, @SortOrder);",
                dto.Augments.Select(a => new { compId, a.AugmentId, a.Tier, a.SortOrder }), tx);
        }

        if (dto.Tags.Count > 0)
        {
            // Distinct + trimmed; UNIQUE(comp_id, tag) is the backstop.
            var tags = dto.Tags
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (tags.Count > 0)
            {
                await conn.ExecuteAsync(
                    "INSERT INTO comp_tag (comp_id, tag) VALUES (@compId, @tag);",
                    tags.Select(tag => new { compId, tag }), tx);
            }
        }
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM comp WHERE id = @id;", new { id });
        return affected > 0;
    }

    public async Task ReorderAsync(IReadOnlyList<CompOrderDto> items, CancellationToken ct = default)
    {
        if (items.Count == 0) return;
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();
        await conn.ExecuteAsync(
            "UPDATE comp SET tier = @Tier, sort_order = @SortOrder WHERE id = @Id;",
            items.Select(i => new { i.Tier, i.SortOrder, i.Id }), tx);
        tx.Commit();
    }
}
