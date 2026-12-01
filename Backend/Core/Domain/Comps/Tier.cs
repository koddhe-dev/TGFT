namespace Domain.Comps;

/// <summary>
/// Tierlist rank, shared by comps, conditions (contextual), early boards and holdings (ADR 0007).
/// Member names match the MySQL ENUM('S','A','B','C','X'); declaration order is the display order
/// (S strongest → X worst), which also drives ORDER BY tier at the DB level.
/// </summary>
public enum Tier
{
    S,
    A,
    B,
    C,
    X,
}
