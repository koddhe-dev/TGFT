using Api.Auth;
using Application.Comps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Comps;

/// <summary>Comp guides — the single source of truth surfaced by the tierlist & other views (ADR 0007).</summary>
[ApiController]
[Route("api/comps")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class CompsController(ICompRepository repo) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CompListItemDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, ct);

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        CompDetailDto? comp = await repo.GetAsync(id, ct);
        return comp is null ? NotFound() : Ok(comp);
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Create([FromBody] CompWriteDto dto, CancellationToken ct)
    {
        if (Validate(dto) is { } error) return BadRequest(error);
        long id = await repo.CreateAsync(dto, User.UserId(), ct);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Update(long id, [FromBody] CompWriteDto dto, CancellationToken ct)
    {
        if (Validate(dto) is { } error) return BadRequest(error);
        return await repo.UpdateAsync(id, dto, ct) ? NoContent() : NotFound();
    }

    /// <summary>Guards the comp tier plus every in-guide tierlist tier (items/augments). Null = OK.</summary>
    private static string? Validate(CompWriteDto dto)
    {
        if (!CompsValidation.IsTier(dto.Tier)) return CompsValidation.TierError;
        if (dto.ItemTiers.Any(i => !CompsValidation.IsTier(i.Tier))) return CompsValidation.TierError;
        if (dto.Augments.Any(a => !CompsValidation.IsTier(a.Tier))) return CompsValidation.TierError;
        return null;
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        await repo.DeleteAsync(id, ct) ? NoContent() : NotFound();

    /// <summary>Batch tier/sort_order update for tierlist drag-and-drop.</summary>
    [HttpPatch("reorder")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Reorder([FromBody] IReadOnlyList<CompOrderDto> items, CancellationToken ct)
    {
        if (items.Any(i => !CompsValidation.IsTier(i.Tier))) return BadRequest(CompsValidation.TierError);
        await repo.ReorderAsync(items, ct);
        return NoContent();
    }
}
