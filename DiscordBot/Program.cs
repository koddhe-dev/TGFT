using Bot.Api;
using Bot.Board;
using Bot.Discord;
using Discord;
using Discord.WebSocket;

var builder = WebApplication.CreateBuilder(args);

// Bot consumes the API (board resolution, bot gateway) — never the DB directly (CLAUDE.md).
string apiBase = builder.Configuration["API_BASE_URL"] ?? "http://api:8080";
string botSecret = builder.Configuration["BOT_INTERNAL_SECRET"] ?? "";

builder.Services.AddHttpClient<BoardResolveClient>(c => c.BaseAddress = new Uri(apiBase));
builder.Services.AddHttpClient<BotApiClient>(c =>
{
    c.BaseAddress = new Uri(apiBase);
    // The bot gateway is guarded by the shared secret (ADR 0010); harmless on anonymous endpoints.
    if (botSecret.Length > 0) c.DefaultRequestHeaders.Add("X-Bot-Secret", botSecret);
});

// Single gateway client shared by the hosted service, the structure manager and the commands.
builder.Services.AddSingleton(new DiscordSocketClient(new DiscordSocketConfig
{
    GatewayIntents = GatewayIntents.Guilds,
}));
builder.Services.AddSingleton<BoardImageRenderer>();
builder.Services.AddSingleton<GuildStructure>();
builder.Services.AddSingleton<BotCommands>();
builder.Services.AddSingleton<DiscordBotService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DiscordBotService>());

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Site -> Discord: the API forwards export requests here (internal network only, shared secret).
app.MapPost("/internal/post-board",
    async (PostBoardRequest req, DiscordBotService bot, IConfiguration cfg, HttpRequest http, CancellationToken ct) =>
    {
        string expected = cfg["BOT_INTERNAL_SECRET"] ?? "";
        if (!string.Equals(http.Headers["X-Bot-Secret"].ToString(), expected, StringComparison.Ordinal))
            return Results.Unauthorized();

        ulong channelId = req.ChannelId ?? (ulong.TryParse(cfg["DISCORD_CHANNEL_ID"], out ulong c) ? c : 0);
        if (channelId == 0)
            return Results.Problem("Aucun salon Discord configuré (DISCORD_CHANNEL_ID).", statusCode: 503);

        bool ok = await bot.PostToChannelAsync(channelId, req.Url, req.Title, req.Author, ct);
        return ok ? Results.Accepted() : Results.Problem("Rendu ou envoi impossible.", statusCode: 502);
    });

app.Run();

/// <summary>Body of POST /internal/post-board (from the API's /api/discord/export).</summary>
public sealed record PostBoardRequest(string Url, string? Title, string? Author, ulong? ChannelId);
