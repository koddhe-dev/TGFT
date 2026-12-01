using Application.Auth;
using Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Auth;

/// <summary>Admin-only user administration: list members and change roles (see Prompt n°1).</summary>
[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthPolicies.Admin)]
public sealed class UsersController(IUserRepository users, ChangeUserRole changeUserRole) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<UserDto>> List(CancellationToken ct)
    {
        var all = await users.ListAsync(ct);
        return all.Select(u => u.ToDto()).ToList();
    }

    [HttpPatch("{id:long}/role")]
    public async Task<IActionResult> ChangeRole(long id, [FromBody] ChangeRoleRequest req, CancellationToken ct)
    {
        if (!Enum.TryParse(req.Role, out Role role))
            return BadRequest("Invalid role (expected Membre, Contributeur or Admin).");
        bool changed = await changeUserRole.ExecuteAsync(id, role, ct);
        return changed ? NoContent() : NotFound();
    }

    /// <summary>Block or unblock a user (going-live access control, migration 0012). An Admin cannot
    /// block themselves — that would lock the group out of its own administration.</summary>
    [HttpPatch("{id:long}/blocked")]
    public async Task<IActionResult> SetBlocked(long id, [FromBody] SetBlockedRequest req, CancellationToken ct)
    {
        if (req.Blocked && id == User.UserId())
            return BadRequest("Un Admin ne peut pas se bloquer lui-même.");
        bool changed = await users.SetBlockedAsync(id, req.Blocked, ct);
        return changed ? NoContent() : NotFound();
    }
}

public sealed record ChangeRoleRequest(string Role);

public sealed record SetBlockedRequest(bool Blocked);
