using System.Text;
using Bot.Api;
using global::Discord.WebSocket;

namespace Bot.Discord;

/// <summary>
/// Ensure-or-create for the categories and channels the bot manages (ADR 0010, block A). Idempotent:
/// finds the existing channel via the persisted mapping (or by name), creates only what is missing,
/// and never duplicates. Category names come from config with sensible defaults.
/// </summary>
public sealed class GuildStructure(BotApiClient api, IConfiguration config)
{
    public string TierlistsCategory => config["DISCORD_CATEGORY_TIERLISTS"] ?? "Tier Lists";
    public string ComposCategory => config["DISCORD_CATEGORY_COMPS"] ?? "Compos";

    /// <summary>Find the category by name (case-insensitive) or create it. Returns its channel id.</summary>
    public async Task<ulong> EnsureCategoryAsync(SocketGuild guild, string name)
    {
        SocketCategoryChannel? existing = guild.CategoryChannels
            .FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return existing.Id;

        var created = await guild.CreateCategoryChannelAsync(name);
        return created.Id;
    }

    /// <summary>
    /// Resolve the channel bound to (kind, comp) from the mapping (verifying it still exists), else
    /// find it by name under the category, else create it. Persists the mapping via the API.
    /// </summary>
    public async Task<ulong> EnsureChannelAsync(
        SocketGuild guild, long gameVersionId, string kind, long? compId,
        string channelName, ulong categoryId, IReadOnlyList<ChannelMap> maps)
    {
        ChannelMap? mapped = maps.FirstOrDefault(m => m.Kind == kind && m.CompId == compId);
        if (mapped is not null && guild.GetChannel(mapped.ChannelId) is not null)
            return mapped.ChannelId;

        SocketTextChannel? byName = guild.TextChannels.FirstOrDefault(c =>
            c.CategoryId == categoryId && string.Equals(c.Name, channelName, StringComparison.OrdinalIgnoreCase));

        ulong channelId;
        if (byName is not null)
        {
            channelId = byName.Id;
        }
        else
        {
            var created = await guild.CreateTextChannelAsync(channelName, p => p.CategoryId = categoryId);
            channelId = created.Id;
        }

        await api.UpsertChannelMapAsync(new ChannelMapWrite(gameVersionId, kind, compId, channelId));
        return channelId;
    }

    /// <summary>Discord channel slug: lowercase, alphanumerics and dashes only, collapsed.</summary>
    public static string Slugify(string name)
    {
        var sb = new StringBuilder(name.Length);
        bool lastDash = false;
        foreach (char c in name.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }
        }
        string slug = sb.ToString().Trim('-');
        if (slug.Length == 0) slug = "comp";
        return slug.Length > 90 ? slug[..90].TrimEnd('-') : slug;
    }
}
