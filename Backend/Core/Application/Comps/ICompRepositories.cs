namespace Application.Comps;

/// <summary>Ports for the comps hub (ADR 0007). Dapper implementations live in Infrastructure.</summary>
public interface ICompRepository
{
    Task<IReadOnlyList<CompListItemDto>> ListAsync(long gameVersionId, CancellationToken ct = default);
    Task<CompDetailDto?> GetAsync(long id, CancellationToken ct = default);
    Task<long> CreateAsync(CompWriteDto dto, long? userId, CancellationToken ct = default);
    Task<bool> UpdateAsync(long id, CompWriteDto dto, CancellationToken ct = default);
    Task<bool> DeleteAsync(long id, CancellationToken ct = default);
    Task ReorderAsync(IReadOnlyList<CompOrderDto> items, CancellationToken ct = default);
}

public interface IConditionRepository
{
    Task<IReadOnlyList<ConditionGroupDto>> ListAsync(long gameVersionId, CancellationToken ct = default);
    Task<long> CreateAsync(ConditionWriteDto dto, long? userId, CancellationToken ct = default);
    Task<bool> UpdateAsync(long id, ConditionWriteDto dto, CancellationToken ct = default);
    Task<bool> DeleteAsync(long id, CancellationToken ct = default);
}

public interface IEarlyBoardRepository
{
    Task<IReadOnlyList<EarlyBoardDto>> ListAsync(long gameVersionId, CancellationToken ct = default);
    Task<EarlyBoardDto?> GetAsync(long id, CancellationToken ct = default);
    Task<long> CreateAsync(EarlyBoardWriteDto dto, long? userId, CancellationToken ct = default);
    Task<bool> UpdateAsync(long id, EarlyBoardWriteDto dto, CancellationToken ct = default);
    Task<bool> DeleteAsync(long id, CancellationToken ct = default);
}

public interface IHoldingRepository
{
    Task<IReadOnlyList<HoldingDto>> ListAsync(long gameVersionId, CancellationToken ct = default);
    /// <summary>Replace the whole holdings tierlist for a game version (upsert + prune).</summary>
    Task ReplaceAsync(HoldingsWriteDto dto, CancellationToken ct = default);
}
