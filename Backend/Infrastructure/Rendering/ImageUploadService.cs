using Application.Rendering;
using Infrastructure.GameData;
using Microsoft.Extensions.Options;

namespace Infrastructure.Rendering;

/// <summary>
/// Saves uploaded images onto the same images volume as the CommunityDragon icons (ADR 0011). Files
/// get a random name (the DB stores only the relative path, never a blob — charter). Shares the
/// <see cref="CommunityDragonOptions.ImagesPath"/> root so uploads are served by the existing
/// /images static handler.
/// </summary>
public sealed class ImageUploadService(IOptions<CommunityDragonOptions> options) : IImageUploadService
{
    private readonly string _root = options.Value.ImagesPath;

    // Only bitmap formats we expect from a screenshot; anything else falls back to .png.
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

    public async Task<string> SaveAsync(string subFolder, string originalFileName, Stream content, CancellationToken ct = default)
    {
        string ext = Path.GetExtension(originalFileName);
        if (!AllowedExtensions.Contains(ext)) ext = ".png";

        string fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        string relativePath = $"{subFolder}/{fileName}";
        string absoluteDir = Path.Combine(_root, subFolder);
        Directory.CreateDirectory(absoluteDir);

        string absolutePath = Path.Combine(absoluteDir, fileName);
        await using (FileStream output = File.Create(absolutePath))
        {
            await content.CopyToAsync(output, ct);
        }
        return relativePath;
    }
}
