using Microsoft.Extensions.Options;

namespace Infrastructure.GameData;

/// <summary>
/// Downloads a fully-resolved icon URL onto the images volume, keyed by canonical id, and returns
/// the stored path relative to the images root (what goes in <c>image_path</c>). Idempotent: an
/// already-downloaded file is reused, so re-running a sync does no network work for existing icons.
/// </summary>
public sealed class IconDownloader(HttpClient http, IOptions<CommunityDragonOptions> options)
{
    private readonly string _imagesPath = options.Value.ImagesPath;

    public async Task<string?> DownloadAsync(string? url, string subFolder, string canonicalId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        string ext = Path.GetExtension(new Uri(url).AbsolutePath);
        if (string.IsNullOrEmpty(ext)) ext = ".png";

        string fileName = Sanitize(canonicalId) + ext;
        string relativePath = $"{subFolder}/{fileName}";
        string absoluteDir = Path.Combine(_imagesPath, subFolder);
        string absolutePath = Path.Combine(absoluteDir, fileName);

        if (File.Exists(absolutePath))
            return relativePath;

        using HttpResponseMessage resp = await http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode)
            return null; // missing asset: keep the row, leave image_path null

        Directory.CreateDirectory(absoluteDir);
        await using (Stream input = await resp.Content.ReadAsStreamAsync(ct))
        await using (FileStream output = File.Create(absolutePath))
        {
            await input.CopyToAsync(output, ct);
        }

        return relativePath;
    }

    private static string Sanitize(string id) =>
        string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_'));
}
