using Application.Comps;
using Application.Discord;
using Application.Spotchecks;
using Microsoft.AspNetCore.Mvc;

namespace Api.Discord;

/// <summary>
/// Bot-facing gateway (ADR 0010): everything the Discord bot needs — reference data for
/// autocomplete/commands, the channel/message mapping, and role resolution — without ever touching
/// the DB. Guarded by the shared bot secret (<see cref="BotSecretAttribute"/>).
/// </summary>
[ApiController]
[Route("api/bot")]
[BotSecret]
public sealed class BotGatewayController(
    IBotDataRepository botData,
    IDiscordMappingRepository mapping,
    ICompRepository comps,
    ISpotcheckRepository spotchecks) : ControllerBase
{
    private static readonly HashSet<string> Kinds =
        new(StringComparer.Ordinal) { "comp", "tierlist_compos", "tierlist_augments", "tierlist_items" };

    // ----- Reference data ----------------------------------------------------

    [HttpGet("current-version")]
    public async Task<IActionResult> CurrentVersion(CancellationToken ct)
    {
        BotVersionDto? v = await botData.GetCurrentVersionAsync(ct);
        return v is null ? NotFound() : Ok(v);
    }

    [HttpGet("augments")]
    public async Task<IActionResult> Augments([FromQuery] long gameVersionId, CancellationToken ct)
    {
        long gv = await botData.ResolveVersionAsync(gameVersionId, ct);
        return gv == 0 ? NotFound() : Ok(await botData.ListAugmentsAsync(gv, ct));
    }

    [HttpGet("items")]
    public async Task<IActionResult> Items([FromQuery] long gameVersionId, CancellationToken ct)
    {
        long gv = await botData.ResolveVersionAsync(gameVersionId, ct);
        return gv == 0 ? NotFound() : Ok(await botData.ListItemsAsync(gv, ct));
    }

    [HttpGet("comps")]
    public async Task<IActionResult> Comps([FromQuery] long gameVersionId, CancellationToken ct)
    {
        long gv = await botData.ResolveVersionAsync(gameVersionId, ct);
        return gv == 0 ? NotFound() : Ok(await comps.ListAsync(gv, ct));
    }

    [HttpGet("comps/{id:long}")]
    public async Task<IActionResult> Comp(long id, CancellationToken ct)
    {
        CompDetailDto? comp = await comps.GetAsync(id, ct);
        return comp is null ? NotFound() : Ok(comp);
    }

    /// <summary>Spotcheck detail for the bot's /spotcheck command (ADR 0011): spot images + the 3
    /// augment slots (first choice + reroll). No justifications — the bot only sets up the debate.</summary>
    [HttpGet("spotchecks/{id:long}")]
    public async Task<IActionResult> Spotcheck(long id, CancellationToken ct)
    {
        SpotcheckDetailDto? spot = await spotchecks.GetAsync(id, userId: null, ct);
        return spot is null ? NotFound() : Ok(spot);
    }

    /// <summary>Applicative role of a Discord id, for authorizing destructive commands.</summary>
    [HttpGet("role")]
    public async Task<IActionResult> Role([FromQuery] ulong discordId, CancellationToken ct)
    {
        var role = await botData.GetRoleByDiscordIdAsync(discordId, ct);
        return Ok(new BotRoleResponse(role?.ToString()));
    }

    // ----- Channel mapping ---------------------------------------------------

    [HttpGet("channel-map")]
    public async Task<IActionResult> ChannelMaps([FromQuery] long gameVersionId, CancellationToken ct)
    {
        long gv = await botData.ResolveVersionAsync(gameVersionId, ct);
        return gv == 0 ? NotFound() : Ok(await mapping.ListChannelMapsAsync(gv, ct));
    }

    [HttpPut("channel-map")]
    public async Task<IActionResult> UpsertChannelMap([FromBody] ChannelMapWriteDto dto, CancellationToken ct)
    {
        if (!Kinds.Contains(dto.Kind)) return BadRequest("kind invalide.");
        if ((dto.Kind == "comp") != (dto.CompId is not null))
            return BadRequest("comp_id est requis pour kind='comp' et interdit sinon.");
        return Ok(await mapping.UpsertChannelMapAsync(dto, ct));
    }

    [HttpDelete("channel-map/{id:long}")]
    public async Task<IActionResult> DeleteChannelMap(long id, CancellationToken ct) =>
        await mapping.DeleteChannelMapAsync(id, ct) ? NoContent() : NotFound();

    // ----- Published messages ------------------------------------------------

    [HttpGet("published-messages")]
    public async Task<IActionResult> PublishedMessages([FromQuery] ulong channelId, CancellationToken ct) =>
        Ok(await mapping.ListPublishedMessagesAsync(channelId, ct));

    [HttpPost("published-messages")]
    public async Task<IActionResult> AddPublishedMessage([FromBody] PublishedMessageWriteDto dto, CancellationToken ct) =>
        Ok(await mapping.AddPublishedMessageAsync(dto, ct));

    [HttpDelete("published-messages")]
    public async Task<IActionResult> ClearPublishedMessages([FromQuery] ulong channelId, CancellationToken ct)
    {
        await mapping.DeletePublishedMessagesByChannelAsync(channelId, ct);
        return NoContent();
    }
}

/// <summary>Role of a Discord user (null when they never signed in on the site).</summary>
public sealed record BotRoleResponse(string? Role);
