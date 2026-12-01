using System.Data;
using Application.GameData;
using Dapper;

namespace Infrastructure.Persistence;

/// <summary>Dapper reads of the current-set game-data cache.</summary>
public sealed class GameDataReadRepository(IDbConnectionFactory connectionFactory) : IGameDataReadRepository
{
    // game_version.id is BIGINT UNSIGNED -> MySqlConnector yields UInt64; the record ctor must match.
    // ddragon_version is NULL on PBE (ADR 0012); status/provisional carry the data lifecycle.
    private sealed record VersionRow(ulong Id, string? DdragonVersion, string SetLabel, string? Status, bool Provisional);
    // cost is TINYINT UNSIGNED -> MySqlConnector yields Byte; the record ctor must match (widened to int? in the DTO).
    private sealed record UnitRow(ulong Id, string DdragonId, string Name, byte? Cost, string? AbilityName, string? AbilityDesc, string? ImagePath);
    // trait carries a cleaned effect description; item/augment reuse this shape without it.
    private sealed record SimpleRow(string DdragonId, string Name, string? Description, string? ImagePath);
    private sealed record ItemRow(ulong Id, string DdragonId, string Name, string? Category, string? ImagePath);
    // tier is TINYINT UNSIGNED -> Byte; widened to int? in the DTO. EffectText surfaced as Description.
    private sealed record AugmentRow(ulong Id, string DdragonId, string Name, byte? Tier, string? EffectText, string? ImagePath);
    private sealed record UnitTraitRow(string UnitDdragonId, string TraitName);
    // min_units SMALLINT UNSIGNED -> UInt16, style TINYINT UNSIGNED -> Byte; widened to int in the DTO.
    private sealed record ThresholdRow(string TraitDdragonId, ushort MinUnits, byte Style);

    public async Task<GameDataDto?> GetCurrentAsync(CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        VersionRow? version = await conn.QuerySingleOrDefaultAsync<VersionRow>(
            "SELECT id AS Id, ddragon_version AS DdragonVersion, set_label AS SetLabel, " +
            "status AS Status, provisional AS Provisional " +
            "FROM game_version WHERE is_current = 1 LIMIT 1;");

        if (version is null)
            return null;

        var param = new { gv = version.Id };

        var units = (await conn.QueryAsync<UnitRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name, cost AS Cost, " +
            "ability_name AS AbilityName, ability_desc AS AbilityDesc, image_path AS ImagePath " +
            "FROM unit WHERE game_version_id = @gv AND is_active = 1 ORDER BY cost, name;", param)).ToList();

        var traits = (await conn.QueryAsync<SimpleRow>(
            "SELECT ddragon_id AS DdragonId, name AS Name, description AS Description, image_path AS ImagePath " +
            "FROM trait WHERE game_version_id = @gv ORDER BY name;", param)).ToList();

        var items = (await conn.QueryAsync<ItemRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name, category AS Category, image_path AS ImagePath " +
            "FROM item WHERE game_version_id = @gv ORDER BY name;", param)).ToList();

        var augments = (await conn.QueryAsync<AugmentRow>(
            "SELECT id AS Id, ddragon_id AS DdragonId, name AS Name, tier AS Tier, " +
            "effect_text AS EffectText, image_path AS ImagePath " +
            "FROM augment WHERE game_version_id = @gv ORDER BY tier, name;", param)).ToList();

        var thresholds = (await conn.QueryAsync<ThresholdRow>(
            "SELECT t.ddragon_id AS TraitDdragonId, tt.min_units AS MinUnits, tt.style AS Style " +
            "FROM trait_threshold tt " +
            "JOIN trait t ON t.id = tt.trait_id " +
            "WHERE t.game_version_id = @gv ORDER BY tt.min_units;", param))
            .GroupBy(r => r.TraitDdragonId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<TraitThresholdDto>)g
                    .Select(x => new TraitThresholdDto(x.MinUnits, x.Style)).ToList());

        var unitTraits = (await conn.QueryAsync<UnitTraitRow>(
            "SELECT u.ddragon_id AS UnitDdragonId, t.name AS TraitName " +
            "FROM unit_trait ut " +
            "JOIN unit u ON u.id = ut.unit_id " +
            "JOIN trait t ON t.id = ut.trait_id " +
            "WHERE u.game_version_id = @gv;", param))
            .GroupBy(r => r.UnitDdragonId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.TraitName).ToList());

        return new GameDataDto(
            (long)version.Id,
            version.DdragonVersion ?? version.SetLabel,
            version.SetLabel,
            units.Select(u => new GameEntityDto(
                u.DdragonId, u.Name, u.Cost, u.ImagePath,
                unitTraits.TryGetValue(u.DdragonId, out var t) ? t : [],
                AbilityName: u.AbilityName, AbilityDesc: u.AbilityDesc, Id: (long)u.Id)).ToList(),
            traits.Select(t => new GameEntityDto(
                t.DdragonId, t.Name, null, t.ImagePath, null,
                thresholds.TryGetValue(t.DdragonId, out var th) ? th : [],
                Description: t.Description)).ToList(),
            items.Select(i => new GameEntityDto(
                i.DdragonId, i.Name, null, i.ImagePath, null, null, Category: i.Category, Id: (long)i.Id)).ToList(),
            augments.Select(a => new GameEntityDto(
                a.DdragonId, a.Name, null, a.ImagePath, null, null, Tier: a.Tier,
                Description: a.EffectText, Id: (long)a.Id)).ToList(),
            version.Status,
            version.Provisional);
    }
}
