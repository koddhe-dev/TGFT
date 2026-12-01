using Api.Auth;
using Application.Comps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Comps;

/// <summary>Conditions view: "this item makes this comp &lt;contextual tier&gt;" (ADR 0007).</summary>
[ApiController]
[Route("api/conditions")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class ConditionsController(IConditionRepository repo) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ConditionGroupDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, ct);

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Create([FromBody] ConditionWriteDto dto, CancellationToken ct)
    {
        if (!CompsValidation.IsTier(dto.ContextualTier)) return BadRequest("Tier contextuel invalide (S/A/B/C/X).");
        long id = await repo.CreateAsync(dto, User.UserId(), ct);
        return Created($"/api/conditions/{id}", new { id });
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Update(long id, [FromBody] ConditionWriteDto dto, CancellationToken ct)
    {
        if (!CompsValidation.IsTier(dto.ContextualTier)) return BadRequest("Tier contextuel invalide (S/A/B/C/X).");
        return await repo.UpdateAsync(id, dto, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        await repo.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
