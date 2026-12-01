namespace Application.GameData;

/// <summary>Reads the current-set game-data cache for the builder.</summary>
public interface IGameDataReadRepository
{
    /// <summary>Returns the current-set game data, or null if no set has been synced yet.</summary>
    Task<GameDataDto?> GetCurrentAsync(CancellationToken ct = default);
}
