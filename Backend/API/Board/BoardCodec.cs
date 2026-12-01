using System.Text.RegularExpressions;
using Application.GameData;

namespace Api.Board;

/// <summary>A unit resolved from a board URL, ready to render (Prompt n°2 annexe).</summary>
public sealed record ResolvedUnit(string Pos, string? ImagePath, int Star, int? Cost, IReadOnlyList<string> ItemImagePaths);

/// <summary>Both boards of a solo scenario / 1v1 pair, resolved against the current game data.</summary>
public sealed record ResolvedScenario(IReadOnlyList<ResolvedUnit> Mine, IReadOnlyList<ResolvedUnit> Opponent);

/// <summary>
/// Server-side twin of the front-end board URL codec (ADR 0002). Decodes the `b`/`a` (mine) and
/// `eb`/`ea` (opponent) query params and resolves the short tokens to icon paths, so the bot only
/// has to draw. Tolerant: unresolved units/items are dropped rather than failing the whole board.
/// </summary>
public static partial class BoardCodec
{
    private const int SchemaVersion = 1;

    public static ResolvedScenario Resolve(GameDataDto data, string? b, string? a, string? eb, string? ea)
    {
        int setNumber = SetNumber(data.SetLabel);
        var units = data.Units.ToDictionary(u => u.DdragonId, u => u);
        var items = data.Items;
        return new ResolvedScenario(
            ResolveBoard(b, setNumber, units, items),
            ResolveBoard(eb, setNumber, units, items));
    }

    private static IReadOnlyList<ResolvedUnit> ResolveBoard(
        string? b, int setNumber, Dictionary<string, GameEntityDto> units, IReadOnlyList<GameEntityDto> items)
    {
        var result = new List<ResolvedUnit>();
        if (string.IsNullOrEmpty(b)) return result;

        string[] parts = b.Split('~');
        if (parts.Length == 0) return result;

        // header = "<set>.<schema>"
        string[] header = parts[0].Split('.');
        if (header.Length < 2 || !int.TryParse(header[1], out int schema) || schema != SchemaVersion) return result;

        foreach (string seg in parts.Skip(1))
        {
            if (!TryParseSegment(seg, out string unitShort, out string pos, out int star, out var itemShorts)) continue;
            GameEntityDto? unit = ResolveUnit(unitShort, setNumber, units);
            if (unit is null) continue;
            var itemPaths = itemShorts
                .Select(s => ResolveItem(s, items)?.ImagePath)
                .Where(p => p is not null)
                .Select(p => p!)
                .ToList();
            result.Add(new ResolvedUnit(pos, unit.ImagePath, star, unit.Cost, itemPaths));
        }
        return result;
    }

    private static bool TryParseSegment(string seg, out string unitShort, out string pos, out int star, out List<string> itemShorts)
    {
        unitShort = "";
        pos = "";
        star = 1;
        itemShorts = [];

        string[] plusParts = seg.Split('+');
        string head = plusParts[0];
        int at = head.IndexOf('@');
        if (at < 0) return false;

        unitShort = head[..at];
        string rest = head[(at + 1)..];
        int starIdx = rest.IndexOf('*');
        if (starIdx >= 0)
        {
            if (int.TryParse(rest[(starIdx + 1)..], out int s)) star = s;
            rest = rest[..starIdx];
        }
        pos = rest;
        itemShorts = plusParts.Skip(1).Where(p => p.Length > 0).ToList();
        return unitShort.Length > 0 && pos.Length > 0;
    }

    private static GameEntityDto? ResolveUnit(string shortId, int setNumber, Dictionary<string, GameEntityDto> units)
    {
        string guess = $"TFT{setNumber}_{shortId}";
        if (units.TryGetValue(guess, out GameEntityDto? u)) return u;
        foreach (GameEntityDto unit in units.Values)
            if (unit.DdragonId == shortId || unit.DdragonId.EndsWith($"_{shortId}", StringComparison.Ordinal)) return unit;
        return null;
    }

    private static GameEntityDto? ResolveItem(string shortId, IReadOnlyList<GameEntityDto> items)
    {
        foreach (GameEntityDto it in items)
            if (it.DdragonId == shortId
                || it.DdragonId.EndsWith($"_Item_{shortId}", StringComparison.Ordinal)
                || it.DdragonId.EndsWith(shortId, StringComparison.Ordinal))
                return it;
        return null;
    }

    private static int SetNumber(string setLabel)
    {
        Match m = DigitsRegex().Match(setLabel);
        return m.Success ? int.Parse(m.Value) : 0;
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitsRegex();
}
