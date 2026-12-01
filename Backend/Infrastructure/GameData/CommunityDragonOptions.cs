namespace Infrastructure.GameData;

/// <summary>
/// Storage location for downloaded game icons (bound from config section "CommunityDragon").
/// image_path is stored relative to <see cref="ImagesPath"/>; the API serves it under /images and
/// the Discord bot reads the same volume read-only. The data SOURCE (patchline/set) lives in
/// <see cref="GameDataSourceOptions"/> — see ADR 0012.
/// </summary>
public sealed class CommunityDragonOptions
{
    /// <summary>Local directory where downloaded icons are stored (image_path is relative to it).</summary>
    public string ImagesPath { get; set; } = "images";
}
