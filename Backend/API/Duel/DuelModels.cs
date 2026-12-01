namespace Api.Duel;

/// <summary>Server-authoritative phases of a 1v1 positioning duel (Prompt n°2). In-memory only.</summary>
public enum DuelPhase
{
    Waiting,      // one player, awaiting the second
    Preparation,  // both build freely, boards mutually visible, no timer
    Scouting,     // 20s countdown, move-only, can peek at the opponent
    Reveal,       // locked; boards face to face + written debate + optional vote + replay
    Cancelled,    // a player left; terminal
}

/// <summary>An opaque encoded board (the builder's URL params). The server relays, never parses it.</summary>
public sealed class EncodedBoard
{
    public string B { get; set; } = "";
    public string? A { get; set; }
}

/// <summary>A connected player and their boards (current + the build validated before scouting).</summary>
public sealed class DuelPlayer
{
    public required string ConnectionId { get; set; }
    public required long UserId { get; set; }
    public required string Username { get; set; }
    public EncodedBoard Current { get; set; } = new();
    public EncodedBoard Validated { get; set; } = new();
    public bool Ready { get; set; }
    public bool ReplayReady { get; set; }
}

/// <summary>One side as seen in a snapshot.</summary>
public sealed record PlayerView(string Username, string B, string? A, bool Ready);

/// <summary>Per-connection view of the session (You vs Opponent differ per recipient).</summary>
public sealed record DuelSnapshot(
    string Code,
    string Phase,
    int PlayerCount,
    int RemainingSeconds,
    int ScoutingSeconds,
    bool IsCreator,
    PlayerView You,
    PlayerView? Opponent);

/// <summary>Strongly-typed client methods pushed from the server.</summary>
public interface IDuelClient
{
    Task GameState(DuelSnapshot state);
    Task OpponentBoard(string b, string? a);
    Task Timer(int remaining);
    Task Chat(string sender, string text);
    Task Vote(string sender, string winner);
    Task Cancelled(string reason);
    Task ErrorMessage(string message);
}
