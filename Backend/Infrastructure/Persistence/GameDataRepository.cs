using System.Data;
using Dapper;

namespace Infrastructure.Persistence;

/// <summary>Rows staged by the sync service before a single transactional write.</summary>
/// <param name="Category">Item bucket (component/craftable/radiant/artifact/emblem/support/other); null for other types.</param>
/// <param name="Tier">Augment tier (1 silver, 2 gold, 3 prismatic); null for other types.</param>
/// <param name="AbilityName">Champion spell name (units only).</param>
/// <param name="AbilityDesc">Cleaned champion spell text (units only).</param>
/// <param name="Description">Cleaned trait effect text (traits only).</param>
/// <param name="EffectText">Cleaned augment effect text from CommunityDragon (augments only, ADR 0011).</param>
public sealed record GameEntityRow(
    string DdragonId, string Name, int? Cost, string? ImagePath, string? Category = null, int? Tier = null,
    string? AbilityName = null, string? AbilityDesc = null, string? Description = null, string? EffectText = null);

/// <summary>Provenance persisted on game_version: which source/patchline/status produced these rows (ADR 0012).</summary>
public sealed record GameVersionProvenance(string Patchline, string SetKey, string Status, bool Provisional);

public sealed record GameDataSnapshot(
    string? DdragonVersion,
    string SetLabel,
    GameVersionProvenance Provenance,
    IReadOnlyList<GameEntityRow> Units,
    IReadOnlyList<GameEntityRow> Traits,
    IReadOnlyList<GameEntityRow> Items,
    IReadOnlyList<GameEntityRow> Augments,
    IReadOnlyList<UnitTraitLink> UnitTraitLinks,
    IReadOnlyList<TraitThresholdRow> TraitThresholds);

/// <summary>Link expressed by canonical ids/names, resolved to primary keys at write time.</summary>
public sealed record UnitTraitLink(string UnitDdragonId, string TraitName);

/// <summary>A synergy breakpoint, keyed by trait apiName until resolved to a primary key.</summary>
public sealed record TraitThresholdRow(string TraitDdragonId, int MinUnits, int Style);

/// <summary>Dapper writes for the game-data cache. All upserts key on (game_version_id, ddragon_id).</summary>
public sealed class GameDataRepository(IDbConnectionFactory connectionFactory)
{
    // id columns are BIGINT UNSIGNED -> MySqlConnector yields UInt64; the record ctor must match.
    private sealed record IdRow(ulong Id, string DdragonId, string Name);

    public async Task ApplyAsync(GameDataSnapshot snapshot, CancellationToken ct)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        using IDbTransaction tx = conn.BeginTransaction();

        long gameVersionId = await UpsertGameVersionAsync(conn, tx, snapshot);

        await UpsertUnitsAsync(conn, tx, gameVersionId, snapshot.Units);
        await UpsertSimpleAsync(conn, tx, "trait", gameVersionId, snapshot.Traits);
        await UpsertItemsAsync(conn, tx, gameVersionId, snapshot.Items);
        await UpsertAugmentsAsync(conn, tx, gameVersionId, snapshot.Augments);

        await ReplaceUnitTraitsAsync(conn, tx, gameVersionId, snapshot.UnitTraitLinks);
        await ReplaceTraitThresholdsAsync(conn, tx, gameVersionId, snapshot.TraitThresholds);

        tx.Commit();
    }

    /// <summary>
    /// One game_version per set, keyed on set_key so re-runs update in place (ddragon_version is NULL
    /// on PBE and can't be the key). Exactly one row stays is_current = 1.
    /// </summary>
    private static async Task<long> UpsertGameVersionAsync(IDbConnection conn, IDbTransaction tx, GameDataSnapshot s)
    {
        GameVersionProvenance p = s.Provenance;
        await conn.ExecuteAsync(
            """
            INSERT INTO game_version
                (ddragon_version, set_label, source, patchline, set_key, status, provisional, is_current, synced_at)
            VALUES
                (@DdragonVersion, @SetLabel, 'cdragon', @Patchline, @SetKey, @Status, @Provisional, 1, NOW())
            ON DUPLICATE KEY UPDATE
                ddragon_version = VALUES(ddragon_version),
                set_label       = VALUES(set_label),
                source          = VALUES(source),
                patchline       = VALUES(patchline),
                status          = VALUES(status),
                provisional     = VALUES(provisional),
                is_current      = 1,
                synced_at       = NOW();
            """,
            new
            {
                s.DdragonVersion,
                s.SetLabel,
                p.Patchline,
                p.SetKey,
                p.Status,
                Provisional = p.Provisional ? 1 : 0,
            }, tx);

        // Exactly one current version at a time.
        await conn.ExecuteAsync(
            "UPDATE game_version SET is_current = 0 WHERE set_key <> @SetKey OR set_key IS NULL;",
            new { p.SetKey }, tx);

        return await conn.ExecuteScalarAsync<long>(
            "SELECT id FROM game_version WHERE set_key = @SetKey;", new { p.SetKey }, tx);
    }

    private static async Task UpsertUnitsAsync(IDbConnection conn, IDbTransaction tx, long gameVersionId, IReadOnlyList<GameEntityRow> units)
    {
        if (units.Count == 0) return;
        await conn.ExecuteAsync(
            """
            INSERT INTO unit (game_version_id, ddragon_id, name, cost, ability_name, ability_desc, image_path, is_active)
            VALUES (@GameVersionId, @DdragonId, @Name, @Cost, @AbilityName, @AbilityDesc, @ImagePath, 1)
            ON DUPLICATE KEY UPDATE
                name = VALUES(name),
                cost = VALUES(cost),
                ability_name = VALUES(ability_name),
                ability_desc = VALUES(ability_desc),
                image_path = COALESCE(VALUES(image_path), image_path),
                is_active = 1;
            """,
            units.Select(u => new { GameVersionId = gameVersionId, u.DdragonId, u.Name, u.Cost, u.AbilityName, u.AbilityDesc, u.ImagePath }),
            tx);

        // Soft-flag units that dropped out of the roster (never hard-delete: PBE shifts daily and
        // comps may reference them). ADR 0012 §2.
        var keep = units.Select(u => u.DdragonId).ToList();
        await conn.ExecuteAsync(
            "UPDATE unit SET is_active = 0 WHERE game_version_id = @gv AND ddragon_id NOT IN @keep;",
            new { gv = gameVersionId, keep }, tx);
    }

    private static async Task UpsertSimpleAsync(IDbConnection conn, IDbTransaction tx, string table, long gameVersionId, IReadOnlyList<GameEntityRow> rows)
    {
        if (rows.Count == 0) return;
        await conn.ExecuteAsync(
            $"""
            INSERT INTO `{table}` (game_version_id, ddragon_id, name, description, image_path)
            VALUES (@GameVersionId, @DdragonId, @Name, @Description, @ImagePath)
            ON DUPLICATE KEY UPDATE
                name = VALUES(name),
                description = VALUES(description),
                image_path = COALESCE(VALUES(image_path), image_path);
            """,
            rows.Select(r => new { GameVersionId = gameVersionId, r.DdragonId, r.Name, r.Description, r.ImagePath }),
            tx);

        await PruneStaleAsync(conn, tx, table, gameVersionId, rows);
    }

    private static async Task UpsertItemsAsync(IDbConnection conn, IDbTransaction tx, long gameVersionId, IReadOnlyList<GameEntityRow> rows)
    {
        if (rows.Count == 0) return;
        await conn.ExecuteAsync(
            """
            INSERT INTO item (game_version_id, ddragon_id, name, category, image_path)
            VALUES (@GameVersionId, @DdragonId, @Name, @Category, @ImagePath)
            ON DUPLICATE KEY UPDATE
                name = VALUES(name),
                category = VALUES(category),
                image_path = COALESCE(VALUES(image_path), image_path);
            """,
            rows.Select(r => new { GameVersionId = gameVersionId, r.DdragonId, r.Name, r.Category, r.ImagePath }),
            tx);

        await PruneStaleAsync(conn, tx, "item", gameVersionId, rows);
    }

    private static async Task UpsertAugmentsAsync(IDbConnection conn, IDbTransaction tx, long gameVersionId, IReadOnlyList<GameEntityRow> rows)
    {
        if (rows.Count == 0) return;
        await conn.ExecuteAsync(
            """
            INSERT INTO augment (game_version_id, ddragon_id, name, effect_text, tier, image_path)
            VALUES (@GameVersionId, @DdragonId, @Name, @EffectText, @Tier, @ImagePath)
            ON DUPLICATE KEY UPDATE
                name = VALUES(name),
                effect_text = COALESCE(VALUES(effect_text), effect_text),
                tier = VALUES(tier),
                image_path = COALESCE(VALUES(image_path), image_path);
            """,
            rows.Select(r => new { GameVersionId = gameVersionId, r.DdragonId, r.Name, r.EffectText, r.Tier, r.ImagePath }),
            tx);

        await PruneStaleAsync(conn, tx, "augment", gameVersionId, rows);
    }

    /// <summary>
    /// Hard-prune for pure derived reference tables (trait/item/augment): rows dropped from the source
    /// are removed. Never called with an empty snapshot, so it can't wipe a table wholesale. Units use a
    /// soft flag instead (see <see cref="UpsertUnitsAsync"/>).
    /// </summary>
    private static async Task PruneStaleAsync(IDbConnection conn, IDbTransaction tx, string table, long gameVersionId, IReadOnlyList<GameEntityRow> rows)
    {
        var keep = rows.Select(r => r.DdragonId).ToList();
        await conn.ExecuteAsync(
            $"DELETE FROM `{table}` WHERE game_version_id = @gv AND ddragon_id NOT IN @keep;",
            new { gv = gameVersionId, keep }, tx);
    }

    private static async Task ReplaceUnitTraitsAsync(IDbConnection conn, IDbTransaction tx, long gameVersionId, IReadOnlyList<UnitTraitLink> links)
    {
        await conn.ExecuteAsync(
            "DELETE ut FROM unit_trait ut JOIN unit u ON ut.unit_id = u.id WHERE u.game_version_id = @gameVersionId;",
            new { gameVersionId }, tx);

        if (links.Count == 0) return;

        var units = (await conn.QueryAsync<IdRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name FROM unit WHERE game_version_id = @gameVersionId;",
            new { gameVersionId }, tx))
            .ToDictionary(r => r.DdragonId, r => r.Id);

        var traitsByName = (await conn.QueryAsync<IdRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name FROM trait WHERE game_version_id = @gameVersionId;",
            new { gameVersionId }, tx))
            .GroupBy(r => r.Name)
            .ToDictionary(g => g.Key, g => g.First().Id);

        var pairs = links
            .Where(l => units.ContainsKey(l.UnitDdragonId) && traitsByName.ContainsKey(l.TraitName))
            .Select(l => new { UnitId = units[l.UnitDdragonId], TraitId = traitsByName[l.TraitName] })
            .Distinct()
            .ToList();

        if (pairs.Count == 0) return;

        await conn.ExecuteAsync(
            "INSERT IGNORE INTO unit_trait (unit_id, trait_id) VALUES (@UnitId, @TraitId);",
            pairs, tx);
    }

    private static async Task ReplaceTraitThresholdsAsync(IDbConnection conn, IDbTransaction tx, long gameVersionId, IReadOnlyList<TraitThresholdRow> thresholds)
    {
        await conn.ExecuteAsync(
            "DELETE tt FROM trait_threshold tt JOIN trait t ON tt.trait_id = t.id WHERE t.game_version_id = @gameVersionId;",
            new { gameVersionId }, tx);

        if (thresholds.Count == 0) return;

        var traitsById = (await conn.QueryAsync<IdRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name FROM trait WHERE game_version_id = @gameVersionId;",
            new { gameVersionId }, tx))
            .ToDictionary(r => r.DdragonId, r => r.Id);

        var rows = thresholds
            .Where(t => traitsById.ContainsKey(t.TraitDdragonId))
            .Select(t => new { TraitId = traitsById[t.TraitDdragonId], t.MinUnits, t.Style })
            .ToList();

        if (rows.Count == 0) return;

        await conn.ExecuteAsync(
            "INSERT IGNORE INTO trait_threshold (trait_id, min_units, style) VALUES (@TraitId, @MinUnits, @Style);",
            rows, tx);
    }
}
