using System.Text;
using Bot.Api;
using global::Discord;
using global::Discord.WebSocket;

namespace Bot.Discord;

/// <summary>
/// Handlers for the group commands (ADR 0010): /tierlist, /augment, /item and /compos sync|rebuild,
/// plus their autocomplete. Reads (/tierlist, /augment, /item) are open; channel creation and the
/// comp sync are reserved to Admin/Contributeur (role resolved via the API from the caller's
/// discord_id). All posted content is French; the bot never touches the DB.
/// </summary>
public sealed class BotCommands(
    DiscordSocketClient client,
    BotApiClient api,
    GuildStructure structure,
    IConfiguration config,
    ILogger<BotCommands> logger)
{
    private readonly string _imagesPath = config["CommunityDragon:ImagesPath"] ?? "/data/images";

    // Small autocomplete caches (60 s) so typing stays under Discord's 3 s budget.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);
    private readonly TtlCache<IReadOnlyList<BotAugment>> _augCache = new(CacheTtl);
    private readonly TtlCache<IReadOnlyList<BotItem>> _itemCache = new(CacheTtl);
    private readonly TtlCache<IReadOnlyList<CompListItem>> _compCache = new(CacheTtl);

    /// <summary>A one-value cache that refetches after a TTL — keeps autocomplete under Discord's 3 s budget.</summary>
    private sealed class TtlCache<T>(TimeSpan ttl)
    {
        private DateTime _at;
        private T? _value;

        public async Task<T> GetAsync(Func<Task<T>> load)
        {
            if (_value is not null && DateTime.UtcNow - _at < ttl) return _value;
            _value = await load();
            _at = DateTime.UtcNow;
            return _value;
        }
    }

    // ---- Routing ------------------------------------------------------------

    public async Task HandleSlashAsync(SocketSlashCommand cmd)
    {
        try
        {
            switch (cmd.CommandName)
            {
                case "tierlist": await TierlistAsync(cmd); break;
                case "augment": await AugmentAsync(cmd); break;
                case "item": await ItemAsync(cmd); break;
                case "compos": await ComposAsync(cmd); break;
                case "spotcheck": await SpotcheckAsync(cmd); break;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Command /{Name} failed", cmd.CommandName);
            await SafeFollowupAsync(cmd, "Une erreur est survenue pendant l'exécution de la commande.");
        }
    }

    public async Task HandleAutocompleteAsync(SocketAutocompleteInteraction ac)
    {
        try
        {
            string typed = ac.Data.Current.Value?.ToString() ?? "";
            IEnumerable<AutocompleteResult> results = ac.Data.CommandName switch
            {
                "augment" => (await GetAugmentsAsync())
                    .Where(a => a.Name.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    .Take(25).Select(a => new AutocompleteResult(Trim(a.Name, 100), a.AugmentId.ToString())),
                "item" => (await GetItemsAsync())
                    .Where(i => i.Name.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    .Take(25).Select(i => new AutocompleteResult(Trim(i.Name, 100), i.ItemId.ToString())),
                "compos" => (await GetCompsAsync())
                    .Where(c => c.Name.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    .Take(25).Select(c => new AutocompleteResult(Trim(c.Name, 100), c.Id.ToString())),
                _ => [],
            };
            await ac.RespondAsync(results);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Autocomplete for /{Name} failed", ac.Data.CommandName);
            try { await ac.RespondAsync([]); } catch { /* already answered */ }
        }
    }

    // ---- /tierlist ----------------------------------------------------------

    private async Task TierlistAsync(SocketSlashCommand cmd)
    {
        await cmd.DeferAsync();

        string type = OptionString(cmd, "type") ?? "compos";
        string? rarete = OptionString(cmd, "rarete");
        string? rarity = rarete is null or "all" ? null : rarete;

        SocketGuild? guild = GuildOf(cmd);
        if (guild is null) { await cmd.FollowupAsync("Commande utilisable uniquement sur un serveur."); return; }

        BotVersion? version = await api.GetCurrentVersionAsync();
        if (version is null) { await cmd.FollowupAsync("Aucune version de jeu courante."); return; }

        (string kind, string channelName) = TierlistTarget(type);

        // Resolve the dedicated channel. Only Admin/Contributeur may trigger its creation; otherwise
        // fall back to posting in the current channel (reads stay open, ADR 0010 §5).
        var maps = await api.GetChannelMapsAsync(version.GameVersionId);
        ulong targetChannelId = ResolveExisting(guild, maps, kind, null);
        if (targetChannelId == 0)
        {
            if (await IsContributorAsync(cmd.User.Id))
            {
                ulong categoryId = await structure.EnsureCategoryAsync(guild, structure.TierlistsCategory);
                targetChannelId = await structure.EnsureChannelAsync(
                    guild, version.GameVersionId, kind, null, channelName, categoryId, maps);
            }
        }

        byte[]? image = await api.GetTierlistImageAsync(type, version.GameVersionId, rarity);
        if (image is null) { await cmd.FollowupAsync("Tier list indisponible (données manquantes)."); return; }

        IMessageChannel? dedicated = targetChannelId != 0 ? await GetChannelAsync<IMessageChannel>(targetChannelId) : null;
        if (dedicated is not null)
        {
            await dedicated.SendFileAsync(new MemoryStream(image), "tierlist.png");
            await cmd.FollowupAsync($"Tier list postée dans <#{targetChannelId}>.", ephemeral: true);
        }
        else
        {
            // No dedicated channel (and caller can't create one): post right here.
            await cmd.FollowupWithFileAsync(new MemoryStream(image), "tierlist.png");
        }
    }

    private static (string Kind, string ChannelName) TierlistTarget(string type) => type switch
    {
        "compos" => ("tierlist_compos", "tierlist-compos"),
        "augments" => ("tierlist_augments", "tierlist-augments"),
        _ => ("tierlist_items", "tierlist-items"), // items-craftable / items-emblem / items-forged
    };

    // ---- /augment & /item ---------------------------------------------------

    /// <summary>One looked-up entity (augment or item) rendered as a tier embed, with an optional
    /// second field (rarity for augments, category for items).</summary>
    private sealed record TierLookup(string Name, string? ImagePath, string? Tier, string? ExtraLabel, string? ExtraValue);

    private Task AugmentAsync(SocketSlashCommand cmd) =>
        LookupAsync(cmd, "augment", GetAugmentsAsync,
            all => (long id) => all.FirstOrDefault(a => a.AugmentId == id) is { } a
                ? new TierLookup(a.Name, a.ImagePath, a.Tier, "Rareté", RarityLabel(a.Rarity)) : null,
            "Aucun augment reconnu.");

    private Task ItemAsync(SocketSlashCommand cmd) =>
        LookupAsync(cmd, "item", GetItemsAsync,
            all => (long id) => all.FirstOrDefault(x => x.ItemId == id) is { } it
                ? new TierLookup(it.Name, it.ImagePath, it.Tier, string.IsNullOrEmpty(it.Category) ? null : "Catégorie", it.Category) : null,
            "Aucun objet reconnu.");

    private async Task LookupAsync<T>(SocketSlashCommand cmd, string prefix, Func<Task<IReadOnlyList<T>>> fetch,
        Func<IReadOnlyList<T>, Func<long, TierLookup?>> resolver, string emptyMessage)
    {
        await cmd.DeferAsync();
        IReadOnlyList<T> all = await fetch();
        Func<long, TierLookup?> resolve = resolver(all);
        var chosen = OptionIds(cmd, prefix).Select(resolve).Where(x => x is not null).ToList();
        if (chosen.Count == 0) { await cmd.FollowupAsync(emptyMessage); return; }

        var embeds = new List<Embed>();
        var files = new List<FileAttachment>();
        for (int i = 0; i < chosen.Count; i++)
        {
            TierLookup e = chosen[i]!;
            string thumb = AttachIcon(e.ImagePath, $"{prefix}{i}.png", files);
            var eb = new EmbedBuilder()
                .WithTitle(e.Name)
                .WithColor(TierColor(e.Tier))
                .AddField("Tier", e.Tier ?? "Non classé", true);
            if (e.ExtraLabel is not null) eb.AddField(e.ExtraLabel, e.ExtraValue ?? "—", true);
            if (thumb.Length > 0) eb.WithThumbnailUrl(thumb);
            embeds.Add(eb.Build());
        }
        await FollowupWithEmbedsAsync(cmd, embeds, files);
    }

    // ---- /compos sync | rebuild --------------------------------------------

    private async Task ComposAsync(SocketSlashCommand cmd)
    {
        SocketSlashCommandDataOption? sub = cmd.Data.Options.FirstOrDefault();
        string subName = sub?.Name ?? "";
        if (!await IsContributorAsync(cmd.User.Id))
        {
            await cmd.RespondAsync("Réservé aux Contributeurs et Admins.", ephemeral: true);
            return;
        }
        await cmd.DeferAsync(ephemeral: true);

        SocketGuild? guild = GuildOf(cmd);
        if (guild is null) { await cmd.FollowupAsync("Commande utilisable uniquement sur un serveur."); return; }

        BotVersion? version = await api.GetCurrentVersionAsync();
        if (version is null) { await cmd.FollowupAsync("Aucune version de jeu courante."); return; }
        long gv = version.GameVersionId;

        var comps = await api.GetCompsAsync(gv);
        ulong categoryId = await structure.EnsureCategoryAsync(guild, structure.ComposCategory);
        var maps = await api.GetChannelMapsAsync(gv);

        if (subName == "rebuild")
        {
            // Optional single-comp target.
            long? onlyCompId = sub?.Options?.FirstOrDefault(o => o.Name == "compo")?.Value is string v
                && long.TryParse(v, out long id) ? id : null;
            await ComposRebuildAsync(cmd, guild, gv, categoryId, comps, maps, onlyCompId);
        }
        else
        {
            await ComposSyncAsync(cmd, guild, gv, categoryId, comps, maps);
        }
    }

    private async Task ComposSyncAsync(SocketSlashCommand cmd, SocketGuild guild, long gv, ulong categoryId,
        IReadOnlyList<CompListItem> comps, IReadOnlyList<ChannelMap> maps)
    {
        int created = 0, filled = 0;
        foreach (CompListItem comp in comps)
        {
            ulong existing = ResolveExisting(guild, maps, "comp", comp.Id);
            if (existing != 0)
            {
                // Channel already there: only touch it if it's still empty (e.g. a previous run created
                // it but failed to post). A populated channel is left alone (incremental).
                var published = await api.GetPublishedMessagesAsync(existing);
                if (published.Count > 0) continue;
                await PostGuideAsync(existing, comp.Id);
                filled++;
                continue;
            }

            ulong channelId = await structure.EnsureChannelAsync(
                guild, gv, "comp", comp.Id, GuildStructure.Slugify(comp.Name), categoryId, maps);
            await PostGuideAsync(channelId, comp.Id);
            created++;
        }
        await cmd.FollowupAsync(
            $"Sync terminée : {created} salon(s) créé(s), {filled} salon(s) vide(s) rempli(s), "
            + $"{comps.Count - created - filled} déjà à jour.");
    }

    private async Task ComposRebuildAsync(SocketSlashCommand cmd, SocketGuild guild, long gv, ulong categoryId,
        IReadOnlyList<CompListItem> comps, IReadOnlyList<ChannelMap> maps, long? onlyCompId)
    {
        // Single-comp mode: rebuild just the requested channel.
        IReadOnlyList<CompListItem> targets = comps;
        if (onlyCompId is long only)
        {
            targets = comps.Where(c => c.Id == only).ToList();
            if (targets.Count == 0) { await cmd.FollowupAsync("Compo introuvable dans la version courante."); return; }
        }

        int rebuilt = 0;
        var expected = new HashSet<ulong>();
        foreach (CompListItem comp in targets)
        {
            ulong channelId = await structure.EnsureChannelAsync(
                guild, gv, "comp", comp.Id, GuildStructure.Slugify(comp.Name), categoryId, maps);
            expected.Add(channelId);

            // Delete every message the bot posted here (tracked + a scan by author, so guides that span
            // several messages or leftovers from a failed run are fully cleared), keeping the human
            // discussion. Per-id delete dodges the 14-day bulk-delete limit.
            await DeleteBotMessagesAsync(channelId);
            await PostGuideAsync(channelId, comp.Id);
            rebuilt++;
        }

        // Orphan pruning only makes sense for a full rebuild.
        int pruned = onlyCompId is null ? await PruneOrphanCompChannelsAsync(guild, categoryId, expected) : 0;
        string scope = onlyCompId is null ? "" : " (compo ciblée)";
        await cmd.FollowupAsync($"Rebuild terminé{scope} : {rebuilt} guide(s) rafraîchi(s)"
            + (pruned > 0 ? $", {pruned} salon(s) obsolète(s) supprimé(s)." : "."));
    }

    /// <summary>Delete all messages the bot authored in a channel: the tracked ids first, then a scan
    /// of recent messages by author (catches untracked leftovers). Human messages are preserved.</summary>
    private async Task DeleteBotMessagesAsync(ulong channelId)
    {
        ITextChannel? channel = await GetChannelAsync<ITextChannel>(channelId);
        if (channel is null) return;

        var published = await api.GetPublishedMessagesAsync(channelId);
        foreach (PublishedMessage pm in published)
            try { await channel.DeleteMessageAsync(pm.MessageId); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete tracked message {Id}", pm.MessageId); }

        try
        {
            ulong selfId = client.CurrentUser.Id;
            var recent = await channel.GetMessagesAsync(100).FlattenAsync();
            foreach (IMessage m in recent.Where(m => m.Author.Id == selfId))
                try { await channel.DeleteMessageAsync(m.Id); }
                catch (Exception ex) { logger.LogWarning(ex, "Could not delete bot message {Id}", m.Id); }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not scan channel {Id} for bot messages", channelId);
        }

        await api.ClearPublishedMessagesAsync(channelId);
    }

    /// <summary>Optional cleanup of comp channels whose comp no longer exists. Opt-in
    /// (<c>DISCORD_PRUNE_ORPHAN_COMPS=true</c>) because a deleted comp cascades its mapping away, so
    /// orphans can only be matched by category — we don't delete human channels by accident otherwise.</summary>
    private async Task<int> PruneOrphanCompChannelsAsync(SocketGuild guild, ulong categoryId, HashSet<ulong> expected)
    {
        if (!string.Equals(config["DISCORD_PRUNE_ORPHAN_COMPS"], "true", StringComparison.OrdinalIgnoreCase))
            return 0;

        int pruned = 0;
        foreach (SocketTextChannel channel in guild.TextChannels.Where(c => c.CategoryId == categoryId).ToList())
        {
            if (expected.Contains(channel.Id)) continue;
            try { await channel.DeleteAsync(); pruned++; }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete orphan channel {Id}", channel.Id); }
        }
        return pruned;
    }

    /// <summary>Post the full guide as several plain messages (no embed): header+board, augment image,
    /// item image, then the free-text zones. Every message is tracked so a rebuild can delete them.</summary>
    private async Task PostGuideAsync(ulong channelId, long compId)
    {
        CompDetail? comp = await api.GetCompAsync(compId);
        if (comp is null) return;
        // Resolve via REST too: a just-created channel isn't in the gateway cache yet (else the first
        // rebuild would create the channel but post nothing).
        IMessageChannel? channel = await GetChannelAsync<IMessageChannel>(channelId);
        if (channel is null) return;

        // Fetch the three images concurrently (independent HTTP calls), then send them in order.
        Task<byte[]?> boardTask = api.GetCompBoardImageAsync(compId);
        Task<byte[]?> augTask = api.GetCompAugmentsImageAsync(compId);
        Task<byte[]?> itemTask = api.GetCompItemsImageAsync(compId);
        await Task.WhenAll(boardTask, augTask, itemTask);

        // 1) Title + tier + playstyle + board image.
        var header = new StringBuilder($"# {comp.Name}\n**Tier {comp.Tier}**");
        if (comp.Tags.Count > 0) header.Append("  ·  ").Append(string.Join(" · ", comp.Tags));
        byte[]? board = await boardTask;
        if (board is not null)
            await SendFileTracked(channel, channelId, compId, board, "board.png", Trim(header.ToString(), 2000));
        else
            await SendTextTracked(channel, channelId, compId, header.ToString());

        // 2) Augment tierlist image.
        byte[]? augImg = await augTask;
        if (augImg is not null)
            await SendFileTracked(channel, channelId, compId, augImg, "augments.png", "**Tier list des augments**");

        // 3) Item tierlist image.
        byte[]? itemImg = await itemTask;
        if (itemImg is not null)
            await SendFileTracked(channel, channelId, compId, itemImg, "items.png", "**Tier list des objets**");

        // 4) Rationale.
        if (!string.IsNullOrWhiteSpace(comp.Rationale))
            await SendTextTracked(channel, channelId, compId, "**Pourquoi cette compo**\n" + comp.Rationale!.Trim());

        // 5) Carries & items.
        var carries = comp.Units.Where(u => u.IsCarry).ToList();
        if (carries.Count > 0)
        {
            var sb = new StringBuilder("**Carries & objets**\n");
            foreach (CompUnit u in carries)
            {
                string items = string.Join(", ", u.Items.OrderBy(i => i.Priority).Select(i => i.Name));
                sb.Append("- **").Append(u.Name).Append("** ").Append(new string('★', Math.Clamp(u.StarLevel, 1, 3)));
                if (items.Length > 0) sb.Append(" — ").Append(items);
                sb.Append('\n');
            }
            await SendTextTracked(channel, channelId, compId, sb.ToString());
        }

        // 6) Notes.
        if (!string.IsNullOrWhiteSpace(comp.Notes))
            await SendTextTracked(channel, channelId, compId, "**Notes**\n" + comp.Notes!.Trim());

        // 7) Conseils.
        if (!string.IsNullOrWhiteSpace(comp.Tips))
            await SendTextTracked(channel, channelId, compId, "**Conseils**\n" + comp.Tips!.Trim());
    }

    private async Task SendFileTracked(IMessageChannel ch, ulong channelId, long compId, byte[] image, string name, string text)
    {
        IUserMessage m = await ch.SendFileAsync(new MemoryStream(image), name, text: text);
        await Track(channelId, m.Id, compId);
    }

    /// <summary>Send text as one or more messages, each under Discord's 2000-char limit.</summary>
    private async Task SendTextTracked(IMessageChannel ch, ulong channelId, long compId, string text)
    {
        foreach (string chunk in SplitForDiscord(text, 2000))
        {
            IUserMessage m = await ch.SendMessageAsync(chunk);
            await Track(channelId, m.Id, compId);
        }
    }

    /// <summary>Split on line boundaries when possible, hard-cutting only over-long single lines.</summary>
    private static IEnumerable<string> SplitForDiscord(string text, int max)
    {
        var current = new StringBuilder();
        foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
        {
            string piece = line;
            while (piece.Length > max)
            {
                if (current.Length > 0) { yield return current.ToString(); current.Clear(); }
                yield return piece[..max];
                piece = piece[max..];
            }
            if (current.Length + piece.Length + 1 > max)
            {
                yield return current.ToString();
                current.Clear();
            }
            if (current.Length > 0) current.Append('\n');
            current.Append(piece);
        }
        if (current.Length > 0) yield return current.ToString();
    }

    private Task Track(ulong channelId, ulong messageId, long compId) =>
        api.AddPublishedMessageAsync(new PublishedMessageWrite(channelId, messageId, compId));

    /// <summary>Channel of the requested type from the gateway cache, falling back to REST — a
    /// just-created channel isn't in the cache yet.</summary>
    private async Task<T?> GetChannelAsync<T>(ulong channelId) where T : class, IChannel
    {
        if (client.GetChannel(channelId) is T cached) return cached;
        try { return await client.Rest.GetChannelAsync(channelId) as T; }
        catch { return null; }
    }

    // ---- /spotcheck ---------------------------------------------------------

    /// <summary>Show a spotcheck's visual context (ADR 0011 §7): the spot image + the 3 first-choice
    /// augment cards, then a separate reroll row (slots with no reroll = "inconnu"). NO justifications —
    /// the point is to launch the debate on Discord. Reads the API, never the DB.</summary>
    private async Task SpotcheckAsync(SocketSlashCommand cmd)
    {
        await cmd.DeferAsync();

        long id = cmd.Data.Options.FirstOrDefault(o => o.Name == "id")?.Value is long v ? v : 0;
        if (id <= 0) { await cmd.FollowupAsync("Identifiant de spotcheck invalide."); return; }

        BotSpotcheckDetail? spot = await api.GetSpotcheckAsync(id);
        if (spot is null) { await cmd.FollowupAsync("Spotcheck introuvable."); return; }

        // Row 1: spot image + the 3 first choices.
        var files1 = new List<FileAttachment>();
        var embeds1 = new List<Embed>();

        var headEb = new EmbedBuilder()
            .WithTitle(spot.Title is { Length: > 0 } t ? t : $"Spotcheck #{spot.Id}")
            .WithColor(SpotGold);
        if (spot.Prompt is { Length: > 0 } p) headEb.WithDescription(Trim(p, 4000));
        string shot = AttachIcon(spot.Images.FirstOrDefault(), "spot.png", files1);
        if (shot.Length > 0) headEb.WithImageUrl(shot);
        embeds1.Add(headEb.Build());

        for (int i = 0; i < spot.Slots.Count; i++)
            embeds1.Add(AugmentEmbed(spot.Slots[i].First, $"Slot {i + 1} — Premier choix", $"first{i}.png", files1));

        await cmd.FollowupWithFilesAsync(files1,
            text: $"**Spotcheck #{spot.Id} · Stage {spot.Stage} — Premier choix**", embeds: embeds1.ToArray());

        // Row 2: rerolls (only when at least one second choice exists). Empty slots = "inconnu".
        if (spot.Slots.Any(s => s.Second is not null))
        {
            var files2 = new List<FileAttachment>();
            var embeds2 = new List<Embed>();
            for (int i = 0; i < spot.Slots.Count; i++)
            {
                if (spot.Slots[i].Second is { } second)
                    embeds2.Add(AugmentEmbed(second, $"Slot {i + 1} — Reroll", $"second{i}.png", files2));
                else
                    embeds2.Add(new EmbedBuilder()
                        .WithAuthor($"Slot {i + 1} — Reroll")
                        .WithTitle("Inconnu")
                        .WithDescription("Reroll non renseigné.")
                        .WithColor(SpotMuted).Build());
            }
            await cmd.FollowupWithFilesAsync(files2, text: "**Reroll**", embeds: embeds2.ToArray());
        }
    }

    /// <summary>Build a TFT-style augment card embed: icon thumbnail + name + effect text, frame tinted
    /// by rarity. No win rate (charter §11).</summary>
    private Embed AugmentEmbed(BotSpotcheckAugment a, string author, string fileName, List<FileAttachment> files)
    {
        var eb = new EmbedBuilder()
            .WithAuthor(author)
            .WithTitle(a.Name)
            .WithColor(RarityColor(a.Rarity));
        if (a.EffectText is { Length: > 0 } effect) eb.WithDescription(Trim(effect, 4000));
        string thumb = AttachIcon(a.ImagePath, fileName, files);
        if (thumb.Length > 0) eb.WithThumbnailUrl(thumb);
        return eb.Build();
    }

    private static readonly Color SpotGold = new(0xe8, 0xb2, 0x4c);
    private static readonly Color SpotMuted = new(0x5a, 0x63, 0x75);

    private static Color RarityColor(int? rarity) => rarity switch
    {
        1 => new Color(0xb7, 0xc4, 0xcc), // silver
        2 => new Color(0xe8, 0xb2, 0x4c), // gold
        3 => new Color(0xc6, 0x61, 0xff), // prismatic
        _ => new Color(0x5a, 0x63, 0x75),
    };

    // ---- Helpers ------------------------------------------------------------

    private async Task<bool> IsContributorAsync(ulong discordId)
    {
        string? role = await api.GetRoleAsync(discordId);
        return role is "Admin" or "Contributeur";
    }

    private SocketGuild? GuildOf(SocketSlashCommand cmd) =>
        cmd.GuildId is ulong id ? client.GetGuild(id) : null;

    private static ulong ResolveExisting(SocketGuild guild, IReadOnlyList<ChannelMap> maps, string kind, long? compId)
    {
        ChannelMap? m = maps.FirstOrDefault(x => x.Kind == kind && x.CompId == compId);
        return m is not null && guild.GetChannel(m.ChannelId) is not null ? m.ChannelId : 0;
    }

    private string AttachIcon(string? imagePath, string fileName, List<FileAttachment> files)
    {
        if (string.IsNullOrEmpty(imagePath)) return "";
        try
        {
            string full = System.IO.Path.Combine(_imagesPath, imagePath);
            if (!File.Exists(full)) return "";
            files.Add(new FileAttachment(File.OpenRead(full), fileName));
            return $"attachment://{fileName}";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not attach icon {Path}", imagePath);
            return "";
        }
    }

    private static async Task FollowupWithEmbedsAsync(SocketSlashCommand cmd, List<Embed> embeds, List<FileAttachment> files)
    {
        if (files.Count > 0)
            await cmd.FollowupWithFilesAsync(files, embeds: embeds.ToArray());
        else
            await cmd.FollowupAsync(embeds: embeds.ToArray());
    }

    private Task<IReadOnlyList<BotAugment>> GetAugmentsAsync() => _augCache.GetAsync(() => api.GetAugmentsAsync());
    private Task<IReadOnlyList<BotItem>> GetItemsAsync() => _itemCache.GetAsync(() => api.GetItemsAsync());
    private Task<IReadOnlyList<CompListItem>> GetCompsAsync() => _compCache.GetAsync(() => api.GetCompsAsync());

    private static string? OptionString(SocketSlashCommand cmd, string name) =>
        cmd.Data.Options.FirstOrDefault(o => o.Name == name)?.Value as string;

    /// <summary>Parse the augment1/2/3 (or item1/2/3) option values (each an entity id string).</summary>
    private static IEnumerable<long> OptionIds(SocketSlashCommand cmd, string prefix)
    {
        for (int i = 1; i <= 3; i++)
            if (cmd.Data.Options.FirstOrDefault(o => o.Name == $"{prefix}{i}")?.Value is string v
                && long.TryParse(v, out long id))
                yield return id;
    }

    private static async Task SafeFollowupAsync(SocketSlashCommand cmd, string text)
    {
        try
        {
            if (cmd.HasResponded) await cmd.FollowupAsync(text, ephemeral: true);
            else await cmd.RespondAsync(text, ephemeral: true);
        }
        catch { /* interaction expired */ }
    }

    private static string RarityLabel(int? rarity) => rarity switch
    {
        1 => "Argent",
        2 => "Or",
        3 => "Prismatique",
        _ => "—",
    };

    private static Color TierColor(string? tier) => tier switch
    {
        "S" => new Color(0xf0, 0xc0, 0x40),
        "A" => new Color(0x4c, 0xaf, 0x50),
        "B" => new Color(0x4a, 0x90, 0xd9),
        "C" => new Color(0x9a, 0xa4, 0xb2),
        "X" => new Color(0xc0, 0x39, 0x2b),
        _ => new Color(0x5a, 0x63, 0x75),
    };

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}
