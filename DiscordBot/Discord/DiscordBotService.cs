using Bot.Board;
using global::Discord;
using global::Discord.WebSocket;

namespace Bot.Discord;

/// <summary>
/// The Discord side of the bot. Logs into the gateway, registers the slash commands (board + tierlist
/// + augment + item + compos, ADR 0010), and dispatches interactions. Board rendering (ADR 0006) is
/// kept here; the group commands live in <see cref="BotCommands"/>. The bot is outbound-only and
/// consumes the API, never the DB.
/// </summary>
public sealed class DiscordBotService(
    DiscordSocketClient client,
    BotCommands commands,
    BoardResolveClient resolve,
    BoardImageRenderer renderer,
    IConfiguration config,
    ILogger<DiscordBotService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        string? token = config["DISCORD_BOT_TOKEN"];
        if (string.IsNullOrWhiteSpace(token))
        {
            logger.LogWarning("DISCORD_BOT_TOKEN not set — the bot will not connect to Discord.");
            return;
        }

        client.Log += OnLog;
        client.Ready += OnReady;
        client.GuildAvailable += OnGuildAvailable;
        // Re-register when the bot is (re-)added to the guild: leaving a guild wipes its commands.
        client.JoinedGuild += OnJoinedGuild;
        client.SlashCommandExecuted += OnSlashCommand;
        client.AutocompleteExecuted += commands.HandleAutocompleteAsync;

        await client.LoginAsync(TokenType.Bot, token);
        await client.StartAsync();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await client.LogoutAsync();
        await client.StopAsync();
    }

    private int _globalRegistered; // 0 = not yet, 1 = done (global commands, once per process)
    private readonly HashSet<ulong> _registeredGuilds = new(); // guilds whose commands are registered

    private async Task OnReady()
    {
        // With a configured guild, wait for GuildAvailable (guilds load after Ready). Without one,
        // register global commands here (can take up to an hour to appear).
        if (ParseUlong(config["DISCORD_GUILD_ID"]) != 0) return;
        if (Interlocked.Exchange(ref _globalRegistered, 1) == 1) return;
        try
        {
            await client.BulkOverwriteGlobalApplicationCommandsAsync(CommandDefinitions.All());
            logger.LogInformation("Slash commands registered (global).");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to register global commands.");
        }
    }

    private Task OnGuildAvailable(SocketGuild guild) => EnsureGuildRegisteredAsync(guild);

    /// <summary>Fires when the bot is added to a guild. Leaving a guild deletes its commands, so
    /// forget it and let the ensure below re-register them on the fresh join.</summary>
    private Task OnJoinedGuild(SocketGuild guild)
    {
        lock (_registeredGuilds) _registeredGuilds.Remove(guild.Id);
        return EnsureGuildRegisteredAsync(guild);
    }

    /// <summary>Register the configured guild's commands once (keyed on the guild, not the process),
    /// so GuildAvailable and JoinedGuild share one idempotent path.</summary>
    private async Task EnsureGuildRegisteredAsync(SocketGuild guild)
    {
        ulong guildId = ParseUlong(config["DISCORD_GUILD_ID"]);
        if (guildId == 0 || guild.Id != guildId) return;
        lock (_registeredGuilds)
        {
            if (!_registeredGuilds.Add(guild.Id)) return;
        }
        try
        {
            await guild.BulkOverwriteApplicationCommandAsync(CommandDefinitions.All());
            logger.LogInformation("Slash commands registered on guild {Guild}.", guild.Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to register commands on guild {GuildId}.", guild.Id);
        }
    }

    private async Task OnSlashCommand(SocketSlashCommand command)
    {
        if (command.CommandName == "board")
        {
            await HandleBoardAsync(command);
            return;
        }
        await commands.HandleSlashAsync(command);
    }

    private async Task HandleBoardAsync(SocketSlashCommand command)
    {
        try
        {
            await command.DeferAsync();
            string url = command.Data.Options.FirstOrDefault(o => o.Name == "url")?.Value as string ?? "";
            byte[]? image = await RenderAsync(url);
            if (image is null)
            {
                await command.FollowupAsync("URL de board invalide ou données de jeu indisponibles.");
                return;
            }
            using var ms = new MemoryStream(image);
            await command.FollowupWithFileAsync(ms, "board.png");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "/board handler failed");
            try { await command.FollowupAsync("Erreur pendant le rendu du board."); }
            catch { /* interaction already gone */ }
        }
    }

    /// <summary>Render a scenario URL to a PNG, or null if it resolves to nothing.</summary>
    public async Task<byte[]?> RenderAsync(string url, CancellationToken ct = default)
    {
        try
        {
            ResolvedScenario? scenario = await resolve.ResolveAsync(url, ct);
            if (scenario is null || (scenario.Mine.Count == 0 && scenario.Opponent.Count == 0)) return null;
            return renderer.Render(scenario);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to render board for URL {Url}", url);
            return null;
        }
    }

    /// <summary>Render + post a scenario image to a channel (used by the site export endpoint).</summary>
    public async Task<bool> PostToChannelAsync(ulong channelId, string url, string? title, string? author, CancellationToken ct = default)
    {
        byte[]? image = await RenderAsync(url, ct);
        if (image is null) return false;
        if (client.GetChannel(channelId) is not IMessageChannel channel)
        {
            logger.LogWarning("Channel {ChannelId} not found or not a text channel.", channelId);
            return false;
        }
        string text = BuildCaption(title, author);
        using var ms = new MemoryStream(image);
        await channel.SendFileAsync(ms, "board.png", text);
        return true;
    }

    private static string BuildCaption(string? title, string? author)
    {
        string caption = string.IsNullOrWhiteSpace(title) ? "Board TFT" : title!;
        return string.IsNullOrWhiteSpace(author) ? caption : $"{caption} — partagé par {author}";
    }

    private Task OnLog(LogMessage msg)
    {
        logger.LogInformation("[Discord] {Source}: {Message}", msg.Source, msg.Message);
        return Task.CompletedTask;
    }

    private static ulong ParseUlong(string? value) => ulong.TryParse(value, out ulong v) ? v : 0;
}
