namespace Domain.Spotchecks;

/// <summary>
/// The three TFT augment armories a spotcheck can be about (ADR 0011). Stored as the MySQL
/// ENUM('2-1','3-2','4-2'); the hyphenated values aren't valid C# identifiers, so this is a small
/// value helper rather than an enum.
/// </summary>
public static class SpotcheckStage
{
    public const string Stage2_1 = "2-1";
    public const string Stage3_2 = "3-2";
    public const string Stage4_2 = "4-2";

    public static readonly IReadOnlyList<string> All = [Stage2_1, Stage3_2, Stage4_2];

    public static bool IsValid(string? stage) => stage is not null && All.Contains(stage);
}
