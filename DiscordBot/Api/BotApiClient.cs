using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Bot.Api;

/// <summary>
/// Typed client over the API's bot gateway (ADR 0010). The bot never touches the DB — reference data,
/// the channel/message mapping and role resolution all go through here. The <c>X-Bot-Secret</c> header
/// is attached at registration (see Program.cs).
/// </summary>
public sealed class BotApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ----- Reference data ----------------------------------------------------

    public Task<BotVersion?> GetCurrentVersionAsync(CancellationToken ct = default) =>
        http.GetFromJsonAsync<BotVersion>("/api/bot/current-version", Json, ct);

    public async Task<IReadOnlyList<BotAugment>> GetAugmentsAsync(long? gameVersionId = null, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<BotAugment>>($"/api/bot/augments?gameVersionId={gameVersionId ?? 0}", Json, ct) ?? [];

    public async Task<IReadOnlyList<BotItem>> GetItemsAsync(long? gameVersionId = null, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<BotItem>>($"/api/bot/items?gameVersionId={gameVersionId ?? 0}", Json, ct) ?? [];

    public async Task<IReadOnlyList<CompListItem>> GetCompsAsync(long? gameVersionId = null, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<CompListItem>>($"/api/bot/comps?gameVersionId={gameVersionId ?? 0}", Json, ct) ?? [];

    public Task<CompDetail?> GetCompAsync(long id, CancellationToken ct = default) =>
        http.GetFromJsonAsync<CompDetail>($"/api/bot/comps/{id}", Json, ct);

    /// <summary>Spotcheck detail for the /spotcheck command (ADR 0011). Null when it doesn't exist.</summary>
    public Task<BotSpotcheckDetail?> GetSpotcheckAsync(long id, CancellationToken ct = default) =>
        http.GetFromJsonAsync<BotSpotcheckDetail>($"/api/bot/spotchecks/{id}", Json, ct);

    /// <summary>Applicative role of a Discord id, or null when the user never signed in.</summary>
    public async Task<string?> GetRoleAsync(ulong discordId, CancellationToken ct = default)
    {
        BotRole? r = await http.GetFromJsonAsync<BotRole>($"/api/bot/role?discordId={discordId}", Json, ct);
        return r?.Role;
    }

    // ----- Channel mapping ---------------------------------------------------

    public async Task<IReadOnlyList<ChannelMap>> GetChannelMapsAsync(long? gameVersionId = null, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ChannelMap>>($"/api/bot/channel-map?gameVersionId={gameVersionId ?? 0}", Json, ct) ?? [];

    public async Task<ChannelMap?> UpsertChannelMapAsync(ChannelMapWrite dto, CancellationToken ct = default)
    {
        using HttpResponseMessage res = await http.PutAsJsonAsync("/api/bot/channel-map", dto, Json, ct);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<ChannelMap>(Json, ct);
    }

    public async Task DeleteChannelMapAsync(long id, CancellationToken ct = default) =>
        (await http.DeleteAsync($"/api/bot/channel-map/{id}", ct)).EnsureSuccessStatusCode();

    // ----- Published messages ------------------------------------------------

    public async Task<IReadOnlyList<PublishedMessage>> GetPublishedMessagesAsync(ulong channelId, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<PublishedMessage>>($"/api/bot/published-messages?channelId={channelId}", Json, ct) ?? [];

    public async Task AddPublishedMessageAsync(PublishedMessageWrite dto, CancellationToken ct = default) =>
        (await http.PostAsJsonAsync("/api/bot/published-messages", dto, Json, ct)).EnsureSuccessStatusCode();

    public async Task ClearPublishedMessagesAsync(ulong channelId, CancellationToken ct = default) =>
        (await http.DeleteAsync($"/api/bot/published-messages?channelId={channelId}", ct)).EnsureSuccessStatusCode();

    // ----- Images (anonymous endpoints, but same base) -----------------------

    public async Task<byte[]?> GetTierlistImageAsync(string type, long? gameVersionId, string? rarity, CancellationToken ct = default)
    {
        string url = $"/api/images/tierlist?type={Uri.EscapeDataString(type)}&gameVersionId={gameVersionId ?? 0}";
        if (!string.IsNullOrEmpty(rarity)) url += $"&rarity={Uri.EscapeDataString(rarity)}";
        return await GetImageAsync(url, ct);
    }

    public Task<byte[]?> GetCompBoardImageAsync(long compId, CancellationToken ct = default) =>
        GetImageAsync($"/api/images/comp/{compId}/board", ct);

    public Task<byte[]?> GetCompAugmentsImageAsync(long compId, CancellationToken ct = default) =>
        GetImageAsync($"/api/images/comp/{compId}/augments", ct);

    public Task<byte[]?> GetCompItemsImageAsync(long compId, CancellationToken ct = default) =>
        GetImageAsync($"/api/images/comp/{compId}/items", ct);

    private async Task<byte[]?> GetImageAsync(string url, CancellationToken ct)
    {
        using HttpResponseMessage res = await http.GetAsync(url, ct);
        if (res.StatusCode == HttpStatusCode.NotFound || res.StatusCode == HttpStatusCode.NoContent) return null;
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsByteArrayAsync(ct);
    }
}
