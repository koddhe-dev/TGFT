using Application.Comps;
using Application.Discord;
using Application.Rendering;
using Application.Tierlists;
using Microsoft.AspNetCore.Mvc;

namespace Api.Images;

/// <summary>
/// PNG snapshots of tierlists and comp boards (ADR 0010), composed server-side from local
/// CommunityDragon icons. Anonymous like /api/board/resolve — the image is posted publicly in
/// Discord anyway, and the endpoint is reusable by the web later. No win rates (charter §11).
/// </summary>
[ApiController]
[Route("api/images")]
public sealed class ImagesController(
    IImageRenderService renderer,
    IAugmentTierRepository augmentTiers,
    IItemTierRepository itemTiers,
    ICompRepository comps,
    IBotDataRepository botData) : ControllerBase
{
    /// <summary>type ∈ compos | augments | items-craftable | items-emblem | items-forged.
    /// rarity (augments only) filters augment.tier: comma list of 1/2/3.</summary>
    [HttpGet("tierlist")]
    public async Task<IActionResult> Tierlist(
        [FromQuery] string type, [FromQuery] long gameVersionId, [FromQuery] string? rarity, CancellationToken ct)
    {
        long gv = await botData.ResolveVersionAsync(gameVersionId, ct);
        if (gv == 0) return NotFound("Aucune version de jeu courante.");

        byte[] png;
        switch (type)
        {
            case "compos":
                png = renderer.RenderCompTierlist(await comps.ListAsync(gv, ct), "Tier List — Compositions");
                break;
            case "augments":
                var augs = await augmentTiers.ListAsync(gv, ct);
                HashSet<int> rarities = ParseRarities(rarity);
                if (rarities.Count > 0)
                    augs = augs.Where(a => a.Rarity is int r && rarities.Contains(r)).ToList();
                png = renderer.RenderAugmentTierlist(augs, "Tier List — Augments");
                break;
            case "items-craftable":
                png = renderer.RenderItemTierlist(await itemTiers.ListAsync(gv, "craftable", ct), "Tier List — Objets composables");
                break;
            case "items-emblem":
                png = renderer.RenderItemTierlist(await itemTiers.ListAsync(gv, "emblem", ct), "Tier List — Emblèmes");
                break;
            case "items-forged":
                png = renderer.RenderItemTierlist(await itemTiers.ListAsync(gv, "artifact", ct), "Tier List — Objets forgés");
                break;
            default:
                return BadRequest("type invalide (compos | augments | items-craftable | items-emblem | items-forged).");
        }
        return File(png, "image/png");
    }

    [HttpGet("comp/{id:long}/board")]
    public async Task<IActionResult> CompBoard(long id, CancellationToken ct)
    {
        CompDetailDto? comp = await comps.GetAsync(id, ct);
        return comp is null ? NotFound() : File(renderer.RenderCompBoard(comp), "image/png");
    }

    [HttpGet("comp/{id:long}/augments")]
    public async Task<IActionResult> CompAugments(long id, CancellationToken ct)
    {
        CompDetailDto? comp = await comps.GetAsync(id, ct);
        if (comp is null) return NotFound();
        if (comp.Augments.Count == 0) return NoContent();
        return File(renderer.RenderCompAugmentTierlist(comp), "image/png");
    }

    [HttpGet("comp/{id:long}/items")]
    public async Task<IActionResult> CompItems(long id, CancellationToken ct)
    {
        CompDetailDto? comp = await comps.GetAsync(id, ct);
        if (comp is null) return NotFound();
        if (comp.ItemTiers.Count == 0) return NoContent();
        return File(renderer.RenderCompItemTierlist(comp), "image/png");
    }

    private static HashSet<int> ParseRarities(string? rarity)
    {
        var set = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(rarity)) return set;
        foreach (string part in rarity.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (int.TryParse(part, out int r)) set.Add(r);
        return set;
    }
}
