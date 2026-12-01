using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Domain.Users;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Api.Auth;

/// <summary>
/// Issues and validates the application session: a signed JWT carried in an httpOnly cookie
/// (see Prompt n°1). HS256 with a key derived from AUTH_JWT_SECRET. No refresh token — a new
/// /api/auth/login is enough to re-authenticate.
/// </summary>
public sealed class SessionTokenService
{
    public const string CookieName = "tgft_session";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private readonly SymmetricSecurityKey _key;
    private readonly JsonWebTokenHandler _handler = new();

    public SessionTokenService(IConfiguration config, IHostEnvironment env)
    {
        string? secret = config["AUTH_JWT_SECRET"];
        byte[] keyBytes;
        if (!string.IsNullOrWhiteSpace(secret))
        {
            // SHA-256 gives a fixed 256-bit key so any secret length is valid for HS256.
            keyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        }
        else if (!env.IsProduction())
        {
            // Dev convenience: run without config. Ephemeral key -> sessions drop on restart.
            keyBytes = RandomNumberGenerator.GetBytes(32);
        }
        else
        {
            throw new InvalidOperationException("Missing AUTH_JWT_SECRET (required in Production).");
        }
        _key = new SymmetricSecurityKey(keyBytes);
    }

    public string Issue(User user)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", user.Id.ToString()),
                new Claim("role", user.Role.ToString()),
                new Claim("name", user.Username),
            ]),
            Expires = DateTime.UtcNow.Add(Lifetime),
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256),
        };
        return _handler.CreateToken(descriptor);
    }

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = _key,
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = "name",
        RoleClaimType = "role",
    };
}
