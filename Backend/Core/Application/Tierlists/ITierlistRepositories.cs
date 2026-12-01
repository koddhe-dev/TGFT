namespace Application.Tierlists;

/// <summary>Ports for the top-level Tier List tab (ADR 0009). Dapper implementations in Infrastructure.</summary>
public interface IAugmentTierRepository
{
    Task<IReadOnlyList<AugmentTierDto>> ListAsync(long gameVersionId, CancellationToken ct = default);
    /// <summary>Replace the whole augment tierlist for a game version (delete + reinsert).</summary>
    Task ReplaceAsync(AugmentTiersWriteDto dto, CancellationToken ct = default);
}

public interface IItemTierRepository
{
    Task<IReadOnlyList<ItemTierDto>> ListAsync(long gameVersionId, string? category, CancellationToken ct = default);
    /// <summary>Replace the ranking of one item category only (other categories stay untouched).</summary>
    Task ReplaceAsync(ItemTiersWriteDto dto, CancellationToken ct = default);
}
