using Application.Auth;
using Domain.Users;
using Xunit;

namespace Tests;

/// <summary>A blocked user is refused at login, and the block survives re-logging in (migration 0012).</summary>
public sealed class LoginBlockedTests
{
    private sealed class FakeOAuth(DiscordUserInfo info) : IDiscordOAuthClient
    {
        public string BuildAuthorizeUrl(string state) => "";
        public Task<DiscordUserInfo> ExchangeCodeAsync(string code, CancellationToken ct = default) => Task.FromResult(info);
    }

    private sealed class FakeUsers(User user) : IUserRepository
    {
        public Task<User> UpsertByDiscordAsync(DiscordUserInfo info, Role roleIfNew, CancellationToken ct = default) => Task.FromResult(user);
        public Task<long> CountAsync(CancellationToken ct = default) => Task.FromResult(1L);
        public Task<User?> GetByIdAsync(long id, CancellationToken ct = default) => Task.FromResult<User?>(user);
        public Task<IReadOnlyList<User>> ListAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<User>>([user]);
        public Task<bool> UpdateRoleAsync(long id, Role role, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> SetBlockedAsync(long id, bool blocked, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static LoginWithDiscord Sut(bool blocked)
    {
        var info = new DiscordUserInfo(123UL, "someone", null);
        var user = new User(1, 123UL, "someone", null, Role.Membre, DateTime.UtcNow, IsBlocked: blocked);
        return new LoginWithDiscord(new FakeOAuth(info), new FakeUsers(user));
    }

    [Fact]
    public async Task Blocked_user_is_refused()
    {
        await Assert.ThrowsAsync<UserBlockedException>(() => Sut(blocked: true).ExecuteAsync("code"));
    }

    [Fact]
    public async Task Allowed_user_signs_in()
    {
        User user = await Sut(blocked: false).ExecuteAsync("code");
        Assert.Equal("someone", user.Username);
        Assert.False(user.IsBlocked);
    }
}
