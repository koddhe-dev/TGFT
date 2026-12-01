using Api.Auth;
using Application.Comps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Comps;

/// <summary>Early game view: opening boards, their target comps, and the boards' own tierlist (ADR 0007).</summary>
[ApiController]
[Route("api/early-boards")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class EarlyBoardsController(IEarlyBoardRepository repo) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<EarlyBoardDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, ct);

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        EarlyBoardDto? board = await repo.GetAsync(id, ct);
        return board is null ? NotFound() : Ok(board);
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Create([FromBody] EarlyBoardWriteDto dto, CancellationToken ct)
    {
        if (!CompsValidation.IsTier(dto.Tier)) return BadRequest(CompsValidation.TierError);
        long id = await repo.CreateAsync(dto, User.UserId(), ct);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Update(long id, [FromBody] EarlyBoardWriteDto dto, CancellationToken ct)
    {
        if (!CompsValidation.IsTier(dto.Tier)) return BadRequest(CompsValidation.TierError);
        return await repo.UpdateAsync(id, dto, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct) =>
        await repo.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
