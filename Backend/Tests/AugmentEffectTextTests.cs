using Infrastructure.GameData;
using Xunit;

namespace Tests;

/// <summary>Augment effect text comes from the CommunityDragon item desc with @Token@ variables
/// resolved from the item effects (ADR 0011 §3). This covers the resolver used by the sync.</summary>
public sealed class AugmentEffectTextTests
{
    [Fact]
    public void Resolves_numeric_tokens()
    {
        string? text = DescriptionCleaner.Clean(
            "Gain @Value@ gold and @Bonus@ XP.",
            new Dictionary<string, double> { ["Value"] = 5, ["Bonus"] = 2 });
        Assert.Equal("Gain 5 gold and 2 XP.", text);
    }

    [Fact]
    public void Drops_unresolved_tokens_rather_than_showing_noise()
    {
        string? text = DescriptionCleaner.Clean(
            "Gain @Value@ gold.", new Dictionary<string, double>());
        // The token is dropped (not left as "@Value@"); the surrounding text stays readable.
        Assert.NotNull(text);
        Assert.DoesNotContain("@", text);
        Assert.Contains("gold", text);
    }

    [Fact]
    public void Null_desc_yields_null()
    {
        Assert.Null(DescriptionCleaner.Clean(null, new Dictionary<string, double>()));
    }
}
