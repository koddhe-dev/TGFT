namespace Application.Spotchecks;

/// <summary>Port for the augment Spotcheck store (ADR 0011). Dapper implementation in Infrastructure.</summary>
public interface ISpotcheckRepository
{
    /// <summary>Spotchecks of a game version, newest first. <paramref name="userId"/> drives the
    /// per-row "Played" flag (null = anonymous/never played).</summary>
    Task<IReadOnlyList<SpotcheckListItemDto>> ListAsync(long gameVersionId, long? userId, CancellationToken ct = default);

    /// <summary>Playable detail (images + stage + slots). "Played" computed for <paramref name="userId"/>.</summary>
    Task<SpotcheckDetailDto?> GetAsync(long id, long? userId, CancellationToken ct = default);

    Task<long> CreateAsync(SpotcheckWriteDto dto, long? userId, CancellationToken ct = default);

    Task<bool> DeleteAsync(long id, CancellationToken ct = default);

    /// <summary>created_by of a spotcheck (null when the row doesn't exist, or the author is unknown).
    /// Distinguish the two with a follow-up existence check if needed.</summary>
    Task<(bool Exists, long? OwnerId)> GetOwnerAsync(long id, CancellationToken ct = default);

    /// <summary>Purge spotchecks older than <paramref name="days"/> days (retention). Returns the count
    /// deleted. Children cascade.</summary>
    Task<int> DeleteExpiredAsync(int days, CancellationToken ct = default);

    /// <summary>Records (or replaces) the caller's attempt. False when the spotcheck doesn't exist.</summary>
    Task<bool> SubmitAttemptAsync(long id, long userId, SpotcheckAttemptWriteDto dto, CancellationToken ct = default);

    /// <summary>Whether <paramref name="userId"/> has an attempt on this spotcheck (gates justifications).</summary>
    Task<bool> HasPlayedAsync(long id, long userId, CancellationToken ct = default);

    /// <summary>Author pick first, then every attempt. Null when the spotcheck doesn't exist.</summary>
    Task<SpotcheckJustificationsDto?> GetJustificationsAsync(long id, CancellationToken ct = default);

    /// <summary>The augment ids that are valid picks for a spotcheck (every first + non-null second).
    /// Empty when the spotcheck doesn't exist. Used to validate a submitted / author pick.</summary>
    Task<IReadOnlyCollection<long>> GetOptionAugmentIdsAsync(long id, CancellationToken ct = default);
}
