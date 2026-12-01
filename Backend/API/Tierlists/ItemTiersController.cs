using Api.Auth;
using Api.Comps;
using Application.Tierlists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Tierlists;

/// <summary>Item tierlists for the top-level Tier List tab (ADR 0009). One tierlist per category
/// (craftable / emblem / artifact); a save replaces only that category's slice of item_tier.</summary>
[ApiController]
[Route("api/item-tiers")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class ItemTiersController(IItemTierRepository repo) : ControllerBase
{
    // The three item sub-tabs. Support/components/radiants/mods never get a tierlist here (ADR 0009).
    private static readonly HashSet<string> Categories = new(StringComparer.Ordinal) { "craftable", "emblem", "artifact" };

    [HttpGet]
    public Task<IReadOnlyList<ItemTierDto>> List([FromQuery] long gameVersionId, [FromQuery] string? category, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, category, ct);

    [HttpPut]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Replace([FromBody] ItemTiersWriteDto dto, CancellationToken ct)
    {
        if (!Categories.Contains(dto.Category)) return BadRequest("Catégorie invalide (craftable/emblem/artifact).");
        if (dto.Items.Any(i => !CompsValidation.IsTier(i.Tier))) return BadRequest(CompsValidation.TierError);
        await repo.ReplaceAsync(dto, ct);
        return NoContent();
    }
}
