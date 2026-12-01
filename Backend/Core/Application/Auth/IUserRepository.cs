using Domain.Users;

namespace Application.Auth;

/// <summary>Port for user persistence (Dapper impl in Infrastructure). Keyed on Discord id.</summary>
public interface IUserRepository
{
    /// <summary>
    /// Insert-or-update by <paramref name="info"/>.DiscordId. On first insert the role is decided by
    /// the caller (first user = Admin); on update, username/avatar are refreshed and the role is kept.
    /// </summary>
    Task<User> UpsertByDiscordAsync(DiscordUserInfo info, Role roleIfNew, CancellationToken ct = default);

    /// <summary>Total user count — used to grant Admin to the very first user to sign in.</summary>
    Task<long> CountAsync(CancellationToken ct = default);

    Task<User?> GetByIdAsync(long id, CancellationToken ct = default);

    Task<IReadOnlyList<User>> ListAsync(CancellationToken ct = default);

    /// <summary>Returns false when no user has the given id.</summary>
    Task<bool> UpdateRoleAsync(long id, Role role, CancellationToken ct = default);

    /// <summary>Block or unblock a user (Admin action). Returns false when no user has the given id.</summary>
    Task<bool> SetBlockedAsync(long id, bool blocked, CancellationToken ct = default);
}
