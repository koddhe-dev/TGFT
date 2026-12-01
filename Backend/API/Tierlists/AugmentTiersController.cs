using Api.Auth;
using Api.Comps;
using Application.Tierlists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Tierlists;

/// <summary>Augment tierlist for the top-level Tier List tab (ADR 0009). Replaced as a whole on save.</summary>
[ApiController]
[Route("api/augment-tiers")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class AugmentTiersController(IAugmentTierRepository repo) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AugmentTierDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, ct);

    [HttpPut]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Replace([FromBody] AugmentTiersWriteDto dto, CancellationToken ct)
    {
        if (dto.Augments.Any(a => !CompsValidation.IsTier(a.Tier))) return BadRequest(CompsValidation.TierError);
        await repo.ReplaceAsync(dto, ct);
        return NoContent();
    }
}
