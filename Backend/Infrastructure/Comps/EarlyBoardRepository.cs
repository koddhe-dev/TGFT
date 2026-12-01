using System.Data;
using Application.Comps;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Comps;

/// <summary>Dapper store for the Early game view: boards + their units + links to target comps (ADR 0007).</summary>
public sealed class EarlyBoardRepository(IDbConnectionFactory connectionFactory) : IEarlyBoardRepository
{
    private sealed record BoardRow(ulong Id, ulong GameVersionId, string Name, string Tier, string? Note, int SortOrder);
    private sealed record UnitRow(ulong EarlyBoardId, ulong UnitId, string DdragonId, string Name, string? ImagePath, byte StarLevel, string? BoardPos);
    private sealed record CompRow(ulong EarlyBoardId, ulong CompId, string CompName, string? CompIconImg, string CompTier, int ImportanceOrder);

    public async Task<IReadOnlyList<EarlyBoardDto>> ListAsync(long gameVersionId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var boards = (await conn.QueryAsync<BoardRow>(
            "SELECT id AS Id, game_version_id AS GameVersionId, name AS Name, tier AS Tier, note AS Note, sort_order AS SortOrder " +
            "FROM early_board WHERE game_version_id = @gameVersionId ORDER BY tier, sort_order, id;",
            new { gameVersionId })).ToList();
        if (boards.Count == 0) return [];

        var ids = boards.Select(b => b.Id).ToList();
        ILookup<ulong, UnitRow> units = await LoadUnitsAsync(conn, ids);
        ILookup<ulong, CompRow> comps = await LoadCompsAsync(conn, ids);
        return boards.Select(b => ToDto(b, units, comps)).ToList();
    }

    public async Task<EarlyBoardDto?> GetAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        BoardRow? board = await conn.QuerySingleOrDefaultAsync<BoardRow>(
            "SELECT id AS Id, game_version_id AS GameVersionId, name AS Name, tier AS Tier, note AS Note, sort_order AS SortOrder " +
            "FROM early_board WHERE id = @id;",
            new { id });
        if (board is null) return null;

        var ids = new List<ulong> { board.Id };
        ILookup<ulong, UnitRow> units = await LoadUnitsAsync(conn, ids);
        ILookup<ulong, CompRow> comps = await LoadCompsAsync(conn, ids);
        return ToDto(board, units, comps);
    }

    private static async Task<ILookup<ulong, UnitRow>> LoadUnitsAsync(IDbConnection conn, List<ulong> boardIds) =>
        (await conn.QueryAsync<UnitRow>(
            """
            SELECT eu.early_board_id AS EarlyBoardId, eu.unit_id AS UnitId, u.ddragon_id AS DdragonId,
                   u.name AS Name, u.image_path AS ImagePath, eu.star_level AS StarLevel, eu.board_pos AS BoardPos
            FROM early_board_unit eu JOIN unit u ON eu.unit_id = u.id
            WHERE eu.early_board_id IN @boardIds ORDER BY eu.id;
            """,
            new { boardIds })).ToLookup(r => r.EarlyBoardId);

    private static async Task<ILookup<ulong, CompRow>> LoadCompsAsync(IDbConnection conn, List<ulong> boardIds) =>
        (await conn.QueryAsync<CompRow>(
            """
            SELECT ec.early_board_id AS EarlyBoardId, ec.comp_id AS CompId, c.name AS CompName,
                   ci.image_path AS CompIconImg, c.tier AS CompTier, ec.importance_order AS ImportanceOrder
            FROM early_board_comp ec JOIN comp c ON ec.comp_id = c.id
            LEFT JOIN unit ci ON c.icon_unit_id = ci.id
            WHERE ec.early_board_id IN @boardIds ORDER BY ec.importance_order, ec.comp_id;
            """,
            new { boardIds })).ToLookup(r => r.EarlyBoardId);

    private static EarlyBoardDto ToDto(BoardRow b, ILookup<ulong, UnitRow> units, ILookup<ulong, CompRow> comps) =>
        new((long)b.Id, (long)b.GameVersionId, b.Name, b.Tier, b.Note, b.SortOrder,
            units[b.Id].Select(u => new EarlyUnitDto((long)u.UnitId, u.DdragonId, u.Name, u.ImagePath, u.StarLevel, u.BoardPos)).ToList(),
            comps[b.Id].Select(c => new EarlyCompLinkDto((long)c.CompId, c.CompName, c.CompIconImg, c.CompTier, c.ImportanceOrder)).ToList());

    public async Task<long> CreateAsync(EarlyBoardWriteDto dto, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        long nextOrder = await conn.ExecuteScalarAsync<long>(
            "SELECT COALESCE(MAX(sort_order), -1) + 1 FROM early_board WHERE game_version_id = @GameVersionId AND tier = @Tier;",
            new { dto.GameVersionId, dto.Tier }, tx);

        long id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO early_board (game_version_id, name, tier, note, sort_order, created_by)
            VALUES (@GameVersionId, @Name, @Tier, @Note, @SortOrder, @CreatedBy);
            SELECT LAST_INSERT_ID();
            """,
            new { dto.GameVersionId, dto.Name, dto.Tier, dto.Note, SortOrder = nextOrder, CreatedBy = userId }, tx);

        await InsertChildrenAsync(conn, tx, id, dto);
        tx.Commit();
        return id;
    }

    public async Task<bool> UpdateAsync(long id, EarlyBoardWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        int affected = await conn.ExecuteAsync(
            "UPDATE early_board SET name = @Name, tier = @Tier, note = @Note WHERE id = @id;",
            new { id, dto.Name, dto.Tier, dto.Note }, tx);
        if (affected == 0)
        {
            tx.Rollback();
            return false;
        }

        await conn.ExecuteAsync("DELETE FROM early_board_unit WHERE early_board_id = @id;", new { id }, tx);
        await conn.ExecuteAsync("DELETE FROM early_board_comp WHERE early_board_id = @id;", new { id }, tx);
        await InsertChildrenAsync(conn, tx, id, dto);

        tx.Commit();
        return true;
    }

    private static async Task InsertChildrenAsync(IDbConnection conn, IDbTransaction tx, long boardId, EarlyBoardWriteDto dto)
    {
        if (dto.Units.Count > 0)
        {
            await conn.ExecuteAsync(
                "INSERT INTO early_board_unit (early_board_id, unit_id, star_level, board_pos) VALUES (@boardId, @UnitId, @StarLevel, @BoardPos);",
                dto.Units.Select(u => new { boardId, u.UnitId, u.StarLevel, u.BoardPos }), tx);
        }
        if (dto.Comps.Count > 0)
        {
            await conn.ExecuteAsync(
                "INSERT INTO early_board_comp (early_board_id, comp_id, importance_order) VALUES (@boardId, @CompId, @ImportanceOrder);",
                dto.Comps.Select(c => new { boardId, c.CompId, c.ImportanceOrder }), tx);
        }
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync("DELETE FROM early_board WHERE id = @id;", new { id }) > 0;
    }
}
