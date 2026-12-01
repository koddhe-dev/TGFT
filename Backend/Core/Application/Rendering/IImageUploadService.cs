namespace Application.Rendering;

/// <summary>
/// Persists user-uploaded images (spotcheck spots, ADR 0011) onto the images volume and returns the
/// path relative to it — the DB only ever stores that path, never a blob (charter). A generated,
/// collision-free file name is used; the original name is only a hint for the extension.
/// </summary>
public interface IImageUploadService
{
    /// <summary>Save <paramref name="content"/> under <paramref name="subFolder"/>, returning the
    /// stored path relative to the images root (e.g. "spotchecks/ab12….png").</summary>
    Task<string> SaveAsync(string subFolder, string originalFileName, Stream content, CancellationToken ct = default);
}
