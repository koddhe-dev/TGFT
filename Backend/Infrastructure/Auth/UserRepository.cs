using System.Data;
using Application.Auth;
using Dapper;
using Domain.Users;
using Infrastructure.Persistence;

namespace Infrastructure.Auth;

/// <summary>Dapper implementation of <see cref="IUserRepository"/>. Keyed on discord_id.</summary>
public sealed class UserRepository(IDbConnectionFactory connectionFactory) : IUserRepository
{
    // id/discord_id are BIGINT UNSIGNED -> MySqlConnector yields UInt64; role ENUM string -> Dapper
    // maps to the Role enum by member name.
    private sealed record UserRow(ulong Id, ulong DiscordId, string Username, string? Avatar, Role Role, DateTime JoinedAt, bool IsBlocked);

    private const string SelectColumns =
        "id AS Id, discord_id AS DiscordId, username AS Username, avatar AS Avatar, role AS Role, joined_at AS JoinedAt, is_blocked AS IsBlocked";

    public async Task<User> UpsertByDiscordAsync(DiscordUserInfo info, Role roleIfNew, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);

        // On an existing user, only refresh the profile — never the role (managed by an Admin).
        await conn.ExecuteAsync(
            """
            INSERT INTO `user` (discord_id, username, avatar, role)
            VALUES (@DiscordId, @Username, @Avatar, @Role)
            ON DUPLICATE KEY UPDATE username = VALUES(username), avatar = VALUES(avatar);
            """,
            new { info.DiscordId, info.Username, info.Avatar, Role = roleIfNew.ToString() });

        UserRow row = await conn.QuerySingleAsync<UserRow>(
            $"SELECT {SelectColumns} FROM `user` WHERE discord_id = @DiscordId;",
            new { info.DiscordId });
        return ToDomain(row);
    }

    public async Task<long> CountAsync(CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM `user`;");
    }

    public async Task<User?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        UserRow? row = await conn.QuerySingleOrDefaultAsync<UserRow>(
            $"SELECT {SelectColumns} FROM `user` WHERE id = @id;", new { id });
        return row is null ? null : ToDomain(row);
    }

    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<UserRow>(
            $"SELECT {SelectColumns} FROM `user` ORDER BY joined_at ASC;");
        return rows.Select(ToDomain).ToList();
    }

    public async Task<bool> UpdateRoleAsync(long id, Role role, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        int affected = await conn.ExecuteAsync(
            "UPDATE `user` SET role = @role WHERE id = @id;",
            new { id, role = role.ToString() });
        return affected > 0;
    }

    public async Task<bool> SetBlockedAsync(long id, bool blocked, CancellationToken ct = default)
    {
        using IDbConnection conn = await connectionFactory.OpenConnectionAsync(ct);
        int affected = await conn.ExecuteAsync(
            "UPDATE `user` SET is_blocked = @blocked WHERE id = @id;",
            new { id, blocked = blocked ? 1 : 0 });
        return affected > 0;
    }

    private static User ToDomain(UserRow r) =>
        new((long)r.Id, r.DiscordId, r.Username, r.Avatar, r.Role, r.JoinedAt, r.IsBlocked);
}
