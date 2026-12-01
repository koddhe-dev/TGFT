namespace Domain.Users;

/// <summary>
/// A group member, identified by their Discord account. Mono-tenant: one instance = one group,
/// so there is no tenant/group reference here (see CLAUDE.md).
/// </summary>
/// <param name="Id">Local primary key.</param>
/// <param name="DiscordId">Discord snowflake (stable identity across logins).</param>
/// <param name="Avatar">Discord avatar hash, or null for the default avatar.</param>
/// <param name="IsBlocked">True when an Admin has revoked this user's access (refused at login and
/// on every request). See migration 0012.</param>
public sealed record User(
    long Id,
    ulong DiscordId,
    string Username,
    string? Avatar,
    Role Role,
    DateTime JoinedAt,
    bool IsBlocked = false);
