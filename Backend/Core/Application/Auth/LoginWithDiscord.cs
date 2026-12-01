using Domain.Users;

namespace Application.Auth;

/// <summary>
/// Use case: complete the Discord OAuth2 callback. Exchanges the code, upserts the user, and grants
/// Admin to the very first user to sign in (all others start as Membre — see CLAUDE.md).
/// </summary>
public sealed class LoginWithDiscord(IDiscordOAuthClient oauth, IUserRepository users)
{
    public async Task<User> ExecuteAsync(string code, CancellationToken ct = default)
    {
        DiscordUserInfo info = await oauth.ExchangeCodeAsync(code, ct);
        bool isFirstUser = await users.CountAsync(ct) == 0;
        Role roleIfNew = isFirstUser ? Role.Admin : Role.Membre;
        User user = await users.UpsertByDiscordAsync(info, roleIfNew, ct);

        // A blocked user is refused at login (the upsert keeps is_blocked untouched, so re-logging in
        // does not clear the block).
        if (user.IsBlocked)
            throw new UserBlockedException();

        return user;
    }
}
