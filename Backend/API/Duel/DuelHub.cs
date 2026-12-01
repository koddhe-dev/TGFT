using System.Security.Claims;
using Api.Auth;
using Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Api.Duel;

/// <summary>
/// SignalR hub for the 1v1 positioning duel (Prompt n°2). Thin: it only forwards the caller's
/// connection + identity to the {@see DuelSessionManager}, which owns all state and the timer.
/// </summary>
[Authorize(Policy = AuthPolicies.Member)]
public sealed class DuelHub(DuelSessionManager manager) : Hub<IDuelClient>
{
    /// <summary>Create a game (Contributeur/Admin only). Returns the join code, or null if refused.</summary>
    public Task<string?> Create() => manager.CreateAsync(Context.ConnectionId, UserId(), Username(), CanCreate());

    public Task Join(string code) => manager.JoinAsync(Context.ConnectionId, UserId(), Username(), code);

    public Task UpdateBoard(string b, string? a) => manager.UpdateBoardAsync(Context.ConnectionId, b, a);

    public Task Ready() => manager.ReadyAsync(Context.ConnectionId);

    public Task SetDuration(int seconds) => manager.SetDurationAsync(Context.ConnectionId, seconds);

    public Task SendChat(string text) => manager.ChatAsync(Context.ConnectionId, text);

    public Task Vote(string winner) => manager.VoteAsync(Context.ConnectionId, winner);

    public Task RequestReplay() => manager.ReplayAsync(Context.ConnectionId);

    public Task Leave() => manager.LeaveAsync(Context.ConnectionId);

    public override Task OnDisconnectedAsync(Exception? exception) =>
        manager.LeaveAsync(Context.ConnectionId);

    private long UserId() => Context.User?.UserId() ?? 0;

    private string Username() => Context.User?.FindFirstValue("name") ?? "Joueur";

    private bool CanCreate() =>
        Enum.TryParse(Context.User?.FindFirstValue("role"), out Role role) && role >= Role.Contributeur;
}
