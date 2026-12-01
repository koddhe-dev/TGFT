using Application.GameData;
using Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace Infrastructure.GameData;

/// <summary>
/// Orchestrates a game-data sync (ADR 0012): pull the configured set from <see cref="IGameDataSource"/>,
/// download unit icons to the images volume, then upsert transactionally. Idempotent — the upsert keys
/// on (game_version_id, canonical_id) and icons already on disk are reused, so a second run makes no
/// changes. A single-slot semaphore prevents overlapping runs (boot pass vs. scheduled tick vs. CLI).
///
/// Scope: units + traits. Items, augments and trait breakpoints are not in this feed and stay empty
/// (ADR 0012 §4/§5) — never fabricated here.
/// </summary>
public sealed class GameDataSyncService(
    IGameDataSource source,
    IconDownloader icons,
    GameDataRepository repository,
    ILogger<GameDataSyncService> logger) : IGameDataSyncService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<GameDataSyncResult> SyncAsync(bool force = false, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            GameDataSourceResult data = await source.FetchAsync(ct);

            string setLabel = data.Provisional
                ? $"Set {data.SetNumber} (PBE preview)"
                : $"Set {data.SetNumber}";

            List<GameEntityRow> units = [];
            List<UnitTraitLink> links = [];
            foreach (SourceUnit u in data.Units)
            {
                string? image = await icons.DownloadAsync(u.SquareIconUrl, "units", u.CanonicalId, ct);
                units.Add(new GameEntityRow(u.CanonicalId, u.Name, u.Cost, image));
                links.AddRange(u.TraitNames.Select(t => new UnitTraitLink(u.CanonicalId, t)));
            }

            // Trait icons/thresholds/effects are not in the source feed; store name + id only.
            List<GameEntityRow> traits = data.Traits
                .Select(t => new GameEntityRow(t.CanonicalId, t.Name, null, null))
                .ToList();

            var provenance = new GameVersionProvenance(
                data.Patchline, data.SetKey, data.Status, data.Provisional);

            // Items and augments intentionally empty for this source (ADR 0012 §4).
            var snapshot = new GameDataSnapshot(
                DdragonVersion: null, // null on PBE; a later live source may set it
                SetLabel: setLabel,
                Provenance: provenance,
                Units: units,
                Traits: traits,
                Items: [],
                Augments: [],
                UnitTraitLinks: links,
                TraitThresholds: []);

            await repository.ApplyAsync(snapshot, ct);

            logger.LogInformation(
                "Sync complete: {Set} ({Patchline}/{Status}) — {Units} units, {Traits} traits.",
                setLabel, data.Patchline, data.Status, units.Count, traits.Count);

            return new GameDataSyncResult(true, data.SetKey, setLabel, units.Count, traits.Count, 0, 0);
        }
        finally
        {
            Gate.Release();
        }
    }
}
