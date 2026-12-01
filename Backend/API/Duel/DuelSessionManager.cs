using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.SignalR;

namespace Api.Duel;

/// <summary>
/// Holds all 1v1 duel sessions in memory (no DB, no persistence — Prompt n°2). Server-authoritative
/// for phases and the scouting timer. Broadcasts through a strongly-typed hub context so timer ticks
/// (fired off a background thread) reach clients without a live hub instance.
/// </summary>
public sealed class DuelSessionManager(IHubContext<DuelHub, IDuelClient> hub)
{
    private const int DefaultScoutingSeconds = 20;
    private const int MinScoutingSeconds = 5;
    private const int MaxScoutingSeconds = 120;
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no ambiguous chars

    private sealed class Session
    {
        public required string Code { get; init; }
        public DuelPhase Phase { get; set; } = DuelPhase.Waiting;
        public DuelPlayer? P1 { get; set; }
        public DuelPlayer? P2 { get; set; }
        public int Remaining { get; set; }
        /// <summary>Scouting duration chosen by the creator during preparation.</summary>
        public int ScoutSeconds { get; set; } = DefaultScoutingSeconds;
        public Timer? Ticker { get; set; }
        public readonly Lock Gate = new();
    }

    private readonly ConcurrentDictionary<string, Session> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _connToCode = new();

    // --- hub-facing operations -------------------------------------------------

    public async Task<string?> CreateAsync(string conn, long userId, string username, bool canCreate)
    {
        if (!canCreate)
        {
            await hub.Clients.Client(conn).ErrorMessage("Seuls les Contributeurs et Admins peuvent créer une partie.");
            return null;
        }

        string code = NewCode();
        var session = new Session { Code = code };
        session.P1 = new DuelPlayer { ConnectionId = conn, UserId = userId, Username = username };
        _sessions[code] = session;
        _connToCode[conn] = code;
        await hub.Groups.AddToGroupAsync(conn, code);
        await SendStateAsync(session);
        return code;
    }

    public async Task JoinAsync(string conn, long userId, string username, string code)
    {
        code = code.Trim().ToUpperInvariant();
        if (!_sessions.TryGetValue(code, out Session? session))
        {
            await hub.Clients.Client(conn).ErrorMessage("Partie introuvable.");
            return;
        }

        lock (session.Gate)
        {
            if (session.Phase == DuelPhase.Cancelled)
            {
                _ = hub.Clients.Client(conn).ErrorMessage("Partie annulée.");
                return;
            }
            if (session.P2 is not null || session.P1 is null)
            {
                _ = hub.Clients.Client(conn).ErrorMessage("La partie est déjà complète.");
                return;
            }
            session.P2 = new DuelPlayer { ConnectionId = conn, UserId = userId, Username = username };
            session.Phase = DuelPhase.Preparation;
        }
        _connToCode[conn] = code;
        await hub.Groups.AddToGroupAsync(conn, code);
        await SendStateAsync(session);
    }

    public async Task UpdateBoardAsync(string conn, string b, string? a)
    {
        if (!TryResolve(conn, out Session? session, out DuelPlayer? me, out DuelPlayer? other)) return;

        bool relay;
        lock (session.Gate)
        {
            // Editable while preparing; move-only during scouting (client-enforced, still just relayed).
            relay = session.Phase is DuelPhase.Preparation or DuelPhase.Scouting;
            if (!relay) return;
            me.Current = new EncodedBoard { B = b, A = a };
        }
        // Live opponent scouting: push the move to the other player only.
        if (relay && other is not null)
            await hub.Clients.Client(other.ConnectionId).OpponentBoard(b, a);
    }

    public async Task ReadyAsync(string conn)
    {
        if (!TryResolve(conn, out Session? session, out DuelPlayer? me, out _)) return;

        bool startScouting = false;
        lock (session.Gate)
        {
            if (session.Phase != DuelPhase.Preparation) return;
            me.Ready = true;
            if (session.P1?.Ready == true && session.P2?.Ready == true)
            {
                // Freeze the validated build of each player, then start the authoritative countdown.
                session.P1!.Validated = Clone(session.P1.Current);
                session.P2!.Validated = Clone(session.P2.Current);
                session.Phase = DuelPhase.Scouting;
                session.Remaining = session.ScoutSeconds;
                startScouting = true;
            }
        }
        await SendStateAsync(session);
        if (startScouting) StartTicker(session);
    }

    /// <summary>Creator picks the scouting countdown (during waiting/preparation only).</summary>
    public async Task SetDurationAsync(string conn, int seconds)
    {
        if (!TryResolve(conn, out Session? session, out _, out _)) return;
        lock (session.Gate)
        {
            if (session.P1?.ConnectionId != conn) return; // creator only
            if (session.Phase is not (DuelPhase.Waiting or DuelPhase.Preparation)) return;
            session.ScoutSeconds = Math.Clamp(seconds, MinScoutingSeconds, MaxScoutingSeconds);
        }
        await SendStateAsync(session);
    }

    public async Task ChatAsync(string conn, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!TryResolve(conn, out Session? session, out DuelPlayer? me, out _)) return;
        await hub.Clients.Group(session.Code).Chat(me.Username, text.Trim());
    }

    public async Task VoteAsync(string conn, string winner)
    {
        if (!TryResolve(conn, out Session? session, out DuelPlayer? me, out _)) return;
        await hub.Clients.Group(session.Code).Vote(me.Username, winner);
    }

    public async Task ReplayAsync(string conn)
    {
        if (!TryResolve(conn, out Session? session, out DuelPlayer? me, out _)) return;

        bool restart = false;
        lock (session.Gate)
        {
            if (session.Phase != DuelPhase.Reveal) return;
            me.ReplayReady = true;
            if (session.P1?.ReplayReady == true && session.P2?.ReplayReady == true)
            {
                // Restore the validated builds so each player resumes from their pre-scouting board.
                foreach (DuelPlayer p in Players(session))
                {
                    p.Current = Clone(p.Validated);
                    p.Ready = false;
                    p.ReplayReady = false;
                }
                session.Phase = DuelPhase.Preparation;
                restart = true;
            }
        }
        await SendStateAsync(session);
        if (restart)
        {
            // Re-seed each side's view of the opponent with the restored board.
            foreach (DuelPlayer p in Players(session))
            {
                DuelPlayer? opp = Opponent(session, p);
                if (opp is not null)
                    await hub.Clients.Client(p.ConnectionId).OpponentBoard(opp.Current.B, opp.Current.A);
            }
        }
    }

    public async Task LeaveAsync(string conn)
    {
        if (!_connToCode.TryRemove(conn, out string? code)) return;
        if (!_sessions.TryGetValue(code, out Session? session)) return;

        DuelPlayer? other;
        lock (session.Gate)
        {
            other = session.P1?.ConnectionId == conn ? session.P2 : session.P1;
            session.Phase = DuelPhase.Cancelled;
            session.Ticker?.Dispose();
            session.Ticker = null;
        }
        _sessions.TryRemove(code, out _);
        if (other is not null)
        {
            _connToCode.TryRemove(other.ConnectionId, out _);
            await hub.Clients.Client(other.ConnectionId).Cancelled("Ton adversaire a quitté la partie.");
        }
    }

    // --- timer -----------------------------------------------------------------

    private void StartTicker(Session session)
    {
        session.Ticker = new Timer(_ => OnTick(session), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private void OnTick(Session session)
    {
        bool reveal = false;
        int remaining;
        lock (session.Gate)
        {
            if (session.Phase != DuelPhase.Scouting) return;
            session.Remaining--;
            remaining = session.Remaining;
            if (remaining <= 0)
            {
                session.Phase = DuelPhase.Reveal;
                session.Ticker?.Dispose();
                session.Ticker = null;
                reveal = true;
            }
        }
        _ = hub.Clients.Group(session.Code).Timer(Math.Max(0, remaining));
        if (reveal) _ = SendStateAsync(session);
    }

    // --- helpers ---------------------------------------------------------------

    private async Task SendStateAsync(Session session)
    {
        foreach (DuelPlayer p in Players(session))
        {
            DuelPlayer? opp = Opponent(session, p);
            var snap = new DuelSnapshot(
                session.Code,
                session.Phase.ToString(),
                (session.P1 is null ? 0 : 1) + (session.P2 is null ? 0 : 1),
                session.Remaining,
                session.ScoutSeconds,
                IsCreator: session.P1?.ConnectionId == p.ConnectionId,
                You: ToView(p),
                Opponent: opp is null ? null : ToView(opp));
            await hub.Clients.Client(p.ConnectionId).GameState(snap);
        }
    }

    private static PlayerView ToView(DuelPlayer p) => new(p.Username, p.Current.B, p.Current.A, p.Ready);

    private static IEnumerable<DuelPlayer> Players(Session s)
    {
        if (s.P1 is not null) yield return s.P1;
        if (s.P2 is not null) yield return s.P2;
    }

    private static DuelPlayer? Opponent(Session s, DuelPlayer p) => s.P1 == p ? s.P2 : s.P1;

    private static EncodedBoard Clone(EncodedBoard b) => new() { B = b.B, A = b.A };

    private bool TryResolve(string conn, out Session session, out DuelPlayer me, out DuelPlayer? other)
    {
        session = null!;
        me = null!;
        other = null;
        if (!_connToCode.TryGetValue(conn, out string? code) || !_sessions.TryGetValue(code, out Session? s))
            return false;
        DuelPlayer? p = s.P1?.ConnectionId == conn ? s.P1 : s.P2?.ConnectionId == conn ? s.P2 : null;
        if (p is null) return false;
        session = s;
        me = p;
        other = Opponent(s, p);
        return true;
    }

    private string NewCode()
    {
        Span<char> buffer = stackalloc char[5];
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            string code = new(buffer);
            if (!_sessions.ContainsKey(code)) return code;
        }
        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }
}
