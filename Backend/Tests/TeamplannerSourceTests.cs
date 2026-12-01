using System.Text.Json;
using Application.GameData;
using Infrastructure.GameData;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

/// <summary>
/// The teamplanner normaliser is source-agnostic: the SAME code path must handle the PBE feed (obfuscated
/// DA_ codenames) and the live feed (released TFT18_ ids), the only difference being config (ADR 0012).
/// These tests run <see cref="CDragonTeamplannerSource.Normalize"/> against a saved sample of each shape.
/// </summary>
public sealed class TeamplannerSourceTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static Dictionary<string, List<CDragonTeamplannerSource.TeamplannerUnit>> Load(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "testdata", file);
        return JsonSerializer.Deserialize<Dictionary<string, List<CDragonTeamplannerSource.TeamplannerUnit>>>(
            File.ReadAllText(path), Json)!;
    }

    [Fact]
    public void Pbe_sample_normalises_to_set18_with_codename_ids()
    {
        var root = Load("teamplanner-pbe-sample.json");
        var opt = new GameDataSourceOptions
        { Patchline = "pbe", SetKey = "TFTSet18", SetPrefix = "TFT18_", Status = "pbe_preview" };

        GameDataSourceResult r = CDragonTeamplannerSource.Normalize(root, opt, NullLogger.Instance);

        Assert.Equal(18, r.SetNumber);
        Assert.True(r.Provisional);
        Assert.Equal("pbe_preview", r.Status);
        // Only Set 18 units — the Set 17 decoy is filtered out by the set key.
        Assert.Equal(2, r.Units.Count);
        Assert.Contains(r.Units, u => u.CanonicalId == "DA_18_Xayah");
        Assert.DoesNotContain(r.Units, u => u.CanonicalId.StartsWith("TFT17"));
        // Distinct traits across the two units (Lunar is shared -> counted once).
        Assert.Equal(3, r.Traits.Count);
        Assert.Contains(r.Traits, t => t is { Name: "Lunar", CanonicalId: "DA_18_Lunar" });
        // Icon URL resolved against the pbe patchline, lowercased.
        SourceUnit xayah = r.Units.Single(u => u.CanonicalId == "DA_18_Xayah");
        Assert.Equal(
            "https://raw.communitydragon.org/pbe/plugins/rcp-be-lol-game-data/global/default/assets/characters/tft18_xayah/tft18_xayah_square.tft_set18.jpg",
            xayah.SquareIconUrl);
        Assert.NotNull(xayah.SplashUrl);
    }

    [Fact]
    public void Live_shaped_sample_normalises_with_the_same_code_and_released_ids()
    {
        var root = Load("teamplanner-live-sample.json");
        // The ONLY difference vs. PBE is config: patchline + status.
        var opt = new GameDataSourceOptions
        { Patchline = "latest", SetKey = "TFTSet18", SetPrefix = "TFT18_", Status = "live" };

        GameDataSourceResult r = CDragonTeamplannerSource.Normalize(root, opt, NullLogger.Instance);

        Assert.Equal(18, r.SetNumber);
        Assert.False(r.Provisional);
        Assert.Equal("live", r.Status);
        Assert.Equal(2, r.Units.Count);
        Assert.Contains(r.Units, u => u.CanonicalId == "TFT18_Xayah");
        SourceUnit xayah = r.Units.Single(u => u.CanonicalId == "TFT18_Xayah");
        // Same resolver, different patchline segment.
        Assert.StartsWith("https://raw.communitydragon.org/latest/", xayah.SquareIconUrl);
        Assert.EndsWith("/assets/characters/tft18_xayah/tft18_xayah_square.tft_set18.jpg", xayah.SquareIconUrl);
    }

    [Fact]
    public void Missing_set_key_fails_loudly()
    {
        var root = Load("teamplanner-pbe-sample.json");
        var opt = new GameDataSourceOptions { Patchline = "pbe", SetKey = "TFTSet99", Status = "pbe_preview" };

        var ex = Assert.Throws<InvalidOperationException>(
            () => CDragonTeamplannerSource.Normalize(root, opt, NullLogger.Instance));
        Assert.Contains("TFTSet99", ex.Message);
        Assert.Contains("Available keys", ex.Message);
    }
}
