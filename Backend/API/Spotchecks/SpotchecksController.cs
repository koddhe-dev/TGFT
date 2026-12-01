using Api.Auth;
using Application.Rendering;
using Application.Spotchecks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Spotchecks;

/// <summary>
/// Spotcheck — the augment-choice mini-game (ADR 0011). A member posts an armory situation; others
/// play it (pick + justify) then compare justifications and debate. There is no right answer: no
/// is_correct anywhere, and no win rates (charter §11). Justifications are exposed only after playing.
/// </summary>
[ApiController]
[Route("api/spotchecks")]
[Authorize(Policy = AuthPolicies.Member)]
public sealed class SpotchecksController(ISpotcheckRepository repo, IImageUploadService uploads) : ControllerBase
{
    // 8 MB is plenty for a board screenshot; guards against oversized uploads filling the volume.
    private const long MaxImageBytes = 8 * 1024 * 1024;

    [HttpGet]
    public Task<IReadOnlyList<SpotcheckListItemDto>> List([FromQuery] long gameVersionId, CancellationToken ct) =>
        repo.ListAsync(gameVersionId, User.UserId(), ct);

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        SpotcheckDetailDto? spot = await repo.GetAsync(id, User.UserId(), ct);
        return spot is null ? NotFound() : Ok(spot);
    }

    /// <summary>Upload one spot image, returning its stored path. Called before Create (which takes
    /// the returned paths). Contributor-only, like creating the spotcheck itself.</summary>
    [HttpPost("images")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    [RequestSizeLimit(MaxImageBytes)]
    public async Task<IActionResult> UploadImage(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest("Fichier image manquant.");
        if (file.Length > MaxImageBytes) return BadRequest("Image trop volumineuse (max 8 Mo).");
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Le fichier doit être une image.");

        await using Stream stream = file.OpenReadStream();
        string path = await uploads.SaveAsync("spotchecks", file.FileName, stream, ct);
        return Ok(new { path });
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Create([FromBody] SpotcheckWriteDto dto, CancellationToken ct)
    {
        if (SpotcheckValidation.ValidateCreate(dto) is { } error) return BadRequest(error);
        long id = await repo.CreateAsync(dto, User.UserId(), ct);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    /// <summary>Delete a spot. Only its author may delete it (Admins may delete any).</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Policy = AuthPolicies.Contributor)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        (bool exists, long? ownerId) = await repo.GetOwnerAsync(id, ct);
        if (!exists) return NotFound();

        bool isAdmin = string.Equals(User.FindFirst("role")?.Value, "Admin", StringComparison.Ordinal);
        if (!isAdmin && ownerId != User.UserId())
            return StatusCode(StatusCodes.Status403Forbidden, "Seul l'auteur (ou un Admin) peut supprimer ce spot.");

        return await repo.DeleteAsync(id, ct) ? NoContent() : NotFound();
    }

    /// <summary>Play the spot: record the caller's pick + reasoning. The chosen augment must be one of
    /// the offered options (first choice or a filled reroll). Counts as one exercise done.</summary>
    [HttpPost("{id:long}/attempts")]
    public async Task<IActionResult> Submit(long id, [FromBody] SpotcheckAttemptWriteDto dto, CancellationToken ct)
    {
        if (User.UserId() is not long userId) return Unauthorized();
        if (string.IsNullOrWhiteSpace(dto.Justification)) return BadRequest("Une justification est requise.");

        var options = await repo.GetOptionAugmentIdsAsync(id, ct);
        if (options.Count == 0) return NotFound();
        if (!options.Contains(dto.ChosenAugmentId))
            return BadRequest("L'augment choisi doit faire partie des options proposées.");

        return await repo.SubmitAttemptAsync(id, userId, dto, ct) ? NoContent() : NotFound();
    }

    /// <summary>Justifications for the debate: author first, then every player. Available ONLY once the
    /// caller has played this spotcheck (403 otherwise) — so playing isn't spoiled.</summary>
    [HttpGet("{id:long}/justifications")]
    public async Task<IActionResult> Justifications(long id, CancellationToken ct)
    {
        if (User.UserId() is not long userId) return Unauthorized();
        if (!await repo.HasPlayedAsync(id, userId, ct))
            return StatusCode(StatusCodes.Status403Forbidden, "Jouez d'abord ce spotcheck pour voir les justifications.");

        SpotcheckJustificationsDto? justifications = await repo.GetJustificationsAsync(id, ct);
        return justifications is null ? NotFound() : Ok(justifications);
    }
}
