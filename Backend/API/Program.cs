using System.Net.Http.Json;
using System.Security.Claims;
using Api.Auth;
using Api.BackgroundServices;
using Api.Board;
using Api.Duel;
using Application.Auth;
using Application.GameData;
using Domain.Users;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<GameDataSyncHostedService>();
builder.Services.AddHostedService<SpotcheckRetentionHostedService>();

// Discord auth (Prompt n°1): JWT session in an httpOnly cookie + hierarchical role policies.
var sessionTokens = new SessionTokenService(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(sessionTokens);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // keep "sub" / "role" claim names literal
        options.TokenValidationParameters = sessionTokens.ValidationParameters;
        options.Events = new JwtBearerEvents
        {
            // The session JWT rides in a cookie, not an Authorization header.
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Cookies.TryGetValue(SessionTokenService.CookieName, out string? token))
                    ctx.Token = token;
                return Task.CompletedTask;
            },
            // A user blocked after their session was issued loses access on their next request
            // (the JWT is otherwise still valid until it expires). See migration 0012.
            OnTokenValidated = async ctx =>
            {
                string? sub = ctx.Principal?.FindFirstValue("sub");
                if (long.TryParse(sub, out long userId))
                {
                    var users = ctx.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                    User? user = await users.GetByIdAsync(userId, ctx.HttpContext.RequestAborted);
                    if (user is null || user.IsBlocked)
                        ctx.Fail("User is blocked or no longer exists.");
                }
            },
        };
    });
builder.Services.AddTgftAuthorization();

// 1v1 positioning duel: real-time hub + in-memory session state (Prompt n°2). No DB.
// camelCase payloads so the Angular client sees the usual JS property names.
builder.Services.AddSignalR().AddJsonProtocol(o =>
    o.PayloadSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
builder.Services.AddSingleton<DuelSessionManager>();

// HttpClient for forwarding Discord export requests to the bot (Prompt n°2 annexe).
builder.Services.AddHttpClient();

var app = builder.Build();

// Run DbUp migrations at startup (see CLAUDE.md / ADR 0001).
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().Run();
}

// One-off CLI: `dotnet run --project Backend/API -- sync-game-data` (also usable in the container /
// docker-compose). Runs a single game-data sync and exits with a non-zero code on failure — e.g. the
// configured set key is missing from the source (ADR 0012). Kestrel never starts in this mode.
if (args.Contains("sync-game-data"))
{
    using var scope = app.Services.CreateScope();
    var sync = scope.ServiceProvider.GetRequiredService<IGameDataSyncService>();
    try
    {
        GameDataSyncResult r = await sync.SyncAsync(force: true, CancellationToken.None);
        Console.WriteLine($"Sync OK: {r.SetLabel} — {r.Units} units, {r.Traits} traits.");
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Sync FAILED: {ex.Message}");
        return 1;
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<DuelHub>("/hub/duel");

// Board resolution for the Discord bot: decode a scenario URL to icon paths (anonymous: only reveals
// positions the caller already holds in the URL).
app.MapGet("/api/board/resolve",
    async (IGameDataReadRepository repo, string? b, string? a, string? eb, string? ea, CancellationToken ct) =>
    {
        GameDataDto? data = await repo.GetCurrentAsync(ct);
        return data is null ? Results.NoContent() : Results.Ok(BoardCodec.Resolve(data, b, a, eb, ea));
    })
    .WithName("ResolveBoard");

// Site -> Discord: ask the bot to render + post a scenario image to the group channel.
app.MapPost("/api/discord/export",
    async (DiscordExportRequest req, IHttpClientFactory httpFactory, IConfiguration cfg, ClaimsPrincipal user, CancellationToken ct) =>
    {
        string? botUrl = cfg["BOT_INTERNAL_URL"];
        if (string.IsNullOrEmpty(botUrl))
            return Results.Problem("Export Discord non configuré (BOT_INTERNAL_URL manquant).", statusCode: 503);

        HttpClient client = httpFactory.CreateClient();
        using var msg = new HttpRequestMessage(HttpMethod.Post, $"{botUrl}/internal/post-board");
        msg.Headers.Add("X-Bot-Secret", cfg["BOT_INTERNAL_SECRET"] ?? "");
        msg.Content = JsonContent.Create(new { url = req.Url, title = req.Title, author = user.FindFirstValue("name") });
        try
        {
            using HttpResponseMessage res = await client.SendAsync(msg, ct);
            return res.IsSuccessStatusCode
                ? Results.Accepted()
                : Results.Problem("Le bot n'a pas pu poster l'image.", statusCode: 502);
        }
        catch (HttpRequestException)
        {
            return Results.Problem("Bot Discord injoignable.", statusCode: 502);
        }
    })
    .RequireAuthorization(AuthPolicies.Member)
    .WithName("DiscordExport");

// Serve downloaded game icons from disk (image_path is relative to this root).
string imagesPath = Path.GetFullPath(
    builder.Configuration.GetValue<string>("CommunityDragon:ImagesPath") ?? "images");
Directory.CreateDirectory(imagesPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imagesPath),
    RequestPath = "/images",
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithName("Health");

// Current-set game data for the builder.
app.MapGet("/api/game-data", async (IGameDataReadRepository repo, CancellationToken ct) =>
    {
        var data = await repo.GetCurrentAsync(ct);
        return data is null ? Results.NoContent() : Results.Ok(data);
    })
    .WithName("GetGameData");

// Manual sync trigger (admin only). force=true rebuilds the cache even when the remote version
// is unchanged (e.g. after a mapping fix).
app.MapPost("/admin/sync", async (IGameDataSyncService sync, bool? force, CancellationToken ct) =>
        Results.Ok(await sync.SyncAsync(force ?? false, ct)))
    .RequireAuthorization(AuthPolicies.Admin)
    .WithName("TriggerSync");

app.Run();
return 0;

/// <summary>Body of POST /api/discord/export: the scenario URL to render and an optional title.</summary>
public sealed record DiscordExportRequest(string Url, string? Title);
