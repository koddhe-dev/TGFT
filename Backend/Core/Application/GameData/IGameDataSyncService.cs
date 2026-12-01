namespace Application.GameData;

/// <summary>
/// Synchronises TFT game data (units, traits, items, augments) from the external
/// static source into the MySQL cache. Triggered at startup and on a daily schedule
/// (see ADR 0001 / ADR 0003).
/// </summary>
public interface IGameDataSyncService
{
    /// <param name="force">
    /// Re-download and re-upsert even when the remote version already matches the cache.
    /// Use after a mapping/filter change to rebuild rows without waiting for a version bump.
    /// </param>
    Task<GameDataSyncResult> SyncAsync(bool force = false, CancellationToken ct = default);
}

/// <param name="Changed">False when the remote version already matched the cache (no-op).</param>
public sealed record GameDataSyncResult(
    bool Changed,
    string Version,
    string SetLabel,
    int Units,
    int Traits,
    int Items,
    int Augments);
