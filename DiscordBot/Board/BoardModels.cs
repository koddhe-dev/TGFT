namespace Bot.Board;

/// <summary>A resolved unit from the API (/api/board/resolve), ready to draw.</summary>
public sealed record ResolvedUnit(string Pos, string? ImagePath, int Star, int? Cost, IReadOnlyList<string> ItemImagePaths);

/// <summary>Both boards of a scenario, resolved to icon paths.</summary>
public sealed record ResolvedScenario(IReadOnlyList<ResolvedUnit> Mine, IReadOnlyList<ResolvedUnit> Opponent);
