using Domain.Users;

namespace Application.Auth;

/// <summary>Use case: an Admin changes a user's role. Returns false when the user does not exist.</summary>
public sealed class ChangeUserRole(IUserRepository users)
{
    public Task<bool> ExecuteAsync(long userId, Role role, CancellationToken ct = default) =>
        users.UpdateRoleAsync(userId, role, ct);
}
