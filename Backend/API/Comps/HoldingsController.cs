using Api.Auth;
using Application.Comps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Comps;

/// <summary>Early-game champion holdings tierlist (ADR 0007). Replaced as a whole on save.</summary>
[ApiController]
[Route("api/holdings")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class HoldingsController(IHoldingRepository repo) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<HoldingDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, ct);

    [HttpPut]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Replace([FromBody] HoldingsWriteDto dto, CancellationToken ct)
    {
        if (dto.Holdings.Any(h => !CompsValidation.IsTier(h.Tier))) return BadRequest(CompsValidation.TierError);
        await repo.ReplaceAsync(dto, ct);
        return NoContent();
    }
}
