using Domain.Users;

namespace Application.Auth;

/// <summary>Identity returned by Discord after the OAuth2 code exchange.</summary>
/// <param name="Avatar">Avatar hash (not a URL), or null for the default avatar.</param>
public sealed record DiscordUserInfo(ulong DiscordId, string Username, string? Avatar);

/// <summary>The signed-in user, shaped for the front (`/api/auth/me`). Role is the enum name.</summary>
public sealed record CurrentUserDto(long Id, string Username, string? AvatarUrl, string Role);

/// <summary>A user row for the admin list (`/api/users`).</summary>
public sealed record UserDto(long Id, string Username, string? AvatarUrl, string Role, DateTime JoinedAt, bool IsBlocked);

/// <summary>Maps domain users to DTOs, resolving the Discord avatar hash to a CDN URL.</summary>
public static class UserMapping
{
    public static string? AvatarUrl(ulong discordId, string? avatarHash) =>
        avatarHash is null ? null : $"https://cdn.discordapp.com/avatars/{discordId}/{avatarHash}.png";

    public static CurrentUserDto ToCurrentDto(this User u) =>
        new(u.Id, u.Username, AvatarUrl(u.DiscordId, u.Avatar), u.Role.ToString());

    public static UserDto ToDto(this User u) =>
        new(u.Id, u.Username, AvatarUrl(u.DiscordId, u.Avatar), u.Role.ToString(), u.JoinedAt, u.IsBlocked);
}
