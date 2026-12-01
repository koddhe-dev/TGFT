using System.Data;
using Application.Spotchecks;
using Dapper;
using Infrastructure.Persistence;

namespace Infrastructure.Spotchecks;

/// <summary>Dapper store for the augment Spotcheck (ADR 0011). Author pick lives on the spotcheck row
/// (so "author first" needs no attempt); attempts hold each player's pick + reasoning. No is_correct.</summary>
public sealed class SpotcheckRepository(IDbConnectionFactory connectionFactory) : ISpotcheckRepository
{
    // BIGINT UNSIGNED -> UInt64; TINYINT UNSIGNED -> Byte. Row records match then widen in DTOs.
    private sealed record ListRow(ulong Id, string Stage, string? Title, string? FirstImagePath,
        long AttemptCount, long PlayedCount, DateTime CreatedAt, string? CreatedByName);

    private sealed record HeadRow(ulong Id, ulong GameVersionId, string Stage, string? Title, string? Prompt,
        DateTime CreatedAt, string? CreatedByName, ulong? CreatedBy, ulong AuthorPickAugmentId, string AuthorJustification);

    private sealed record MyAttemptRow(ulong ChosenAugmentId, string Justification);
    private sealed record OwnerRow(ulong Id, ulong? CreatedBy);

    private sealed record SlotRow(
        byte SlotIndex,
        ulong FirstId, string FirstDd, string FirstName, string? FirstEffect, string? FirstImg, byte? FirstRarity,
        ulong? SecondId, string? SecondDd, string? SecondName, string? SecondEffect, string? SecondImg, byte? SecondRarity);

    private sealed record AttemptRow(string? UserName, ulong ChosenAugmentId, string ChosenName,
        string? ChosenImagePath, string Justification, DateTime CreatedAt);

    // ---- List ---------------------------------------------------------------

    public async Task<IReadOnlyList<SpotcheckListItemDto>> ListAsync(long gameVersionId, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ListRow>(
            """
            SELECT s.id AS Id, s.stage AS Stage, s.title AS Title,
                   (SELECT si.image_path FROM spotcheck_image si
                     WHERE si.spotcheck_id = s.id ORDER BY si.ordering, si.id LIMIT 1) AS FirstImagePath,
                   (SELECT COUNT(*) FROM spotcheck_attempt a WHERE a.spotcheck_id = s.id) AS AttemptCount,
                   (SELECT COUNT(*) FROM spotcheck_attempt a WHERE a.spotcheck_id = s.id AND a.user_id = @userId) AS PlayedCount,
                   s.created_at AS CreatedAt, u.username AS CreatedByName
            FROM spotcheck s
            LEFT JOIN `user` u ON s.created_by = u.id
            WHERE s.game_version_id = @gameVersionId
            ORDER BY s.created_at DESC, s.id DESC;
            """,
            new { gameVersionId, userId = userId ?? 0 });

        return rows.Select(r => new SpotcheckListItemDto(
            (long)r.Id, r.Stage, r.Title, r.FirstImagePath, (int)r.AttemptCount,
            r.PlayedCount > 0, r.CreatedAt, r.CreatedByName)).ToList();
    }

    // ---- Detail -------------------------------------------------------------

    public async Task<SpotcheckDetailDto?> GetAsync(long id, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        HeadRow? head = await conn.QuerySingleOrDefaultAsync<HeadRow>(
            """
            SELECT s.id AS Id, s.game_version_id AS GameVersionId, s.stage AS Stage, s.title AS Title,
                   s.prompt AS Prompt, s.created_at AS CreatedAt, u.username AS CreatedByName, s.created_by AS CreatedBy,
                   s.author_pick_augment_id AS AuthorPickAugmentId, s.author_justification AS AuthorJustification
            FROM spotcheck s
            LEFT JOIN `user` u ON s.created_by = u.id
            WHERE s.id = @id;
            """,
            new { id });
        if (head is null) return null;

        var images = (await conn.QueryAsync<string>(
            "SELECT image_path FROM spotcheck_image WHERE spotcheck_id = @id ORDER BY ordering, id;",
            new { id })).ToList();

        var slots = (await conn.QueryAsync<SlotRow>(SlotSql, new { id })).ToList();

        // The caller's own attempt (if any) is echoed back so they can edit their answer.
        MyAttemptRow? mine = userId is long uid
            ? await conn.QuerySingleOrDefaultAsync<MyAttemptRow>(
                "SELECT chosen_augment_id AS ChosenAugmentId, justification AS Justification " +
                "FROM spotcheck_attempt WHERE spotcheck_id = @id AND user_id = @uid;",
                new { id, uid })
            : null;

        bool isOwner = userId is long oid && head.CreatedBy == (ulong)oid;

        return new SpotcheckDetailDto(
            (long)head.Id, (long)head.GameVersionId, head.Stage, head.Title, head.Prompt,
            images, slots.Select(ToSlotDto).ToList(), head.CreatedAt, head.CreatedByName,
            Played: mine is not null,
            MyChosenAugmentId: mine is null ? null : (long)mine.ChosenAugmentId,
            MyJustification: mine?.Justification,
            IsOwner: isOwner);
    }

    private const string SlotSql =
        """
        SELECT s.slot_index AS SlotIndex,
               fa.id AS FirstId, fa.ddragon_id AS FirstDd, fa.name AS FirstName,
               fa.effect_text AS FirstEffect, fa.image_path AS FirstImg, fa.tier AS FirstRarity,
               sa.id AS SecondId, sa.ddragon_id AS SecondDd, sa.name AS SecondName,
               sa.effect_text AS SecondEffect, sa.image_path AS SecondImg, sa.tier AS SecondRarity
        FROM spotcheck_slot s
        JOIN augment fa ON s.first_augment_id = fa.id
        LEFT JOIN augment sa ON s.second_augment_id = sa.id
        WHERE s.spotcheck_id = @id
        ORDER BY s.slot_index;
        """;

    private static SpotcheckSlotDto ToSlotDto(SlotRow r) => new(
        r.SlotIndex,
        new SpotcheckAugmentDto((long)r.FirstId, r.FirstDd, r.FirstName, r.FirstEffect, r.FirstImg, r.FirstRarity),
        r.SecondId is null
            ? null
            : new SpotcheckAugmentDto((long)r.SecondId, r.SecondDd!, r.SecondName!, r.SecondEffect, r.SecondImg, r.SecondRarity));

    // ---- Create / delete ----------------------------------------------------

    public async Task<long> CreateAsync(SpotcheckWriteDto dto, long? userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        long id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO spotcheck
                (game_version_id, stage, title, prompt, author_pick_augment_id, author_justification, created_by)
            VALUES (@GameVersionId, @Stage, @Title, @Prompt, @AuthorPickAugmentId, @AuthorJustification, @CreatedBy);
            SELECT LAST_INSERT_ID();
            """,
            new
            {
                dto.GameVersionId, dto.Stage, dto.Title, dto.Prompt,
                dto.AuthorPickAugmentId, dto.AuthorJustification, CreatedBy = userId,
            }, tx);

        int ordering = 0;
        await conn.ExecuteAsync(
            "INSERT INTO spotcheck_image (spotcheck_id, image_path, ordering) VALUES (@id, @Path, @Ordering);",
            dto.ImagePaths.Select(p => new { id, Path = p, Ordering = ordering++ }), tx);

        await conn.ExecuteAsync(
            """
            INSERT INTO spotcheck_slot (spotcheck_id, slot_index, first_augment_id, second_augment_id)
            VALUES (@id, @SlotIndex, @FirstAugmentId, @SecondAugmentId);
            """,
            dto.Slots.Select(s => new { id, s.SlotIndex, s.FirstAugmentId, s.SecondAugmentId }), tx);

        tx.Commit();
        return id;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync("DELETE FROM spotcheck WHERE id = @id;", new { id }) > 0;
    }

    public async Task<(bool Exists, long? OwnerId)> GetOwnerAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        OwnerRow? row = await conn.QuerySingleOrDefaultAsync<OwnerRow>(
            "SELECT id AS Id, created_by AS CreatedBy FROM spotcheck WHERE id = @id;", new { id });
        return row is null ? (false, null) : (true, row.CreatedBy is ulong c ? (long)c : null);
    }

    public async Task<int> DeleteExpiredAsync(int days, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        // Retention: children cascade via FK ON DELETE CASCADE.
        return await conn.ExecuteAsync(
            "DELETE FROM spotcheck WHERE created_at < (NOW() - INTERVAL @days DAY);", new { days });
    }

    // ---- Play ---------------------------------------------------------------

    public async Task<bool> SubmitAttemptAsync(long id, long userId, SpotcheckAttemptWriteDto dto, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        bool exists = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM spotcheck WHERE id = @id;", new { id }) > 0;
        if (!exists) return false;

        // One attempt per user (UNIQUE); re-submitting updates the pick/reasoning + timestamp.
        await conn.ExecuteAsync(
            """
            INSERT INTO spotcheck_attempt (spotcheck_id, user_id, chosen_augment_id, justification)
            VALUES (@id, @userId, @ChosenAugmentId, @Justification)
            ON DUPLICATE KEY UPDATE
                chosen_augment_id = VALUES(chosen_augment_id),
                justification = VALUES(justification),
                created_at = NOW();
            """,
            new { id, userId, dto.ChosenAugmentId, dto.Justification });
        return true;
    }

    public async Task<bool> HasPlayedAsync(long id, long userId, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM spotcheck_attempt WHERE spotcheck_id = @id AND user_id = @userId;",
            new { id, userId }) > 0;
    }

    // ---- Justifications -----------------------------------------------------

    public async Task<SpotcheckJustificationsDto?> GetJustificationsAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        AttemptRow? author = await conn.QuerySingleOrDefaultAsync<AttemptRow>(
            """
            SELECT u.username AS UserName, s.author_pick_augment_id AS ChosenAugmentId, a.name AS ChosenName,
                   a.image_path AS ChosenImagePath, s.author_justification AS Justification, s.created_at AS CreatedAt
            FROM spotcheck s
            JOIN augment a ON s.author_pick_augment_id = a.id
            LEFT JOIN `user` u ON s.created_by = u.id
            WHERE s.id = @id;
            """,
            new { id });
        if (author is null) return null;

        var others = (await conn.QueryAsync<AttemptRow>(
            """
            SELECT u.username AS UserName, at.chosen_augment_id AS ChosenAugmentId, a.name AS ChosenName,
                   a.image_path AS ChosenImagePath, at.justification AS Justification, at.created_at AS CreatedAt
            FROM spotcheck_attempt at
            JOIN augment a ON at.chosen_augment_id = a.id
            LEFT JOIN `user` u ON at.user_id = u.id
            WHERE at.spotcheck_id = @id
            ORDER BY at.created_at, at.id;
            """,
            new { id })).ToList();

        return new SpotcheckJustificationsDto(
            ToJustification(author, isAuthor: true),
            others.Select(o => ToJustification(o, isAuthor: false)).ToList());
    }

    private static SpotcheckJustificationDto ToJustification(AttemptRow r, bool isAuthor) => new(
        r.UserName, isAuthor, (long)r.ChosenAugmentId, r.ChosenName, r.ChosenImagePath, r.Justification, r.CreatedAt);

    // ---- Validation support -------------------------------------------------

    public async Task<IReadOnlyCollection<long>> GetOptionAugmentIdsAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var ids = await conn.QueryAsync<ulong>(
            """
            SELECT first_augment_id FROM spotcheck_slot WHERE spotcheck_id = @id
            UNION
            SELECT second_augment_id FROM spotcheck_slot WHERE spotcheck_id = @id AND second_augment_id IS NOT NULL;
            """,
            new { id });
        return ids.Select(x => (long)x).ToHashSet();
    }
}
