using Domain.Comps;

namespace Api.Comps;

/// <summary>Shared tier-string validation for the comps hub controllers (Domain.Comps.Tier enum).</summary>
internal static class CompsValidation
{
    public const string TierError = "Tier invalide (S/A/B/C/X).";

    /// <summary>Case-sensitive so only the canonical uppercase ENUM values pass.</summary>
    public static bool IsTier(string? tier) => Enum.TryParse<Tier>(tier, ignoreCase: false, out _);
}
